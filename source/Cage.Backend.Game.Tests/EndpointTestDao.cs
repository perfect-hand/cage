using System.Text.Json;
using Azure.Data.Tables;
using Azure.Storage.Blobs;
using Cage.Backend.Game.Match;
using Cage.Simulation.Events;
using Cage.Simulation.Expressions;
using Cage.Simulation.Functions;
using Cage.Simulation.Mutations;
using Cage.Simulation.Types;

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

  public async Task<MatchConfiguration> AddMatchData()
  {
    var configuration = new MatchConfiguration
    {
      OrganizationId = Guid.NewGuid().ToString(),
      TitleId = Guid.NewGuid().ToString(),
      TitleVersionId = Guid.NewGuid().ToString(),
      GameModeId = Guid.NewGuid().ToString(),
      GameLevelId = Guid.NewGuid().ToString(),
      Players = new()
    };
    var parent = Guid.NewGuid().ToString();
    var deck1 = Guid.NewGuid().ToString();
    var deck2 = Guid.NewGuid().ToString();
    var card1 = Guid.NewGuid().ToString();
    var card2 = Guid.NewGuid().ToString();
    var cardType = Guid.NewGuid().ToString();
    configuration.Players.Add(new MatchPlayerConfiguration { PlayerIndex = 2, TeamIndex = 0, PlayerId = "human", PlayerType = MatchPlayerType.Human, DeckId = deck1 });
    configuration.Players.Add(new MatchPlayerConfiguration { PlayerIndex = 5, TeamIndex = 1, PlayerId = "ai", PlayerType = MatchPlayerType.AI, DeckId = deck2 });

    await Add("Titles", configuration.OrganizationId, configuration.TitleId);
    await Add("TitleVersions", configuration.TitleId, parent);
    await Add("TitleVersions", configuration.TitleId, configuration.TitleVersionId, ("ParentVersionId", parent));
    await Add("GameModes", parent, configuration.GameModeId);
    await Add("GameLevels", parent, configuration.GameLevelId);
    await Add("CardTypes", parent, cardType, ("TagsJson", "[\"Creature\"]"));
    await Add("Cards", parent, card1, ("CardTypeId", cardType), ("TagsJson", "[\"Old\"]"));
    await Add("Cards", configuration.TitleVersionId, card1, ("CardTypeId", cardType), ("TagsJson", "[\"Updated\"]"));
    await Add("Cards", parent, card2, ("CardTypeId", cardType), ("TagsJson", "[\"Other\"]"));
    await Add("DeckLists", parent, deck1, ("CardsJson", JsonSerializer.Serialize(new[] { new { CardId = card1, Count = 2 } })));
    await Add("DeckLists", configuration.TitleVersionId, deck2, ("CardsJson", JsonSerializer.Serialize(new[] { new { CardId = card2, Count = 1 } })));
    await Add("Triggers", parent, Guid.NewGuid().ToString(), ("OwnerType", "GameMode"), ("OwnerId", configuration.GameModeId), ("DefinitionJson", InitializationTrigger(10)));
    await Add("Triggers", parent, Guid.NewGuid().ToString(), ("OwnerType", "GameMode"), ("OwnerId", "another-mode"), ("DefinitionJson", InitializationTrigger(99)));
    return configuration;
  }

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

  private static string InitializationTrigger(int health) => JsonSerializer.Serialize(new Trigger
  {
    EventName = nameof(MatchInitializationEvent),
    Actions =
    {
      new ForEachEntityMutation
      {
        LoopVariable = "player",
        EntityList = new FunctionExpression
        {
          Function = new FindEntitiesByTagFunction
          {
            Tag = new LiteralExpression { Value = new TypedValue("Player") }
          }
        },
        Mutations =
        {
          new SetIntegerAttributeMutation
          {
            Entity = new VariableExpression { Name = "player" },
            Attribute = "Health",
            NewValue = new LiteralExpression { Value = new TypedValue(health) }
          }
        }
      }
    }
  });
}
