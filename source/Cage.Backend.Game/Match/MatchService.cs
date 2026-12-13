using System.Text.Json;
using Azure.Data.Tables;
using Azure.Identity;
using Azure.Storage.Blobs;
using Cage.Simulation.Entities;
using Cage.Simulation.Events;
using Cage.Simulation.Types;

namespace Cage.Backend.Game.Match;

public class MatchService(ILogger<MatchService> logger)
{
  public async Task<MatchDto> CreateMatch(MatchConfiguration configuration)
  {
    var match = new MatchDto
    {
      Id = Guid.NewGuid().ToString(),
      Configuration = configuration,
      Match = await Initialize(configuration)
    };

    // Use CAGE_BLOB_STORAGE_URI to connect to Azure Blob Storage in production.
    // Use CAGE_BLOB_STORAGE_CONNECTION_STRING for connecting to Azurite in Testcontainers where ports can differ and HTTPS is not supported.
    // Fall back to default connection string for local development.
    // See https://learn.microsoft.com/en-us/azure/storage/common/storage-connect-azurite?tabs=blob-storage
    var storageUri = Environment.GetEnvironmentVariable("CAGE_BLOB_STORAGE_URI");
    var storageConnectionString = Environment.GetEnvironmentVariable("CAGE_BLOB_STORAGE_CONNECTION_STRING") ?? "UseDevelopmentStorage=true";

    // See https://learn.microsoft.com/en-us/azure/storage/blobs/storage-quickstart-blobs-dotnet?tabs=net-cli%2Cmanaged-identity%2Croles-azure-portal%2Csign-in-azure-cli%2Cidentity-netcore-cli&pivots=blob-storage-quickstart-scratch
    var blobServiceClient = storageUri != null
        ? new BlobServiceClient(new Uri(storageUri), new DefaultAzureCredential())
        : new BlobServiceClient(storageConnectionString);

    var containerName = "matches-" + match.Id;
    var containerClient = await blobServiceClient.CreateBlobContainerAsync(containerName);
    var blobClient = containerClient.Value.GetBlobClient("match.json");
    await blobClient.UploadAsync(BinaryData.FromObjectAsJson(match), true);

    logger.LogInformation("Match {} created.", match.Id);
    return match;
  }

