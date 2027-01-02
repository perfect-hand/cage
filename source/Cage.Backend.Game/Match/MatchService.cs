using System.Text.Json;
using Azure.Data.Tables;
using Azure.Identity;
using Azure.Storage.Blobs;
using Cage.Backend.Game.Match.Model;
using Cage.Simulation.Entities;
using Cage.Simulation.Events;
using Cage.Simulation.Types;

namespace Cage.Backend.Game.Match;

public class MatchService
{
  private readonly ILogger<MatchService> logger;
  private readonly TableClient titles;
  private readonly TableClient titleVersions;
  private readonly TableClient decks;
  private readonly TableClient cards;
  private readonly TableClient cardTypes;
  private readonly TableClient modes;
  private readonly TableClient levels;
  private readonly TableClient triggers;
  private readonly MatchMetadataDao matches;

  public MatchService(ILogger<MatchService> logger, MatchMetadataDao matches)
  {
    this.logger = logger;
    this.matches = matches;
    var editorStorageUri = Environment.GetEnvironmentVariable("CAGE_EDITOR_TABLE_STORAGE_URI");
    var editorStorageConnectionString = Environment.GetEnvironmentVariable("CAGE_EDITOR_TABLE_STORAGE_CONNECTION_STRING") ?? "UseDevelopmentStorage=true";
    var editorTables = editorStorageUri != null
        ? new TableServiceClient(new Uri(editorStorageUri), new DefaultAzureCredential())
        : new TableServiceClient(editorStorageConnectionString);
    titles = editorTables.GetTableClient("Titles");
    titleVersions = editorTables.GetTableClient("TitleVersions");
    decks = editorTables.GetTableClient("DeckLists");
    cards = editorTables.GetTableClient("Cards");
    cardTypes = editorTables.GetTableClient("CardTypes");
    modes = editorTables.GetTableClient("GameModes");
    levels = editorTables.GetTableClient("GameLevels");
    triggers = editorTables.GetTableClient("Triggers");
  }
  public async Task<MatchDto> CreateMatch(MatchConfiguration configuration)
  {
    var startedAt = DateTimeOffset.UtcNow;
    var match = new MatchDto
    {
      Id = Guid.NewGuid().ToString(),
      Configuration = configuration,
      Match = await Initialize(configuration)
    };

    // Use CAGE_GAME_BLOB_STORAGE_URI to connect to Azure Blob Storage in production.
    // Use CAGE_GAME_BLOB_STORAGE_CONNECTION_STRING for connecting to Azurite in Testcontainers where ports can differ and HTTPS is not supported.
    // Fall back to default connection string for local development.
    // See https://learn.microsoft.com/en-us/azure/storage/common/storage-connect-azurite?tabs=blob-storage
    var storageUri = Environment.GetEnvironmentVariable("CAGE_GAME_BLOB_STORAGE_URI");
    var storageConnectionString = Environment.GetEnvironmentVariable("CAGE_GAME_BLOB_STORAGE_CONNECTION_STRING") ?? "UseDevelopmentStorage=true";

    // See https://learn.microsoft.com/en-us/azure/storage/blobs/storage-quickstart-blobs-dotnet?tabs=net-cli%2Cmanaged-identity%2Croles-azure-portal%2Csign-in-azure-cli%2Cidentity-netcore-cli&pivots=blob-storage-quickstart-scratch
    var blobServiceClient = storageUri != null
        ? new BlobServiceClient(new Uri(storageUri), new DefaultAzureCredential())
        : new BlobServiceClient(storageConnectionString);

    var containerName = "matches-" + match.Id;
    var containerClient = await blobServiceClient.CreateBlobContainerAsync(containerName);
    var blobClient = containerClient.Value.GetBlobClient("match.json");
    try
    {
      await blobClient.UploadAsync(BinaryData.FromObjectAsJson(match), true);
      await matches.Add(new MatchMetadataEntity
      {
        PartitionKey = configuration.TitleVersionId,
        RowKey = $"{DateTime.MaxValue.Ticks - startedAt.UtcTicks:D19}-{match.Id}",
        MatchId = match.Id,
        StartedAt = startedAt,
        GameModeId = configuration.GameModeId,
        GameLevelId = configuration.GameLevelId
      });
    }
    catch
    {
      await containerClient.Value.DeleteIfExistsAsync();
      throw;
    }

    logger.LogInformation("Match {} created.", match.Id);
    return match;
  }

