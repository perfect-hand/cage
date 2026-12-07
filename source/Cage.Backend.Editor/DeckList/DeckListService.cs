using System.Text;
using System.Text.Json;
using Cage.Backend.Editor.Card;
using Cage.Backend.Editor.Title;

namespace Cage.Backend.Editor.DeckList;

public class DeckListService : VersionedTitleEntityService<DeckListEntity>
{
  public const int MaximumDeckListsPerTitle = 100;
  public const int MaximumDeckListNameLength = 50;
  public const int MaximumCardsPerDeckList = 1000;
  private const int MaximumCardsJsonPropertySize = 60 * 1024;

  private readonly DeckListMapper mapper = new();
  private readonly CardDao cardDao = new();
  private readonly ILogger<DeckListService> logger;

  public DeckListService(ILogger<DeckListService> logger) : base(new DeckListDao())
  {
    this.logger = logger;
  }

  public async Task<DeckListDto> Create(string organizationId, string titleId, string versionId, DeckListDto dto, string? user)
  {
    var version = await EnsureAccess(organizationId, titleId, versionId, user);
    EnsureWritable(version);
    ValidateName(dto);
    await ValidateCards(titleId, versionId, dto.Cards);

    if ((await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId)).Count >= MaximumDeckListsPerTitle)
    {
      throw new ArgumentException($"Titles cannot have more than {MaximumDeckListsPerTitle} deck lists.", nameof(dto));
    }

    var deckList = mapper.ToEntity(dto, versionId);
    await PreserveForChildren(titleId, versionId, deckList, isDeleted: true);
    await entityDao.Add(deckList);
    logger.LogInformation("Deck list {} created in title version {}.", deckList.RowKey, versionId);
    return mapper.ToDto(deckList);
  }

  public async Task<List<DeckListDto>> ReadAll(string organizationId, string titleId, string versionId, string? user)
  {
    await EnsureAccess(organizationId, titleId, versionId, user);
    var activeCardIds = (await cardDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .Select(card => card.RowKey)
        .ToHashSet(StringComparer.Ordinal);
    return (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .Select(deckList => ToDto(deckList, activeCardIds))
        .ToList();
  }

  public async Task<DeckListDto?> Read(string organizationId, string titleId, string versionId, string deckListId, string? user)
  {
    await EnsureAccess(organizationId, titleId, versionId, user);
    var deckList = (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .SingleOrDefault(item => item.RowKey == deckListId);
    if (deckList is null)
    {
      return null;
    }

    var activeCardIds = (await cardDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .Select(card => card.RowKey)
        .ToHashSet(StringComparer.Ordinal);
    return ToDto(deckList, activeCardIds);
  }

  public async Task<bool> Update(string organizationId, string titleId, string versionId, string deckListId, DeckListDto dto, string? user)
  {
    var version = await EnsureAccess(organizationId, titleId, versionId, user);
    EnsureWritable(version);
    ValidateName(dto);
    await ValidateCards(titleId, versionId, dto.Cards);

    var deckLists = await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId);
    var existing = deckLists.SingleOrDefault(deckList => deckList.RowKey == deckListId);
    if (existing is null)
    {
      return false;
    }

    await PreserveForChildren(titleId, versionId, existing);
    existing.PartitionKey = versionId;
    existing.Name = dto.Name;
    existing.CardsJson = JsonSerializer.Serialize(dto.Cards);
    existing.IsDeleted = false;
    await entityDao.Update(versionId, existing);
    logger.LogInformation("Deck list {} updated in title version {}.", deckListId, versionId);
    return true;
  }

  public async Task<bool> Delete(string organizationId, string titleId, string versionId, string deckListId, string? user)
  {
    var version = await EnsureAccess(organizationId, titleId, versionId, user);
    EnsureWritable(version);

    var deckLists = await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId);
    var existing = deckLists.SingleOrDefault(deckList => deckList.RowKey == deckListId);
    if (existing is null)
    {
      return false;
    }

    await PreserveForChildren(titleId, versionId, existing);
    if (version.ParentVersionId is null)
    {
      await entityDao.Delete(versionId, deckListId);
    }
    else
    {
      existing.PartitionKey = versionId;
      existing.IsDeleted = true;
      await entityDao.Update(versionId, existing);
    }

    logger.LogInformation("Deck list {} deleted from title version {}.", deckListId, versionId);
    return true;
  }

  protected override DeckListEntity CreateEntityVersion(DeckListEntity deckList, string versionId, bool isDeleted)
  {
    return new DeckListEntity
    {
      PartitionKey = versionId,
      RowKey = deckList.RowKey,
      Name = deckList.Name,
      CardsJson = deckList.CardsJson,
      IsDeleted = isDeleted
    };
  }

  private static void ValidateName(DeckListDto dto)
  {
    if (string.IsNullOrWhiteSpace(dto.Name) || dto.Name.Length > MaximumDeckListNameLength)
    {
      throw new ArgumentException($"Deck list names must be non-empty and cannot exceed {MaximumDeckListNameLength} characters.", nameof(dto));
    }
  }

  private async Task ValidateCards(string titleId, string versionId, List<DeckListCardDto>? cards)
  {
    if (cards is null || cards.Count > MaximumCardsPerDeckList ||
        cards.Any(card => card is null || string.IsNullOrWhiteSpace(card.CardId) || card.Count <= 0) ||
        cards.Select(card => card.CardId).Distinct(StringComparer.Ordinal).Count() != cards.Count)
    {
      throw new ArgumentException("Deck lists must contain unique cards with positive counts.", nameof(cards));
    }

    var cardsJson = JsonSerializer.Serialize(cards);
    if (Encoding.UTF8.GetByteCount(cardsJson) > MaximumCardsJsonPropertySize)
    {
      throw new ArgumentException("Deck list card data is too large.", nameof(cards));
    }

    var activeCardIds = (await cardDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .Select(card => card.RowKey)
        .ToHashSet(StringComparer.Ordinal);
    if (cards.Any(card => !activeCardIds.Contains(card.CardId)))
    {
      throw new ArgumentException("Deck lists can only contain cards that exist in this title version.", nameof(cards));
    }
  }

  private static bool IsValidForCards(DeckListEntity deckList, HashSet<string> activeCardIds)
  {
    var cards = JsonSerializer.Deserialize<List<DeckListCardDto>>(deckList.CardsJson) ?? new();
    return cards.All(card => activeCardIds.Contains(card.CardId));
  }

  private DeckListDto ToDto(DeckListEntity deckList, HashSet<string> activeCardIds)
  {
    var dto = mapper.ToDto(deckList);
    dto.IsValid = IsValidForCards(deckList, activeCardIds);
    return dto;
  }
}
