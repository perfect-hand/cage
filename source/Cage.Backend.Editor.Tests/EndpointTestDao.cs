using Azure.Data.Tables;
using Azure.Storage.Blobs;
using System.Text.Json;
using Cage.Backend.Editor.Attribute;
using Cage.Backend.Editor.CardType;
using Cage.Backend.Editor.CardSet;
using Cage.Backend.Editor.Card;
using Cage.Backend.Editor.DeckList;
using Cage.Backend.Editor.GameMode;
using Cage.Backend.Editor.GameLevel;
using Cage.Backend.Editor.Match;
using Cage.Backend.Editor.Organization;
using Cage.Backend.Editor.Tag;
using Cage.Backend.Editor.Title;
using Cage.Backend.Editor.Trigger;
using Cage.Simulation.Types;
using Cage.Simulation.Events;

namespace Cage.Backend.Editor.Tests;

public class EndpointTestDao
{
  private readonly TableClient organizationsTableClient;
  private readonly TableClient usersInOrganizationTableClient;
  private readonly TableClient titlesTableClient;
  private readonly TableClient titleVersionsTableClient;
  private readonly TableClient attributesTableClient;
  private readonly TableClient tagsTableClient;
  private readonly TableClient gameModesTableClient;
  private readonly TableClient triggersTableClient;
  private readonly TableClient gameLevelsTableClient;
  private readonly TableClient cardTypesTableClient;
  private readonly TableClient cardSetsTableClient;
  private readonly TableClient cardsTableClient;
  private readonly TableClient deckListsTableClient;
  private readonly TableClient matchesTableClient;

  private readonly BlobServiceClient blobServiceClient;

  public EndpointTestDao(string connectionString)
  {
    blobServiceClient = new BlobServiceClient(connectionString);
    var tableServiceClient = new TableServiceClient(connectionString);
    tableServiceClient.CreateTableIfNotExists(OrganizationDao.OrganizationsTableName);
    tableServiceClient.CreateTableIfNotExists(OrganizationDao.UsersInOrganizationTableName);
    tableServiceClient.CreateTableIfNotExists(TitleDao.TitlesTableName);
    tableServiceClient.CreateTableIfNotExists(TitleVersionDao.TitleVersionsTableName);
    tableServiceClient.CreateTableIfNotExists(AttributeDao.AttributesTableName);
    tableServiceClient.CreateTableIfNotExists(TagDao.TagsTableName);
    tableServiceClient.CreateTableIfNotExists(GameModeDao.GameModesTableName);
    tableServiceClient.CreateTableIfNotExists(TriggerDao.TableName);
    tableServiceClient.CreateTableIfNotExists(GameLevelDao.GameLevelsTableName);
    tableServiceClient.CreateTableIfNotExists(CardTypeDao.CardTypesTableName);
    tableServiceClient.CreateTableIfNotExists(CardSetDao.CardSetsTableName);
    tableServiceClient.CreateTableIfNotExists(CardDao.CardsTableName);
    tableServiceClient.CreateTableIfNotExists(DeckListDao.DeckListsTableName);
    tableServiceClient.CreateTableIfNotExists(MatchDao.TableName);
    attributesTableClient = tableServiceClient.GetTableClient(AttributeDao.AttributesTableName);
    tagsTableClient = tableServiceClient.GetTableClient(TagDao.TagsTableName);
    gameModesTableClient = tableServiceClient.GetTableClient(GameModeDao.GameModesTableName);
    triggersTableClient = tableServiceClient.GetTableClient(TriggerDao.TableName);
    gameLevelsTableClient = tableServiceClient.GetTableClient(GameLevelDao.GameLevelsTableName);
    cardTypesTableClient = tableServiceClient.GetTableClient(CardTypeDao.CardTypesTableName);
    cardSetsTableClient = tableServiceClient.GetTableClient(CardSetDao.CardSetsTableName);
    cardsTableClient = tableServiceClient.GetTableClient(CardDao.CardsTableName);
    deckListsTableClient = tableServiceClient.GetTableClient(DeckListDao.DeckListsTableName);
    organizationsTableClient = tableServiceClient.GetTableClient(OrganizationDao.OrganizationsTableName);
    usersInOrganizationTableClient = tableServiceClient.GetTableClient(OrganizationDao.UsersInOrganizationTableName);
    titlesTableClient = tableServiceClient.GetTableClient(TitleDao.TitlesTableName);
    titleVersionsTableClient = tableServiceClient.GetTableClient(TitleVersionDao.TitleVersionsTableName);
    matchesTableClient = tableServiceClient.GetTableClient(MatchDao.TableName);
  }