  private async Task<Simulation.Match> Initialize(MatchConfiguration configuration)
  {
    ValidateConfiguration(configuration);
    var title = await titles.GetEntityIfExistsAsync<TitleEntity>(configuration.OrganizationId, configuration.TitleId);
    if (!title.HasValue) throw new ArgumentException($"Title '{configuration.TitleId}' does not exist in organization '{configuration.OrganizationId}'.");

    var versions = new List<string>();
    var visited = new HashSet<string>();
    string? versionId = configuration.TitleVersionId;
    while (versionId is not null)
    {
      if (!visited.Add(versionId)) throw new InvalidOperationException("The title version hierarchy is invalid.");
      var version = await titleVersions.GetEntityIfExistsAsync<TitleVersionEntity>(configuration.TitleId, versionId);
      if (!version.HasValue || version.Value is null || (versions.Count == 0 && version.Value.IsDeleted))
        throw new ArgumentException($"Title version '{versionId}' does not exist for title '{configuration.TitleId}'.");
      versions.Add(versionId);
      versionId = version.Value.ParentVersionId;
    }
    versions.Reverse();

    var deckEntities = await ReadVersioned<DeckListEntity>(decks, versions);
    var cardEntities = await ReadVersioned<CardEntity>(cards, versions);
    var cardTypeEntities = await ReadVersioned<CardTypeEntity>(cardTypes, versions);
    var modeEntities = await ReadVersioned<GameModeEntity>(modes, versions);
    var levelEntities = await ReadVersioned<GameLevelEntity>(levels, versions);
    if (!modeEntities.ContainsKey(configuration.GameModeId))
      throw new ArgumentException($"Game mode '{configuration.GameModeId}' does not exist.");
    if (!levelEntities.ContainsKey(configuration.GameLevelId))
      throw new ArgumentException($"Game level '{configuration.GameLevelId}' does not exist.");

    var playerDecks = new List<List<string>>();
    foreach (var player in configuration.Players)
    {
      if (!deckEntities.TryGetValue(player.DeckId, out var deck)) throw new ArgumentException($"Deck '{player.DeckId}' does not exist.");
      var entries = JsonSerializer.Deserialize<List<DeckCard>>(deck.CardsJson)
          ?? throw new InvalidOperationException("Invalid deck.");
      if (entries.Any(entry => entry.Count <= 0 || !cardEntities.ContainsKey(entry.CardId)) ||
          entries.Sum(entry => (long)entry.Count) > 1000)
        throw new ArgumentException("Deck contains invalid cards.");
      playerDecks.Add(entries.SelectMany(entry => Enumerable.Repeat(entry.CardId, entry.Count)).ToList());
    }

    var registry = new EntityBlueprintRegistry();
    foreach (var type in cardTypeEntities.Values)
      registry.Register(CreateBlueprint(type.RowKey, type.ParentId, type.AttributesJson, type.TagsJson));
    foreach (var cardId in playerDecks.SelectMany(deck => deck).Distinct())
    {
      var card = cardEntities[cardId];
      var typeId = card.CardTypeId;
      if (typeId is null || !cardTypeEntities.ContainsKey(typeId))
        throw new ArgumentException($"Card type '{typeId ?? "(null)"}' for card '{cardId}' does not exist.");
      registry.Register(CreateBlueprint(card));
    }

    var entityManager = new EntityManager(registry);
    var match = new Simulation.Match(entityManager);
    for (var i = 0; i < configuration.Players.Count; i++)
    {
      var player = entityManager.CreateEntity();
      player.Tags.Add("Player");
      player.Attributes["PlayerIndex"] = new TypedValue(configuration.Players[i].PlayerIndex);
      player.Attributes["Deck"] = new TypedValue(entityManager.CreateEntitiesFromBlueprintIds(playerDecks[i]).ToList());
      player.Attributes["Hand"] = new TypedValue(new List<Entity>());
    }

    var matchTriggers = (await ReadVersioned<TriggerEntity>(triggers, versions)).Values
        .Where(trigger => trigger.OwnerType == "GameMode" && trigger.OwnerId == configuration.GameModeId)
        .Select(trigger => JsonSerializer.Deserialize<Trigger>(trigger.DefinitionJson!)
            ?? throw new InvalidOperationException("Invalid trigger."))
        .ToList();
    match.EventManager.HandleEvent(new MatchInitializationEvent(), matchTriggers, entityManager);
    return match;
  }

