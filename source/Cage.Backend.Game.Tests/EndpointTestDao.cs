using System.Text.Json;
using Azure.Data.Tables;
using Azure.Storage.Blobs;
using Cage.Simulation.Events;

namespace Cage.Backend.Game.Tests;

public class EndpointTestDao
{
  private readonly TableServiceClient tables;
  private readonly BlobServiceClient blobs;

  public EndpointTestDao(string connectionString)
  {
    tables = new TableServiceClient(connectionString);
    blobs = new BlobServiceClient(connectionString);
    foreach (var name in new[] { "Titles", "TitleVersions", "DeckLists", "Cards", "CardTypes", "GameModes", "GameLevels", "Triggers" })
      tables.CreateTableIfNotExists(name);
  }

  public Task AddTitle(string organizationId, string titleId) =>
      Add("Titles", organizationId, titleId);

  public Task AddTitleVersion(string titleId, string versionId, string? parentId = null) =>
      parentId is null
          ? Add("TitleVersions", titleId, versionId)
          : Add("TitleVersions", titleId, versionId, ("ParentVersionId", parentId));

  public Task AddGameMode(string versionId, string id) => Add("GameModes", versionId, id);

  public Task AddGameLevel(string versionId, string id) => Add("GameLevels", versionId, id);

  public Task AddCardType(string versionId, string id, params string[] tags) =>
      Add("CardTypes", versionId, id, ("TagsJson", JsonSerializer.Serialize(tags)));

  public Task AddCard(string versionId, string id, string cardTypeId, params string[] tags) =>
      Add("Cards", versionId, id, ("CardTypeId", cardTypeId), ("TagsJson", JsonSerializer.Serialize(tags)));

  public Task AddDeck(string versionId, string id, string cardId, int count) =>
      Add("DeckLists", versionId, id, ("CardsJson", JsonSerializer.Serialize(new[] { new { CardId = cardId, Count = count } })));

  public Task AddGameModeTrigger(string versionId, string gameModeId, Trigger trigger) =>
      Add("Triggers", versionId, Guid.NewGuid().ToString(), ("OwnerType", "GameMode"),
          ("OwnerId", gameModeId), ("DefinitionJson", JsonSerializer.Serialize(trigger)));

  public async Task<JsonDocument> ReadMatch(string id)
  {
    var blob = blobs.GetBlobContainerClient("matches-" + id).GetBlobClient("match.json");
    var content = await blob.DownloadContentAsync();
    return JsonDocument.Parse(content.Value.Content.ToString());
  }

  private async Task Add(string table, string partition, string row, params (string Key, object Value)[] properties)
  {
    var entity = new TableEntity(partition, row);
    foreach (var (key, value) in properties) entity[key] = value;
    await tables.GetTableClient(table).AddEntityAsync(entity);
  }
}