  public async Task AddMatch(string versionId, string id, DateTimeOffset startedAt, string modeId, string levelId)
  {
    await matchesTableClient.AddEntityAsync(new MatchMetadataEntity
    {
      PartitionKey = versionId,
      RowKey = $"{DateTime.MaxValue.Ticks - startedAt.UtcTicks:D19}-{id}",
      MatchId = id,
      StartedAt = startedAt,
      GameModeId = modeId,
      GameLevelId = levelId
    });
  }

  public async Task AddMatchBlob(string id, string json)
  {
    var container = await blobServiceClient.CreateBlobContainerAsync(MatchDao.ContainerName(id));
    await container.Value.GetBlobClient(MatchDao.BlobName).UploadAsync(BinaryData.FromString(json), true);
  }

  public async Task<OrganizationEntity> AddOrganization(string name)
  {
    var organization = new OrganizationEntity
    {
      PartitionKey = "Organization",
      RowKey = Guid.NewGuid().ToString(),
      Name = name
    };
    await organizationsTableClient.AddEntityAsync(organization);
    return organization;
  }

  public async Task AddUserToOrganization(string userId, string organizationId, string organizationName)
  {
    await usersInOrganizationTableClient.AddEntityAsync(new UserInOrganizationEntity
    {
      PartitionKey = organizationId,
      RowKey = userId,
      OrganizationId = organizationId,
      OrganizationName = organizationName
    });
    await usersInOrganizationTableClient.AddEntityAsync(new UserInOrganizationEntity
    {
      PartitionKey = userId,
      RowKey = organizationId,
      OrganizationId = organizationId,
      OrganizationName = organizationName
    });
  }

  public async Task<string> AddTitle(string organizationId, string name)
  {
    var title = new TitleEntity
    {
      PartitionKey = organizationId,
      RowKey = Guid.NewGuid().ToString(),
      Name = name
    };
    await titlesTableClient.AddEntityAsync(title);
    await titleVersionsTableClient.AddEntityAsync(new TitleVersionEntity
    {
      PartitionKey = title.RowKey,
      RowKey = Guid.NewGuid().ToString(),
      Name = TitleVersionService.InitialVersionName
    });
    return title.RowKey;
  }

  public async Task<(string OrganizationId, string TitleId)> AddTitleToOwnOrganization()
  {
    var organizationId = Guid.NewGuid().ToString();
    await AddUserToOrganization(TestAuthHandler.TestUser, organizationId, "Organization");
    var titleId = await AddTitle(organizationId, "Title");
    return (organizationId, titleId);
  }

  public async Task<string> AddAttribute(string titleVersionId, string name, CageType type)
  {
    var attribute = new AttributeEntity
    {
      PartitionKey = titleVersionId,
      RowKey = Guid.NewGuid().ToString(),
      Name = name,
      Type = type
    };
    await attributesTableClient.AddEntityAsync(attribute);
    return attribute.RowKey;
  }

  public async Task<string> AddTag(string titleVersionId, string name)
  {
    var tag = new TagEntity
    {
      PartitionKey = titleVersionId,
      RowKey = Guid.NewGuid().ToString(),
      Name = name
    };
    await tagsTableClient.AddEntityAsync(tag);
    return tag.RowKey;
  }

