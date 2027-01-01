using System.Text.Json;
using Azure.Data.Tables;
using Azure.Storage.Blobs;
using Cage.Simulation.Events;
using Cage.Backend.Game.Match;
using Cage.Backend.Game.Match.Model;

namespace Cage.Backend.Game.Tests;

public class EndpointTestDao
{
  private readonly TableClient titles;
  private readonly TableClient usersInOrganizations;
  private readonly TableClient titleVersions;
  private readonly TableClient gameModes;
  private readonly TableClient gameLevels;
  private readonly TableClient cardTypes;
  private readonly TableClient cards;
  private readonly TableClient deckLists;
  private readonly TableClient triggers;
  private readonly TableClient matches;
  private readonly BlobServiceClient blobs;

  public EndpointTestDao(string connectionString)
  {
    var tables = new TableServiceClient(connectionString);
    blobs = new BlobServiceClient(connectionString);
    titles = CreateTableClient(tables, "Titles");
    usersInOrganizations = CreateTableClient(tables, "UsersInOrganizations");
    titleVersions = CreateTableClient(tables, "TitleVersions");
    gameModes = CreateTableClient(tables, "GameModes");
    gameLevels = CreateTableClient(tables, "GameLevels");
    cardTypes = CreateTableClient(tables, "CardTypes");
    cards = CreateTableClient(tables, "Cards");
    deckLists = CreateTableClient(tables, "DeckLists");
    triggers = CreateTableClient(tables, "Triggers");
    matches = CreateTableClient(tables, "Matches");
  }

  private static TableClient CreateTableClient(TableServiceClient tables, string name)
  {
    tables.CreateTableIfNotExists(name);
    return tables.GetTableClient(name);
  }

  public async Task AddTitle(string organizationId, string titleId) =>
      await titles.AddEntityAsync(new TitleEntity { PartitionKey = organizationId, RowKey = titleId });

  public async Task<string> AddTitleWithVersion(string organizationId)
  {
    var titleId = Guid.NewGuid().ToString();
    await AddTitle(organizationId, titleId);
    await AddTitleVersion(titleId, Guid.NewGuid().ToString());
    return titleId;
  }

  public async Task<(string OrganizationId, string TitleId)> AddTitleToOwnOrganization()
  {
    var organizationId = Guid.NewGuid().ToString();
    await usersInOrganizations.AddEntityAsync(new TableEntity(organizationId, TestAuthHandler.TestUser));
    var titleId = await AddTitleWithVersion(organizationId);
    return (organizationId, titleId);
  }

  public string GetInitialVersionId(string titleId) =>
      titleVersions.Query<TitleVersionEntity>(entity => entity.PartitionKey == titleId).Single().RowKey;

  public async Task AddMatch(string versionId, string id, DateTimeOffset startedAt, string modeId, string levelId) =>
      await matches.AddEntityAsync(new MatchMetadataEntity
      {
        PartitionKey = versionId,
        RowKey = $"{DateTime.MaxValue.Ticks - startedAt.UtcTicks:D19}-{id}",
        MatchId = id,
        StartedAt = startedAt,
        GameModeId = modeId,
        GameLevelId = levelId
      });

  public async Task AddMatchBlob(string id, string json)
  {
    var container = await blobs.CreateBlobContainerAsync(MatchHistoryDao.ContainerName(id));
    await container.Value.GetBlobClient(MatchHistoryDao.BlobName).UploadAsync(BinaryData.FromString(json), true);
  }

  public async Task AddTitleVersion(string titleId, string versionId, string? parentId = null)
  {
    var entity = new TitleVersionEntity { PartitionKey = titleId, RowKey = versionId, ParentVersionId = parentId };
    await titleVersions.AddEntityAsync(entity);
  }

  public async Task DeleteTitleVersion(string titleId, string versionId)
  {
    var version = (await titleVersions.GetEntityAsync<TitleVersionEntity>(titleId, versionId)).Value;
    version.IsDeleted = true;
    await titleVersions.UpdateEntityAsync(version, version.ETag);
  }

  public async Task AddGameMode(string versionId, string id) => await gameModes.AddEntityAsync(new GameModeEntity { PartitionKey = versionId, RowKey = id });

  public async Task AddGameLevel(string versionId, string id) => await gameLevels.AddEntityAsync(new GameLevelEntity { PartitionKey = versionId, RowKey = id });

  public async Task AddCardType(string versionId, string id, params string[] tags) =>
      await cardTypes.AddEntityAsync(new CardTypeEntity { PartitionKey = versionId, RowKey = id, TagsJson = JsonSerializer.Serialize(tags) });

  public async Task AddCard(string versionId, string id, string cardTypeId, params string[] tags) =>
      await cards.AddEntityAsync(new CardEntity { PartitionKey = versionId, RowKey = id, CardTypeId = cardTypeId, TagsJson = JsonSerializer.Serialize(tags) });

  public async Task DeleteCardType(string versionId, string id) =>
      await cardTypes.DeleteEntityAsync(versionId, id);

  public async Task AddDeck(string versionId, string id, string cardId, int count) =>
      await deckLists.AddEntityAsync(new DeckListEntity { PartitionKey = versionId, RowKey = id, CardsJson = JsonSerializer.Serialize(new[] { new { CardId = cardId, Count = count } }) });

  public async Task AddGameModeTrigger(string versionId, string gameModeId, Trigger trigger) =>
      await triggers.AddEntityAsync(new TriggerEntity
      {
        PartitionKey = versionId,
        RowKey = Guid.NewGuid().ToString(),
        OwnerType = "GameMode",
        OwnerId = gameModeId,
        DefinitionJson = JsonSerializer.Serialize(trigger)
      });

  public async Task<MatchDto> ReadMatch(string id)
  {
    var blob = blobs.GetBlobContainerClient("matches-" + id).GetBlobClient("match.json");
    var content = await blob.DownloadContentAsync();
    return content.Value.Content.ToObjectFromJson<MatchDto>() ?? throw new JsonException("Invalid match.");
  }

  public List<MatchMetadataEntity> ReadMatchMetadata(string versionId) =>
      matches.Query<MatchMetadataEntity>(entity => entity.PartitionKey == versionId).ToList();
}
