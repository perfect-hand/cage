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
using Microsoft.AspNetCore.Mvc;
using Testcontainers.Azurite;

namespace Cage.Backend.Game.Tests;

public class MatchEndpointTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
  private readonly WebApplicationFactory<Program> factory;
  private WebApplicationFactory<Program> testFactory = null!;
  private HttpClient httpClient = null!;
  private EndpointTestDao dao = null!;

  // https://testcontainers.com/guides/getting-started-with-testcontainers-for-dotnet/
  // https://testcontainers.com/modules/azurite/?language=dotnet
  private readonly AzuriteContainer azuriteContainer = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:3.37.0")
      .WithCommand("--skipApiVersionCheck")
      .Build();

  public async Task InitializeAsync()
  {
    await azuriteContainer.StartAsync();
    Environment.SetEnvironmentVariable("CAGE_BLOB_STORAGE_CONNECTION_STRING", azuriteContainer.GetConnectionString());
    Environment.SetEnvironmentVariable("CAGE_TABLE_STORAGE_CONNECTION_STRING", azuriteContainer.GetConnectionString());
    dao = new EndpointTestDao(azuriteContainer.GetConnectionString());
    testFactory = factory.WithWebHostBuilder(_ => { });
    httpClient = testFactory.CreateClient();
  }

  public async Task DisposeAsync()
  {
    httpClient.Dispose();
    await testFactory.DisposeAsync();
    Environment.SetEnvironmentVariable("CAGE_BLOB_STORAGE_CONNECTION_STRING", null);
    Environment.SetEnvironmentVariable("CAGE_TABLE_STORAGE_CONNECTION_STRING", null);
    await azuriteContainer.DisposeAsync();
  }

  public MatchEndpointTests(WebApplicationFactory<Program> factory)
  {
    this.factory = factory;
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
    var stored = await dao.ReadMatch(match.Id);
    var players = stored.Match.EntityManager.FindEntitiesByTag("Player").OrderBy(player => player.Attributes["PlayerIndex"].AsInt()).ToList();
    Assert.Equal(new[] { 2, 5 }, players.Select(player => player.Attributes["PlayerIndex"].AsInt()));
    Assert.All(players, player => Assert.Empty(player.Attributes["Hand"].AsEntityList()));
    var firstDeck = players[0].Attributes["Deck"].AsEntityList();
    Assert.Equal(2, firstDeck.Count);
    Assert.All(firstDeck, card =>
    {
      Assert.Contains("Updated", card.Tags);
      Assert.Contains("Creature", card.Tags);
    });
    var secondDeck = players[1].Attributes["Deck"].AsEntityList();
    Assert.Single(secondDeck);
    Assert.Contains("Other", secondDeck[0].Tags);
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
    var stored = await dao.ReadMatch(match.Id);
    Assert.All(stored.Match.EntityManager.FindEntitiesByTag("Player"), player => Assert.Equal(10, player.Attributes["Health"].AsInt()));
  }

  [Fact]
  public async Task PersistsInitializationEvent()
  {
    // GIVEN
    var configuration = await AddMatchData();
    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);
    // THEN
    var match = await response.Content.ReadFromJsonAsync<MatchDto>();
    Assert.NotNull(match);
    var stored = await dao.ReadMatch(match.Id);
    Assert.IsType<MatchInitializationEvent>(Assert.Single(stored.Match.EventManager.HandledEvents));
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
    var stored = await dao.ReadMatch(match.Id);
    Assert.Equal(JsonSerializer.Serialize(configuration), JsonSerializer.Serialize(stored.Configuration));
  }

  [Fact]
  public async Task PersistsMatchHistoryMetadata()
  {
    // GIVEN
    var configuration = await AddMatchData();
    var before = DateTimeOffset.UtcNow;

    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);

    // THEN
    Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    var match = await response.Content.ReadFromJsonAsync<MatchDto>();
    Assert.NotNull(match);
    var metadata = Assert.Single(dao.ReadMatchMetadata(configuration.TitleVersionId));
    Assert.Equal(match.Id, metadata.MatchId);
    Assert.Equal(configuration.GameModeId, metadata.GameModeId);
    Assert.Equal(configuration.GameLevelId, metadata.GameLevelId);
    Assert.InRange(metadata.StartedAt, before, DateTimeOffset.UtcNow);
  }

  [Fact]
  public async Task CreatesMatchMetadataTableWhenMissing()
  {
    // GIVEN
    var configuration = await AddMatchData();
    await dao.DeleteMatchesTable();

    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    Assert.Single(dao.ReadMatchMetadata(configuration.TitleVersionId));
  }

  [Fact]
  public async Task CreatesMatchesConcurrentlyWhenMetadataTableIsMissing()
  {
    // GIVEN
    var configuration = await AddMatchData();
    await dao.DeleteMatchesTable();

    // WHEN
    var responses = await Task.WhenAll(
        httpClient.PostAsJsonAsync("/matches", configuration),
        httpClient.PostAsJsonAsync("/matches", configuration));

    // THEN
    Assert.All(responses, response => Assert.Equal(HttpStatusCode.Created, response.StatusCode));
  }

  [Fact]
  public async Task ReturnsInitializedMatch()
  {
    // GIVEN
    var configuration = await AddMatchData();
    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);
    // THEN
    var body = await response.Content.ReadFromJsonAsync<MatchDto>();
    Assert.NotNull(body);
    Assert.Equal(configuration.TitleId, body.Configuration.TitleId);
    Assert.Equal(2, body.Match.EntityManager.FindEntitiesByTag("Player").Count);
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
    var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
    Assert.Equal($"Deck '{configuration.Players[0].DeckId}' does not exist.", problem?.Detail);
  }

  [Theory]
  [InlineData("version")]
  [InlineData("mode")]
  [InlineData("level")]
  public async Task ReportsMissingVersionedEntity(string entity)
  {
    // GIVEN
    var configuration = await AddMatchData();
    var missingId = Guid.NewGuid().ToString();
    string expected;
    switch (entity)
    {
      case "version":
        configuration.TitleVersionId = missingId;
        expected = $"Title version '{missingId}' does not exist for title '{configuration.TitleId}'.";
        break;
      case "mode":
        configuration.GameModeId = missingId;
        expected = $"Game mode '{missingId}' does not exist.";
        break;
      default:
        configuration.GameLevelId = missingId;
        expected = $"Game level '{missingId}' does not exist.";
        break;
    }
    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);
    // THEN
    var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
    Assert.Equal(expected, problem?.Detail);
  }

  [Fact]
  public async Task ReportsMissingCardTypeAndCard()
  {
    // GIVEN
    var configuration = await AddMatchData();
    var cardId = Guid.NewGuid().ToString();
    var typeId = Guid.NewGuid().ToString();
    var deckId = Guid.NewGuid().ToString();
    await dao.AddCardType(configuration.TitleVersionId, typeId);
    await dao.AddCard(configuration.TitleVersionId, cardId, typeId);
    await dao.AddDeck(configuration.TitleVersionId, deckId, cardId, 1);
    await dao.DeleteCardType(configuration.TitleVersionId, typeId);
    configuration.Players[0].DeckId = deckId;
    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);
    // THEN
    var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
    Assert.Equal($"Card type '{typeId}' for card '{cardId}' does not exist.", problem?.Detail);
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

  [Theory]
  [InlineData("organization", "Organization ID is required.")]
  [InlineData("title", "Title ID is required.")]
  [InlineData("version", "Title version ID is required.")]
  [InlineData("mode", "Game mode ID is required.")]
  [InlineData("level", "Game level ID is required.")]
  [InlineData("players", "At least one player is required.")]
  [InlineData("nullPlayer", "Players cannot contain null entries.")]
  [InlineData("player", "Player ID is required.")]
  [InlineData("deck", "Deck ID is required.")]
  [InlineData("type", "Player type is invalid.")]
  [InlineData("index", "Player indices must be unique.")]
  public async Task ReportsConfigurationValidationErrors(string field, string expectedDetail)
  {
    // GIVEN
    var configuration = await AddMatchData();
    switch (field)
    {
      case "organization": configuration.OrganizationId = ""; break;
      case "title": configuration.TitleId = ""; break;
      case "version": configuration.TitleVersionId = ""; break;
      case "mode": configuration.GameModeId = ""; break;
      case "level": configuration.GameLevelId = ""; break;
      case "players": configuration.Players.Clear(); break;
      case "nullPlayer": configuration.Players.Add(null!); break;
      case "player": configuration.Players[0].PlayerId = ""; break;
      case "deck": configuration.Players[0].DeckId = ""; break;
      case "type": configuration.Players[0].PlayerType = (MatchPlayerType)42; break;
      case "index": configuration.Players[1].PlayerIndex = configuration.Players[0].PlayerIndex; break;
    }
    // WHEN
    var response = await httpClient.PostAsJsonAsync("/matches", configuration);
    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
    Assert.Equal(expectedDetail, problem?.Detail);
  }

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