  public async Task<string> AddGameMode(string titleVersionId, string name, List<TriggerDto>? triggers = null)
  {
    var gameMode = new GameModeEntity
    {
      PartitionKey = titleVersionId,
      RowKey = Guid.NewGuid().ToString(),
      Name = name,
    };
    await gameModesTableClient.AddEntityAsync(gameMode);
    if (triggers is not null)
    {
      await AddTriggers(titleVersionId, GameModeService.TriggerOwnerType, gameMode.RowKey, triggers);
    }
    return gameMode.RowKey;
  }

  public List<TriggerEntity> QueryTriggers(string versionId) =>
      triggersTableClient.Query<TriggerEntity>(e => e.PartitionKey == versionId).ToList();

  public async Task AddTriggers(string versionId, string ownerType, string ownerId, List<TriggerDto> triggers)
  {
    foreach (var trigger in triggers)
    {
      trigger.Id ??= Guid.NewGuid().ToString();
      var entity = new TriggerEntity
      {
        PartitionKey = versionId,
        RowKey = trigger.Id,
        Name = trigger.Name ?? trigger.EventName,
        OwnerType = ownerType,
        OwnerId = ownerId,
        DefinitionJson = JsonSerializer.Serialize(trigger)
      };
      await triggersTableClient.AddEntityAsync(entity);
    }
  }

  public async Task<string> AddGameLevel(string titleVersionId, string name, int playerCount)
  {
    var level = new GameLevelEntity
    {
      PartitionKey = titleVersionId,
      RowKey = Guid.NewGuid().ToString(),
      Name = name,
      PlayerCount = playerCount
    };
    await gameLevelsTableClient.AddEntityAsync(level);
    return level.RowKey;
  }

  public async Task<string> AddCardSet(string titleVersionId, string name)
  {
    var cardSet = new CardSetEntity
    {
      PartitionKey = titleVersionId,
      RowKey = Guid.NewGuid().ToString(),
      Name = name
    };
    await cardSetsTableClient.AddEntityAsync(cardSet);
    return cardSet.RowKey;
  }

  public async Task<string> AddCardType(
      string titleVersionId,
      string name,
      string? parentId = null,
      Dictionary<string, TypedValue>? attributes = null,
      List<string>? tags = null)
  {
    var cardType = new CardTypeEntity
    {
      PartitionKey = titleVersionId,
      RowKey = Guid.NewGuid().ToString(),
      Name = name,
      ParentId = parentId,
      AttributesJson = JsonSerializer.Serialize(attributes ?? new Dictionary<string, TypedValue>()),
      TagsJson = JsonSerializer.Serialize(tags ?? new List<string>())
    };
    await cardTypesTableClient.AddEntityAsync(cardType);
    return cardType.RowKey;
  }

  public async Task<string> AddCard(
      string titleVersionId,
      string cardSetId,
      string cardTypeId,
      string name,
      Dictionary<string, TypedValue>? attributes = null,
      List<string>? tags = null)
  {
    var card = new CardEntity
    {
      PartitionKey = titleVersionId,
      RowKey = Guid.NewGuid().ToString(),
      Name = name,
      CardSetId = cardSetId,
      CardTypeId = cardTypeId,
      AttributesJson = JsonSerializer.Serialize(attributes ?? new Dictionary<string, TypedValue>()),
      TagsJson = JsonSerializer.Serialize(tags ?? new List<string>())
    };
    await cardsTableClient.AddEntityAsync(card);
    return card.RowKey;
  }

  public async Task AddCardSnapshot(string titleVersionId, string cardId, string cardSetId, string cardTypeId, string name, bool isDeleted = false)
  {
    await cardsTableClient.AddEntityAsync(new CardEntity
    {
      PartitionKey = titleVersionId,
      RowKey = cardId,
      Name = name,
      CardSetId = cardSetId,
      CardTypeId = cardTypeId,
      IsDeleted = isDeleted
    });
  }

  public async Task<string> AddDeckList(string titleVersionId, string name, List<DeckListCardDto>? cards = null)
  {
    var deckList = new DeckListEntity
    {
      PartitionKey = titleVersionId,
      RowKey = Guid.NewGuid().ToString(),
      Name = name,
      CardsJson = JsonSerializer.Serialize(cards ?? new List<DeckListCardDto>())
    };
    await deckListsTableClient.AddEntityAsync(deckList);
    return deckList.RowKey;
  }

