using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cage.Backend.Game.Match;
using Cage.Simulation.Events;
using Cage.Simulation.Expressions;
using Cage.Simulation.Functions;
using Cage.Simulation.Mutations;
using Cage.Simulation.Types;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.Azurite;

namespace Cage.Backend.Game.Tests;

public class MatchEndpointTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
  private readonly HttpClient httpClient;
  private EndpointTestDao dao = null!;

  // https://testcontainers.com/guides/getting-started-with-testcontainers-for-dotnet/
  // https://testcontainers.com/modules/azurite/?language=dotnet
  private readonly AzuriteContainer azuriteContainer = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:3.37.0").Build();

  public async Task InitializeAsync()
  {
    await azuriteContainer.StartAsync();
    Environment.SetEnvironmentVariable("CAGE_BLOB_STORAGE_CONNECTION_STRING", azuriteContainer.GetConnectionString());
    Environment.SetEnvironmentVariable("CAGE_TABLE_STORAGE_CONNECTION_STRING", azuriteContainer.GetConnectionString());
    dao = new EndpointTestDao(azuriteContainer.GetConnectionString());
  }

  public Task DisposeAsync()
  {
    Environment.SetEnvironmentVariable("CAGE_BLOB_STORAGE_CONNECTION_STRING", null);
    Environment.SetEnvironmentVariable("CAGE_TABLE_STORAGE_CONNECTION_STRING", null);
    return azuriteContainer.DisposeAsync().AsTask();
  }

  public MatchEndpointTests(WebApplicationFactory<Program> factory)
  {
    httpClient = factory.CreateClient();
  }

  [Fact]
  public async Task CreatesMatch()
  {
    // GIVEN
    var configuration = await AddMatchData();
    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);
    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var match = await response.Content.ReadFromJsonAsync<MatchDto>();
    Assert.NotNull(match);
    Assert.NotNull(match.Id);
  }

  [Fact]
  public async Task CreatesPlayerDecksFromVersionedCards()
  {
    // GIVEN
    var configuration = await AddMatchData();
    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);
    // THEN
    var match = await response.Content.ReadFromJsonAsync<MatchDto>();
    Assert.NotNull(match);
    using var stored = await dao.ReadMatch(match.Id);
    var players = Players(stored).OrderBy(player => player.GetProperty("Attributes").GetProperty("PlayerIndex").GetProperty("value").GetInt32()).ToList();
    Assert.Equal(new[] { 2, 5 }, players.Select(player => player.GetProperty("Attributes").GetProperty("PlayerIndex").GetProperty("value").GetInt32()));
    Assert.All(players, player => Assert.Empty(player.GetProperty("Attributes").GetProperty("Hand").GetProperty("value").EnumerateArray()));
    var firstDeck = players[0].GetProperty("Attributes").GetProperty("Deck").GetProperty("value");
    Assert.Equal(2, firstDeck.GetArrayLength());
    Assert.All(firstDeck.EnumerateArray(), card =>
    {
      Assert.Contains(card.GetProperty("Tags").EnumerateArray(), tag => tag.GetString() == "Updated");
      Assert.Contains(card.GetProperty("Tags").EnumerateArray(), tag => tag.GetString() == "Creature");
    });
    var secondDeck = players[1].GetProperty("Attributes").GetProperty("Deck").GetProperty("value");
    Assert.Single(secondDeck.EnumerateArray());
    Assert.Contains(secondDeck[0].GetProperty("Tags").EnumerateArray(), tag => tag.GetString() == "Other");
  }

  [Fact]
  public async Task ExecutesOnlySelectedGameModeTriggers()
  {
    // GIVEN
    var configuration = await AddMatchData();
    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);
    // THEN
    var match = await response.Content.ReadFromJsonAsync<MatchDto>();
    Assert.NotNull(match);
    using var stored = await dao.ReadMatch(match.Id);
    Assert.All(Players(stored), player => Assert.Equal(10, player.GetProperty("Attributes").GetProperty("Health").GetProperty("value").GetInt32()));
  }

  [Fact]
  public async Task PersistsConfiguration()
  {
    // GIVEN
    var configuration = await AddMatchData();
    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);
    // THEN
    var match = await response.Content.ReadFromJsonAsync<MatchDto>();
    Assert.NotNull(match);
    using var stored = await dao.ReadMatch(match.Id);
    var saved = stored.RootElement.GetProperty("Configuration").Deserialize<MatchConfiguration>();
    Assert.NotNull(saved);
    Assert.Equal(JsonSerializer.Serialize(configuration), JsonSerializer.Serialize(saved));
  }

  [Fact]
  public async Task ReturnsInitializedMatch()
  {
    // GIVEN
    var configuration = await AddMatchData();
    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);
    // THEN
    using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    Assert.Equal(configuration.TitleId, body.RootElement.GetProperty("configuration").GetProperty("titleId").GetString());
    var entities = body.RootElement.GetProperty("match").GetProperty("entityManager").GetProperty("entities");
    Assert.Equal(2, entities.EnumerateArray().Count(entity =>
        entity.GetProperty("tags").EnumerateArray().Any(tag => tag.GetString() == "Player")));
  }

  [Fact]
  public async Task RejectsTitleInAnotherOrganization()
  {
    // GIVEN
    var configuration = await AddMatchData();
    configuration.OrganizationId = Guid.NewGuid().ToString();
    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);
    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task RejectsMissingDeck()
  {
    // GIVEN
    var configuration = await AddMatchData();
    configuration.Players[0].DeckId = Guid.NewGuid().ToString();
    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);
    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  [Fact]
  public async Task RejectsMissingRequestBody()
  {
    // GIVEN
    // WHEN
    var response = await httpClient.PostAsync("/matches", null);
    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }

  private static List<JsonElement> Players(JsonDocument stored) =>
      stored.RootElement.GetProperty("Match").GetProperty("EntityManager").GetProperty("Entities").EnumerateArray()
          .Where(entity => entity.GetProperty("Tags").EnumerateArray().Any(tag => tag.GetString() == "Player")).ToList();

  private async Task<MatchConfiguration> AddMatchData()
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

    await dao.AddTitle(configuration.OrganizationId, configuration.TitleId);
    await dao.AddTitleVersion(configuration.TitleId, parent);
    await dao.AddTitleVersion(configuration.TitleId, configuration.TitleVersionId, parent);
    await dao.AddGameMode(parent, configuration.GameModeId);
    await dao.AddGameLevel(parent, configuration.GameLevelId);
    await dao.AddCardType(parent, cardType, "Creature");
    await dao.AddCard(parent, card1, cardType, "Old");
    await dao.AddCard(configuration.TitleVersionId, card1, cardType, "Updated");
    await dao.AddCard(parent, card2, cardType, "Other");
    await dao.AddDeck(parent, deck1, card1, 2);
    await dao.AddDeck(configuration.TitleVersionId, deck2, card2, 1);
    await dao.AddGameModeTrigger(parent, configuration.GameModeId, InitializationTrigger(10));
    await dao.AddGameModeTrigger(parent, "another-mode", InitializationTrigger(99));
    return configuration;
  }

  private static Trigger InitializationTrigger(int health) => new()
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
  };
}
