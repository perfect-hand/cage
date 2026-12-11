using Cage.Backend.Editor.Attribute;
using Cage.Backend.Editor.CardType;
using Cage.Backend.Editor.CardSet;
using Cage.Backend.Editor.Card;
using Cage.Backend.Editor.Organization;
using Cage.Backend.Editor.Tag;
using Cage.Backend.Editor.GameMode;
using Cage.Backend.Editor.GameLevel;
using Cage.Backend.Editor.DeckList;
using Cage.Backend.Editor.Trigger;

namespace Cage.Backend.Editor.Title;

public class TitleService
{
  public const int MaximumTitlesPerOrganization = 100;
  public const int MaximumTitleNameLength = 50;

  private readonly TitleMapper mapper;
  private readonly TitleDao titleDao;
  private readonly TitleVersionDao titleVersionDao;
  private readonly AttributeDao attributeDao;
  private readonly TagDao tagDao;
  private readonly GameModeDao gameModeDao;
  private readonly GameLevelDao gameLevelDao;
  private readonly CardTypeDao cardTypeDao;
  private readonly CardSetDao cardSetDao;
  private readonly CardDao cardDao;
  private readonly DeckListDao deckListDao;
  private readonly TriggerDao triggerDao;
  private readonly OrganizationDao organizationDao;
  private readonly ILogger<TitleService> logger;

  public TitleService(ILogger<TitleService> logger)
  {
    mapper = new TitleMapper();
    titleDao = new TitleDao();
    titleVersionDao = new TitleVersionDao();
    attributeDao = new AttributeDao();
    tagDao = new TagDao();
    gameModeDao = new GameModeDao();
    gameLevelDao = new GameLevelDao();
    cardTypeDao = new CardTypeDao();
    cardSetDao = new CardSetDao();
    cardDao = new CardDao();
    deckListDao = new DeckListDao();
    triggerDao = new TriggerDao();
    organizationDao = new OrganizationDao();
    this.logger = logger;
  }

  public async Task<TitleDto> Create(string organizationId, TitleDto dto, string? user)
  {
    await EnsureMembership(organizationId, user);

    if (dto.Name.Length > MaximumTitleNameLength)
    {
      throw new ArgumentException($"Title names cannot exceed {MaximumTitleNameLength} characters.", nameof(dto));
    }

    if ((await titleDao.QueryByOrganization(organizationId)).Count >= MaximumTitlesPerOrganization)
    {
      throw new ArgumentException($"Organizations cannot have more than {MaximumTitlesPerOrganization} titles.", nameof(dto));
    }

    var title = mapper.ToEntity(dto, organizationId);
    await titleDao.AddTitle(title);
    try
    {
      await titleVersionDao.Add(new TitleVersionEntity
      {
        PartitionKey = title.RowKey,
        RowKey = Guid.NewGuid().ToString(),
        Name = TitleVersionService.InitialVersionName,
      });
    }
    catch
    {
      await titleDao.DeleteTitle(organizationId, title.RowKey);
      throw;
    }

    logger.LogInformation("Title {} created in organization {}.", title.RowKey, organizationId);
    return mapper.ToDto(title);
  }

  public async Task<List<TitleDto>> ReadAll(string organizationId, string? user)
  {
    await EnsureMembership(organizationId, user);

    var titles = await titleDao.QueryByOrganization(organizationId);
    return titles.Select(mapper.ToDto).ToList();
  }

  public async Task<bool> Update(string organizationId, string titleId, TitleDto dto, string? user)
  {
    await EnsureMembership(organizationId, user);

    if (dto.Name.Length > MaximumTitleNameLength)
    {
      throw new ArgumentException($"Title names cannot exceed {MaximumTitleNameLength} characters.", nameof(dto));
    }

    return await titleDao.UpdateTitleName(organizationId, titleId, dto.Name);
  }

  public async Task<bool> Delete(string organizationId, string titleId, string? user)
  {
    await EnsureMembership(organizationId, user);
    var deleted = await titleDao.DeleteTitle(organizationId, titleId);
    if (deleted)
    {
      var versions = await titleVersionDao.QueryByTitle(titleId);
      foreach (var version in versions)
      {
        await attributeDao.DeleteByTitleVersion(version.RowKey);
        await tagDao.DeleteByTitleVersion(version.RowKey);
        await gameModeDao.DeleteByTitleVersion(version.RowKey);
        await gameLevelDao.DeleteByTitleVersion(version.RowKey);
        await cardTypeDao.DeleteByTitleVersion(version.RowKey);
        await cardSetDao.DeleteByTitleVersion(version.RowKey);
        await cardDao.DeleteByTitleVersion(version.RowKey);
        await deckListDao.DeleteByTitleVersion(version.RowKey);
        await triggerDao.DeleteByTitleVersion(version.RowKey);
      }

      await titleVersionDao.DeleteByTitle(titleId);
      logger.LogInformation("Title {} deleted from organization {}.", titleId, organizationId);
    }

    return deleted;
  }

  private async Task EnsureMembership(string organizationId, string? user)
  {
    if (string.IsNullOrEmpty(user))
    {
      throw new UnauthorizedAccessException();
    }

    if (!await organizationDao.IsUserInOrganization(organizationId, user))
    {
      throw new UnauthorizedAccessException();
    }
  }
}