  public async Task<string> AddVersion(string titleId, string name, string? parentVersionId = null, bool isReadOnly = false, bool isDeleted = false)
  {
    var version = new TitleVersionEntity
    {
      PartitionKey = titleId,
      RowKey = Guid.NewGuid().ToString(),
      Name = name,
      ParentVersionId = parentVersionId,
      IsReadOnly = isReadOnly,
      IsDeleted = isDeleted
    };
    await titleVersionsTableClient.AddEntityAsync(version);
    return version.RowKey;
  }

  public string GetInitialVersionId(string titleId)
  {
    return titleVersionsTableClient.Query<TitleVersionEntity>(entity =>
        entity.PartitionKey == titleId && entity.Name == TitleVersionService.InitialVersionName)
        .Single().RowKey;
  }

  public async Task SetVersionReadOnly(string titleId, string titleVersionId, bool isReadOnly)
  {
    var version = (await titleVersionsTableClient.GetEntityAsync<TitleVersionEntity>(titleId, titleVersionId)).Value;
    version.IsReadOnly = isReadOnly;
    await titleVersionsTableClient.UpdateEntityAsync(version, version.ETag, TableUpdateMode.Replace);
  }

  public List<AttributeEntity> QueryAttributesByTitleVersion(string titleVersionId)
  {
    return attributesTableClient.Query<AttributeEntity>(entity => entity.PartitionKey == titleVersionId).ToList();
  }

  public List<TagEntity> QueryTagsByTitleVersion(string titleVersionId)
  {
    return tagsTableClient.Query<TagEntity>(entity => entity.PartitionKey == titleVersionId).ToList();
  }

  public List<GameModeEntity> QueryGameModesByTitleVersion(string titleVersionId)
  {
    return gameModesTableClient.Query<GameModeEntity>(entity => entity.PartitionKey == titleVersionId).ToList();
  }

  public List<GameLevelEntity> QueryGameLevelsByTitleVersion(string titleVersionId)
  {
    return gameLevelsTableClient.Query<GameLevelEntity>(entity => entity.PartitionKey == titleVersionId).ToList();
  }

  public List<CardTypeEntity> QueryCardTypesByTitleVersion(string titleVersionId)
  {
    return cardTypesTableClient.Query<CardTypeEntity>(entity => entity.PartitionKey == titleVersionId).ToList();
  }

  public List<CardSetEntity> QueryCardSetsByTitleVersion(string titleVersionId)
  {
    return cardSetsTableClient.Query<CardSetEntity>(entity => entity.PartitionKey == titleVersionId).ToList();
  }

  public List<CardEntity> QueryCardsByTitleVersion(string titleVersionId)
  {
    return cardsTableClient.Query<CardEntity>(entity => entity.PartitionKey == titleVersionId).ToList();
  }

  public List<DeckListEntity> QueryDeckListsByTitleVersion(string titleVersionId)
  {
    return deckListsTableClient.Query<DeckListEntity>(entity => entity.PartitionKey == titleVersionId).ToList();
  }

  public List<TitleEntity> QueryTitlesByOrganization(string organizationId)
  {
    return titlesTableClient.Query<TitleEntity>(entity => entity.PartitionKey == organizationId).ToList();
  }

  public List<TitleVersionEntity> QueryVersionsByTitle(string titleId)
  {
    return titleVersionsTableClient.Query<TitleVersionEntity>(entity => entity.PartitionKey == titleId).ToList();
  }

  public OrganizationEntity? QueryOrganization(string organizationId)
  {
    return organizationsTableClient
        .Query<OrganizationEntity>(entity => entity.PartitionKey == "Organization" && entity.RowKey == organizationId)
        .SingleOrDefault();
  }

  public List<UserInOrganizationEntity> QueryOrganizationsByUser(string userId)
  {
    return usersInOrganizationTableClient.Query<UserInOrganizationEntity>(entity => entity.PartitionKey == userId).ToList();
  }
}