  private static async Task<Simulation.Match> Initialize(MatchConfiguration configuration)
  {
    var uri = Environment.GetEnvironmentVariable("CAGE_TABLE_STORAGE_URI");
    var connectionString = Environment.GetEnvironmentVariable("CAGE_TABLE_STORAGE_CONNECTION_STRING") ?? "UseDevelopmentStorage=true";
    var tables = uri != null
        ? new TableServiceClient(new Uri(uri), new DefaultAzureCredential())
        : new TableServiceClient(connectionString);
    if (string.IsNullOrWhiteSpace(configuration.OrganizationId) || string.IsNullOrWhiteSpace(configuration.TitleId) ||
        string.IsNullOrWhiteSpace(configuration.TitleVersionId) || string.IsNullOrWhiteSpace(configuration.GameModeId) ||
        string.IsNullOrWhiteSpace(configuration.GameLevelId) || configuration.Players is null ||
        configuration.Players.Count == 0 || configuration.Players.Any(player => player is null ||
            string.IsNullOrWhiteSpace(player.PlayerId) || string.IsNullOrWhiteSpace(player.DeckId) ||
            !Enum.IsDefined(player.PlayerType)) ||
        configuration.Players.Select(player => player.PlayerIndex).Distinct().Count() != configuration.Players.Count)
    {
      throw new ArgumentException("Invalid match configuration.");
    }

    var title = await tables.GetTableClient("Titles").GetEntityIfExistsAsync<TableEntity>(configuration.OrganizationId, configuration.TitleId);
    if (!title.HasValue) throw new ArgumentException("Title does not exist in the organization.");

    var versions = new List<string>();
    var visited = new HashSet<string>();
    string? versionId = configuration.TitleVersionId;
    while (versionId is not null)
    {
      if (!visited.Add(versionId)) throw new InvalidOperationException("The title version hierarchy is invalid.");
      var version = await tables.GetTableClient("TitleVersions").GetEntityIfExistsAsync<TableEntity>(configuration.TitleId, versionId);
      if (!version.HasValue || version.Value is null || (versions.Count == 0 && version.Value.GetBoolean("IsDeleted") == true))
        throw new ArgumentException("Title version does not exist.");
      versions.Add(versionId);
      versionId = version.Value.GetString("ParentVersionId");
    }
    versions.Reverse();

    var decks = await ReadVersioned(tables, "DeckLists", versions);
    var cards = await ReadVersioned(tables, "Cards", versions);
    var cardTypes = await ReadVersioned(tables, "CardTypes", versions);
    var modes = await ReadVersioned(tables, "GameModes", versions);
    var levels = await ReadVersioned(tables, "GameLevels", versions);
    if (!modes.ContainsKey(configuration.GameModeId) || !levels.ContainsKey(configuration.GameLevelId))
      throw new ArgumentException("Game mode or game level does not exist.");

    var playerDecks = new List<List<string>>();
    foreach (var player in configuration.Players)
    {
      if (!decks.TryGetValue(player.DeckId, out var deck)) throw new ArgumentException("Deck does not exist.");
      var entries = JsonSerializer.Deserialize<List<DeckCard>>(deck.GetString("CardsJson") ?? "[]")
          ?? throw new InvalidOperationException("Invalid deck.");
      if (entries.Any(entry => entry.Count <= 0 || !cards.ContainsKey(entry.CardId)) ||
          entries.Sum(entry => (long)entry.Count) > 1000)
        throw new ArgumentException("Deck contains invalid cards.");
      playerDecks.Add(entries.SelectMany(entry => Enumerable.Repeat(entry.CardId, entry.Count)).ToList());
    }

    var registry = new EntityBlueprintRegistry();
    foreach (var type in cardTypes.Values)
      registry.Register(CreateBlueprint(type, type.GetString("ParentId")));
    foreach (var cardId in playerDecks.SelectMany(deck => deck).Distinct())
    {
      var card = cards[cardId];
      var typeId = card.GetString("CardTypeId");
      if (typeId is null || !cardTypes.ContainsKey(typeId)) throw new ArgumentException("Card type does not exist.");
      registry.Register(CreateBlueprint(card, typeId));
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

    var triggers = (await ReadVersioned(tables, "Triggers", versions)).Values
        .Where(trigger => trigger.GetString("OwnerType") == "GameMode" && trigger.GetString("OwnerId") == configuration.GameModeId)
        .Select(trigger => JsonSerializer.Deserialize<Trigger>(trigger.GetString("DefinitionJson")!)
            ?? throw new InvalidOperationException("Invalid trigger."))
        .ToList();
    new EventManager().HandleEvent(new MatchInitializationEvent(), triggers, entityManager);
    return match;
  }

  private static async Task<Dictionary<string, TableEntity>> ReadVersioned(TableServiceClient tables, string tableName, List<string> versions)
  {
    var result = new Dictionary<string, TableEntity>();
    var table = tables.GetTableClient(tableName);
    foreach (var version in versions)
    {
      await foreach (var entity in table.QueryAsync<TableEntity>(entity => entity.PartitionKey == version))
      {
        if (entity.GetBoolean("IsDeleted") == true) result.Remove(entity.RowKey);
        else result[entity.RowKey] = entity;
      }
    }
    return result;
  }

  private static EntityBlueprint CreateBlueprint(TableEntity entity, string? parentId)
  {
    var blueprint = new EntityBlueprint(entity.RowKey) { ParentId = parentId };
    foreach (var attribute in JsonSerializer.Deserialize<Dictionary<string, TypedValue>>(entity.GetString("AttributesJson") ?? "{}")!)
      blueprint.Attributes[attribute.Key] = attribute.Value;
    blueprint.Tags.AddRange(JsonSerializer.Deserialize<List<string>>(entity.GetString("TagsJson") ?? "[]")!);
    return blueprint;
  }

  private class DeckCard
  {
    public string CardId { get; set; } = string.Empty;
    public int Count { get; set; }
  }
}
