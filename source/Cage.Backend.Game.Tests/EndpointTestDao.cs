using System.Text.Json;
using Azure.Data.Tables;
using Azure.Storage.Blobs;
using Cage.Simulation.Events;
using Cage.Backend.Game.Match;

namespace Cage.Backend.Game.Tests;

public class EndpointTestDao
{
  private readonly TableClient titles;
  private readonly TableClient titleVersions;
  private readonly TableClient gameModes;
  private readonly TableClient gameLevels;
  private readonly TableClient cardTypes;
  private readonly TableClient cards;
  private readonly TableClient deckLists;
  private readonly TableClient triggers;
  private readonly BlobServiceClient blobs;

  public EndpointTestDao(string connectionString)
  {
    var tables = new TableServiceClient(connectionString);
    blobs = new BlobServiceClient(connectionString);
    foreach (var name in new[] { "Titles", "TitleVersions", "DeckLists", "Cards", "CardTypes", "GameModes", "GameLevels", "Triggers" })
      tables.CreateTableIfNotExists(name);
    titles = tables.GetTableClient("Titles");
    titleVersions = tables.GetTableClient("TitleVersions");
    gameModes = tables.GetTableClient("GameModes");
    gameLevels = tables.GetTableClient("GameLevels");
    cardTypes = tables.GetTableClient("CardTypes");
    cards = tables.GetTableClient("Cards");
    deckLists = tables.GetTableClient("DeckLists");
    triggers = tables.GetTableClient("Triggers");
  }

  public async Task AddTitle(string organizationId, string titleId) =>
      await titles.AddEntityAsync(new TableEntity(organizationId, titleId));

  public async Task AddTitleVersion(string titleId, string versionId, string? parentId = null)
  {
    var entity = new TableEntity(titleId, versionId);
    if (parentId is not null) entity["ParentVersionId"] = parentId;
    await titleVersions.AddEntityAsync(entity);
  }

  public async Task AddGameMode(string versionId, string id) => await gameModes.AddEntityAsync(new TableEntity(versionId, id));

  public async Task AddGameLevel(string versionId, string id) => await gameLevels.AddEntityAsync(new TableEntity(versionId, id));

  public async Task AddCardType(string versionId, string id, params string[] tags) =>
      await cardTypes.AddEntityAsync(new TableEntity(versionId, id) { ["TagsJson"] = JsonSerializer.Serialize(tags) });

  public async Task AddCard(string versionId, string id, string cardTypeId, params string[] tags) =>
      await cards.AddEntityAsync(new TableEntity(versionId, id) { ["CardTypeId"] = cardTypeId, ["TagsJson"] = JsonSerializer.Serialize(tags) });

  public async Task AddDeck(string versionId, string id, string cardId, int count) =>
      await deckLists.AddEntityAsync(new TableEntity(versionId, id) { ["CardsJson"] = JsonSerializer.Serialize(new[] { new { CardId = cardId, Count = count } }) });

  public async Task AddGameModeTrigger(string versionId, string gameModeId, Trigger trigger) =>
      await triggers.AddEntityAsync(new TableEntity(versionId, Guid.NewGuid().ToString())
      {
        ["OwnerType"] = "GameMode",
        ["OwnerId"] = gameModeId,
        ["DefinitionJson"] = JsonSerializer.Serialize(trigger)
      });

  public async Task<MatchDto> ReadMatch(string id)
  {
    var blob = blobs.GetBlobContainerClient("matches-" + id).GetBlobClient("match.json");
    var content = await blob.DownloadContentAsync();
    return content.Value.Content.ToObjectFromJson<MatchDto>() ?? throw new JsonException("Invalid match.");
  }
}