  private static void ValidateConfiguration(MatchConfiguration configuration)
  {
    ArgumentNullException.ThrowIfNull(configuration);
    if (string.IsNullOrWhiteSpace(configuration.OrganizationId)) throw new ArgumentException("Organization ID is required.");
    if (string.IsNullOrWhiteSpace(configuration.TitleId)) throw new ArgumentException("Title ID is required.");
    if (string.IsNullOrWhiteSpace(configuration.TitleVersionId)) throw new ArgumentException("Title version ID is required.");
    if (string.IsNullOrWhiteSpace(configuration.GameModeId)) throw new ArgumentException("Game mode ID is required.");
    if (string.IsNullOrWhiteSpace(configuration.GameLevelId)) throw new ArgumentException("Game level ID is required.");
    if (configuration.Players is null || configuration.Players.Count == 0) throw new ArgumentException("At least one player is required.");
    if (configuration.Players.Any(player => player is null)) throw new ArgumentException("Players cannot contain null entries.");
    if (configuration.Players.Any(player => string.IsNullOrWhiteSpace(player.PlayerId))) throw new ArgumentException("Player ID is required.");
    if (configuration.Players.Any(player => string.IsNullOrWhiteSpace(player.DeckId))) throw new ArgumentException("Deck ID is required.");
    if (configuration.Players.Any(player => !Enum.IsDefined(player.PlayerType))) throw new ArgumentException("Player type is invalid.");
    if (configuration.Players.Select(player => player.PlayerIndex).Distinct().Count() != configuration.Players.Count)
      throw new ArgumentException("Player indices must be unique.");
  }

  private static async Task<Dictionary<string, TEntity>> ReadVersioned<TEntity>(TableClient table, List<string> versions)
      where TEntity : VersionedEntity, new()
  {
    var result = new Dictionary<string, TEntity>();
    foreach (var version in versions)
    {
      await foreach (var entity in table.QueryAsync<TEntity>(entity => entity.PartitionKey == version))
      {
        if (entity.IsDeleted) result.Remove(entity.RowKey);
        else result[entity.RowKey] = entity;
      }
    }
    return result;
  }

  private static EntityBlueprint CreateBlueprint(CardEntity card) =>
      CreateBlueprint(card.RowKey, card.CardTypeId, card.AttributesJson, card.TagsJson);

  private static EntityBlueprint CreateBlueprint(string id, string? parentId, string attributesJson, string tagsJson)
  {
    var blueprint = new EntityBlueprint(id) { ParentId = parentId };
    foreach (var attribute in JsonSerializer.Deserialize<Dictionary<string, TypedValue>>(attributesJson)!)
      blueprint.Attributes[attribute.Key] = attribute.Value;
    blueprint.Tags.AddRange(JsonSerializer.Deserialize<List<string>>(tagsJson)!);
    return blueprint;
  }

  private class DeckCard
  {
    public string CardId { get; set; } = string.Empty;
    public int Count { get; set; }
  }
}
