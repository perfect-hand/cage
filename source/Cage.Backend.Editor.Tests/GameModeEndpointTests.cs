using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Cage.Backend.Editor.GameMode;
using Cage.Backend.Editor.Trigger;
using Cage.Simulation.Events;
using Cage.Simulation.Entities;
using Cage.Simulation.Expressions;
using Cage.Simulation.Functions;
using Cage.Simulation.Mutations;
using Cage.Simulation.Types;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Cage.Backend.Editor.Tests;

public class GameModeEndpointTests : EndpointTest, IClassFixture<WebApplicationFactory<Program>>
{
  public GameModeEndpointTests(WebApplicationFactory<Program> factory) : base(factory)
  {
  }

  [Fact]
  public async Task GetsAllGameModesOfTitleVersion()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddGameMode(Guid.NewGuid().ToString(), "Other");

    // WHEN
    var response = await httpClient.GetAsync(GameModesPath(organizationId, titleId, versionId));

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var gameModes = await response.Content.ReadFromJsonAsync<List<GameModeDto>>();
    var gameMode = Assert.Single(Assert.IsType<List<GameModeDto>>(gameModes));
    Assert.Equal(gameModeId, gameMode.Id);
    Assert.Equal("Classic", gameMode.Name);
  }


  [Fact]
  public async Task FailsToGetGameModesWithoutAuthentication()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);

    // WHEN
    var response = await unauthorizedHttpClient.GetAsync(GameModesPath(organizationId, titleId, versionId));

    // THEN
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }


  [Fact]
  public async Task FailsToGetGameModesOfTitleInForeignOrganization()
  {
    // GIVEN
    var organizationId = Guid.NewGuid().ToString();
    await testDao.AddUserToOrganization(TestAuthHandler.TestUser, organizationId, "Foreign");
    var titleId = await testDao.AddTitle(Guid.NewGuid().ToString(), "Title");
    var versionId = testDao.GetInitialVersionId(titleId);

    // WHEN
    var response = await httpClient.GetAsync(GameModesPath(organizationId, titleId, versionId));

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }


  [Fact]
  public async Task CreatesGameMode()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);

    // WHEN
    var response = await httpClient.PostAsJsonAsync(GameModesPath(organizationId, titleId, versionId), new GameModeDto { Name = "Campaign" });

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var created = await response.Content.ReadFromJsonAsync<GameModeDto>();
    Assert.NotNull(created?.Id);
    Assert.Equal("Campaign", created.Name);
    Assert.Equal($"{GameModesPath(organizationId, titleId, versionId)}/{created.Id}", response.Headers.Location?.OriginalString);
    var stored = Assert.Single(testDao.QueryGameModesByTitleVersion(versionId));
    Assert.Equal(created.Id, stored.RowKey);
  }


  [Fact]
  public async Task FailsToCreateGameModeWithNameOverMaximumLength()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var dto = new GameModeDto { Name = new string('a', GameModeService.MaximumGameModeNameLength + 1) };

    // WHEN
    var response = await httpClient.PostAsJsonAsync(GameModesPath(organizationId, titleId, versionId), dto);

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }


  [Fact]
  public async Task FailsToCreateGameModeWithWhitespaceName()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);

    // WHEN
    var response = await httpClient.PostAsJsonAsync(GameModesPath(organizationId, titleId, versionId), new GameModeDto { Name = " " });

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }


  [Fact]
  public async Task FailsToCreateMoreThanMaximumGameModesInTitle()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    for (var i = 0; i < GameModeService.MaximumGameModesPerTitle; i++)
    {
      await testDao.AddGameMode(versionId, $"GameMode{i}");
    }

    // WHEN
    var response = await httpClient.PostAsJsonAsync(GameModesPath(organizationId, titleId, versionId), new GameModeDto { Name = "Excess" });

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
  }


  [Fact]
  public async Task FailsToCreateGameModeWithoutAuthentication()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);

    // WHEN
    var response = await unauthorizedHttpClient.PostAsJsonAsync(GameModesPath(organizationId, titleId, versionId), new GameModeDto { Name = "Classic" });

    // THEN
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    Assert.Empty(testDao.QueryGameModesByTitleVersion(versionId));
  }


  [Fact]
  public async Task FailsToCreateGameModeInForeignOrganization()
  {
    // GIVEN
    var foreignOrganizationId = Guid.NewGuid().ToString();
    await testDao.AddUserToOrganization(TestAuthHandler.TestUser, foreignOrganizationId, "Foreign");
    var foreignTitleId = await testDao.AddTitle(Guid.NewGuid().ToString(), "Title");
    var foreignVersionId = testDao.GetInitialVersionId(foreignTitleId);

    // WHEN
    var response = await httpClient.PostAsJsonAsync(
        GameModesPath(foreignOrganizationId, foreignTitleId, foreignVersionId),
        new GameModeDto { Name = "Classic" });

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    Assert.Empty(testDao.QueryGameModesByTitleVersion(foreignVersionId));
  }


  [Fact]
  public async Task UpdatesGameMode()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Old");

    // WHEN
    var response = await httpClient.PutAsJsonAsync(
        $"{GameModesPath(organizationId, titleId, versionId)}/{gameModeId}",
        new GameModeDto { Name = "New" });

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal("New", Assert.Single(testDao.QueryGameModesByTitleVersion(versionId)).Name);
  }


  [Fact]
  public async Task FailsToUpdateGameModeWithNameOverMaximumLength()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Old");
    var dto = new GameModeDto { Name = new string('a', GameModeService.MaximumGameModeNameLength + 1) };

    // WHEN
    var response = await httpClient.PutAsJsonAsync($"{GameModesPath(organizationId, titleId, versionId)}/{gameModeId}", dto);

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Equal("Old", Assert.Single(testDao.QueryGameModesByTitleVersion(versionId)).Name);
  }


  [Fact]
  public async Task FailsToUpdateMissingGameMode()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);

    // WHEN
    var response = await httpClient.PutAsJsonAsync(
        $"{GameModesPath(organizationId, titleId, versionId)}/{Guid.NewGuid()}",
        new GameModeDto { Name = "Missing" });

    // THEN
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }


  [Fact]
  public async Task FailsToUpdateGameModeWithoutAuthentication()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Old");

    // WHEN
    var response = await unauthorizedHttpClient.PutAsJsonAsync(
        $"{GameModesPath(organizationId, titleId, versionId)}/{gameModeId}",
        new GameModeDto { Name = "New" });

    // THEN
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    Assert.Equal("Old", Assert.Single(testDao.QueryGameModesByTitleVersion(versionId)).Name);
  }


  [Fact]
  public async Task FailsToUpdateGameModeInForeignOrganization()
  {
    // GIVEN
    var foreignOrganizationId = Guid.NewGuid().ToString();
    var foreignTitleId = await testDao.AddTitle(foreignOrganizationId, "Title");
    var foreignVersionId = testDao.GetInitialVersionId(foreignTitleId);
    var gameModeId = await testDao.AddGameMode(foreignVersionId, "Old");

    // WHEN
    var response = await httpClient.PutAsJsonAsync(
        $"{GameModesPath(foreignOrganizationId, foreignTitleId, foreignVersionId)}/{gameModeId}",
        new GameModeDto { Name = "New" });

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    Assert.Equal("Old", Assert.Single(testDao.QueryGameModesByTitleVersion(foreignVersionId)).Name);
  }


  [Fact]
  public async Task DeletesGameMode()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");

    // WHEN
    var response = await httpClient.DeleteAsync($"{GameModesPath(organizationId, titleId, versionId)}/{gameModeId}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryGameModesByTitleVersion(versionId));
  }


  [Fact]
  public async Task FailsToDeleteGameModeWithoutAuthentication()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");

    // WHEN
    var response = await unauthorizedHttpClient.DeleteAsync($"{GameModesPath(organizationId, titleId, versionId)}/{gameModeId}");

    // THEN
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    Assert.Single(testDao.QueryGameModesByTitleVersion(versionId));
  }


  [Fact]
  public async Task FailsToDeleteGameModeInForeignOrganization()
  {
    // GIVEN
    var foreignOrganizationId = Guid.NewGuid().ToString();
    var foreignTitleId = await testDao.AddTitle(foreignOrganizationId, "Title");
    var foreignVersionId = testDao.GetInitialVersionId(foreignTitleId);
    var gameModeId = await testDao.AddGameMode(foreignVersionId, "Classic");

    // WHEN
    var response = await httpClient.DeleteAsync($"{GameModesPath(foreignOrganizationId, foreignTitleId, foreignVersionId)}/{gameModeId}");

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    Assert.Single(testDao.QueryGameModesByTitleVersion(foreignVersionId));
  }


  [Fact]
  public async Task DeletesGameModesWhenDeletingTitleVersion()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var rootVersionId = testDao.GetInitialVersionId(titleId);
    var childVersionId = await testDao.AddVersion(titleId, "2.0", rootVersionId);
    var modeId = await testDao.AddGameMode(childVersionId, "Campaign");
    await testDao.AddTriggerSnapshot(childVersionId, GameModeService.TriggerOwnerType, modeId, SampleTriggers());

    // WHEN
    var response = await httpClient.DeleteAsync(
        $"/organizations/{organizationId}/titles/{titleId}/versions/{childVersionId}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryGameModesByTitleVersion(childVersionId));
    Assert.Empty(testDao.QueryTriggers(childVersionId));
  }


  [Fact]
  public async Task DeletesGameModesWhenDeletingTitle()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var modeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggerSnapshot(versionId, GameModeService.TriggerOwnerType, modeId, SampleTriggers());

    // WHEN
    var response = await httpClient.DeleteAsync($"/organizations/{organizationId}/titles/{titleId}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryGameModesByTitleVersion(versionId));
    Assert.Empty(testDao.QueryTriggers(versionId));
  }


  [Fact]
  public async Task GetsGameModeById()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(versionId, "Classic");

    // WHEN
    var response = await httpClient.GetAsync($"{GameModesPath(organizationId, titleId, versionId)}/{id}");

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var mode = await response.Content.ReadFromJsonAsync<GameModeDto>();
    Assert.Equal(id, mode?.Id);
    Assert.Equal("Classic", mode?.Name);
  }

  [Fact]
  public async Task GetsInheritedGameModeById()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(parent, "Classic");
    var child = await testDao.AddVersion(titleId, "2.0", parent);

    // WHEN
    var response = await httpClient.GetAsync($"{GameModesPath(organizationId, titleId, child)}/{id}");

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var mode = await response.Content.ReadFromJsonAsync<GameModeDto>();
    Assert.Equal(id, mode?.Id);
    Assert.Equal("Classic", mode?.Name);
  }

  [Fact]
  public async Task FailsToGetMissingGameModeById()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);

    // WHEN
    var response = await httpClient.GetAsync($"{GameModesPath(organizationId, titleId, versionId)}/{Guid.NewGuid()}");

    // THEN
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task FailsToGetGameModeByIdWithoutAuthentication()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(versionId, "Classic");

    // WHEN
    var response = await unauthorizedHttpClient.GetAsync($"{GameModesPath(organizationId, titleId, versionId)}/{id}");

    // THEN
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task FailsToGetGameModeByIdInForeignOrganization()
  {
    // GIVEN
    var organizationId = Guid.NewGuid().ToString();
    var titleId = await testDao.AddTitle(organizationId, "Title");
    var versionId = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(versionId, "Classic");

    // WHEN
    var response = await httpClient.GetAsync($"{GameModesPath(organizationId, titleId, versionId)}/{id}");

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task ChildReadsInheritedGameMode()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(parent, "Classic");
    var child = await testDao.AddVersion(titleId, "2.0", parent);

    // WHEN
    var response = await httpClient.GetAsync(GameModesPath(organizationId, titleId, child));

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var mode = Assert.Single((await response.Content.ReadFromJsonAsync<List<GameModeDto>>())!);
    Assert.Equal(id, mode.Id);
    Assert.Equal("Classic", mode.Name);
  }

  [Theory]
  [InlineData("update")]
  [InlineData("delete")]
  public async Task ParentChangesPreserveChildSnapshot(string action)
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(parent, "Classic");
    var child = await testDao.AddVersion(titleId, "2.0", parent);
    var path = $"{GameModesPath(organizationId, titleId, parent)}/{id}";

    // WHEN
    var response = action == "update"
        ? await httpClient.PutAsJsonAsync(path, new GameModeDto { Name = "Modern" })
        : await httpClient.DeleteAsync(path);

    // THEN
    Assert.Equal(action == "update" ? HttpStatusCode.OK : HttpStatusCode.NoContent, response.StatusCode);
    var snapshot = Assert.Single(testDao.QueryGameModesByTitleVersion(child));
    Assert.Equal(id, snapshot.RowKey);
    Assert.Equal("Classic", snapshot.Name);
    Assert.False(snapshot.IsDeleted);
  }

  [Fact]
  public async Task ParentCreateAfterForkIsHiddenFromChild()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var child = await testDao.AddVersion(titleId, "2.0", parent);

    // WHEN
    var response = await httpClient.PostAsJsonAsync(GameModesPath(organizationId, titleId, parent), new GameModeDto { Name = "Late" });

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    Assert.True(Assert.Single(testDao.QueryGameModesByTitleVersion(child)).IsDeleted);
  }

  [Fact]
  public async Task DeletingInheritedGameModeCreatesChildTombstone()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(parent, "Classic");
    var child = await testDao.AddVersion(titleId, "2.0", parent);

    // WHEN
    var response = await httpClient.DeleteAsync($"{GameModesPath(organizationId, titleId, child)}/{id}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.True(Assert.Single(testDao.QueryGameModesByTitleVersion(child)).IsDeleted);
    Assert.False(Assert.Single(testDao.QueryGameModesByTitleVersion(parent)).IsDeleted);
  }

  [Fact]
  public async Task InheritedGameModesCountTowardsLimit()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    for (var i = 0; i < GameModeService.MaximumGameModesPerTitle; i++)
    {
      await testDao.AddGameMode(parent, $"Mode{i}");
    }
    var child = await testDao.AddVersion(titleId, "2.0", parent);

    // WHEN
    var response = await httpClient.PostAsJsonAsync(GameModesPath(organizationId, titleId, child), new GameModeDto { Name = "Excess" });

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Empty(testDao.QueryGameModesByTitleVersion(child));
  }

  [Theory]
  [InlineData("create")]
  [InlineData("update")]
  [InlineData("delete")]
  public async Task ReadOnlyVersionRejectsChanges(string action)
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(versionId, "Classic");
    await testDao.SetVersionReadOnly(titleId, versionId, true);
    var path = GameModesPath(organizationId, titleId, versionId);

    // WHEN
    var response = action switch
    {
      "create" => await httpClient.PostAsJsonAsync(path, new GameModeDto { Name = "New" }),
      "update" => await httpClient.PutAsJsonAsync($"{path}/{id}", new GameModeDto { Name = "New" }),
      _ => await httpClient.DeleteAsync($"{path}/{id}")
    };

    // THEN
    Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    Assert.Equal("Classic", Assert.Single(testDao.QueryGameModesByTitleVersion(versionId)).Name);
  }

  [Fact]
  public async Task DeletesGameModesWhenDeletingOrganization()
  {
    // GIVEN
    var organization = await testDao.AddOrganization("Organization");
    await testDao.AddUserToOrganization(TestAuthHandler.TestUser, organization.RowKey, organization.Name);
    var titleId = await testDao.AddTitle(organization.RowKey, "Title");
    var versionId = testDao.GetInitialVersionId(titleId);
    var modeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggerSnapshot(versionId, GameModeService.TriggerOwnerType, modeId, SampleTriggers());

    // WHEN
    var response = await httpClient.DeleteAsync($"/organizations/{organization.RowKey}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryGameModesByTitleVersion(versionId));
    Assert.Empty(testDao.QueryTriggers(versionId));
  }

  [Fact]
  public async Task DeletesGameModesWhenPruningDeletedAncestor()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var root = testDao.GetInitialVersionId(titleId);
    var deletedParent = await testDao.AddVersion(titleId, "2.0", root, isDeleted: true);
    var child = await testDao.AddVersion(titleId, "3.0", deletedParent);
    var modeId = await testDao.AddGameMode(deletedParent, "Classic");
    await testDao.AddTriggerSnapshot(deletedParent, GameModeService.TriggerOwnerType, modeId, SampleTriggers());

    // WHEN
    var response = await httpClient.DeleteAsync($"/organizations/{organizationId}/titles/{titleId}/versions/{child}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryGameModesByTitleVersion(deletedParent));
    Assert.Empty(testDao.QueryTriggers(deletedParent));
  }

  [Fact]
  public async Task CreatesGameModeWithPolymorphicTriggers()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var triggers = SampleTriggers();

    // WHEN
    var response = await httpClient.PostAsJsonAsync(GameModesPath(organizationId, titleId, versionId),
        new GameModeDto { Name = "Classic", Triggers = triggers });

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var created = (await response.Content.ReadFromJsonAsync<GameModeDto>())!;
    Assert.All(created.Triggers!, trigger => Assert.NotNull(trigger.Id));
    created.Triggers!.ForEach(trigger => trigger.Id = null);
    Assert.Equal(JsonSerializer.Serialize(triggers), JsonSerializer.Serialize(created.Triggers));
    Assert.Single(testDao.QueryTriggers(versionId), row => !row.IsManifest);
    Assert.False(testDao.GetRawGameMode(versionId, created.Id!).ContainsKey("TriggersJson"));
  }

  [Fact]
  public async Task ReadsStoredTriggers()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var triggers = SampleTriggers();
    var id = await testDao.AddGameMode(versionId, "Classic", triggers);

    // WHEN
    var response = await httpClient.GetAsync($"{GameModesPath(organizationId, titleId, versionId)}/{id}");

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var mode = (await response.Content.ReadFromJsonAsync<GameModeDto>())!;
    Assert.Equal(triggers[0].EventName, Assert.Single(mode.Triggers!).EventName);
    Assert.NotNull(mode.Triggers![0].Id);
  }

  [Fact]
  public async Task NameOnlyUpdatePreservesTriggers()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var triggers = SampleTriggers();
    var id = await testDao.AddGameMode(versionId, "Classic", triggers);

    // WHEN
    var response = await httpClient.PutAsJsonAsync($"{GameModesPath(organizationId, titleId, versionId)}/{id}",
        new GameModeDto { Name = "Renamed" });

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal(triggers[0].EventName, Assert.Single((await response.Content.ReadFromJsonAsync<GameModeDto>())!.Triggers!).EventName);
    Assert.False(testDao.GetRawGameMode(versionId, id).ContainsKey("TriggersJson"));
  }

  [Fact]
  public async Task NullTriggersOnUpdatePreserveTriggers()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var triggers = SampleTriggers();
    var id = await testDao.AddGameMode(versionId, "Classic", triggers);
    var body = new StringContent("{\"name\":\"Renamed\",\"triggers\":null}", Encoding.UTF8, "application/json");

    // WHEN
    var response = await httpClient.PutAsync($"{GameModesPath(organizationId, titleId, versionId)}/{id}", body);

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal(triggers[0].EventName, Assert.Single((await response.Content.ReadFromJsonAsync<GameModeDto>())!.Triggers!).EventName);
  }

  [Fact]
  public async Task CreatesGameModeWithEmptyTriggersByDefault()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);

    // WHEN
    var response = await httpClient.PostAsJsonAsync(GameModesPath(organizationId, titleId, versionId), new GameModeDto { Name = "Classic" });

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    Assert.Empty((await response.Content.ReadFromJsonAsync<GameModeDto>())!.Triggers!);
  }

  [Fact]
  public async Task UpdateCanClearTriggers()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(versionId, "Classic", SampleTriggers());

    // WHEN
    var response = await httpClient.PutAsJsonAsync($"{GameModesPath(organizationId, titleId, versionId)}/{id}",
        new GameModeDto { Name = "Classic", Triggers = new() });

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Empty((await response.Content.ReadFromJsonAsync<GameModeDto>())!.Triggers!);
  }

  [Fact]
  public async Task ParentTriggerUpdatePreservesChildSnapshot()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var triggers = SampleTriggers();
    var id = await testDao.AddGameMode(parent, "Classic", triggers);
    var child = await testDao.AddVersion(titleId, "Child", parent);

    // WHEN
    var response = await httpClient.PutAsJsonAsync($"{GameModesPath(organizationId, titleId, parent)}/{id}",
        new GameModeDto { Name = "Classic", Triggers = new() });

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Single(testDao.QueryTriggers(child), row => !row.IsManifest);
  }

  [Theory]
  [InlineData(true)]
  [InlineData(false)]
  public async Task RejectsOversizedTriggers(bool create)
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(versionId, "Classic");
    var triggers = SampleTriggers();
    triggers[0].Conditions[0].Right = new LiteralExpression(new TypedValue(new string('a', TriggerService.MaximumTriggerJsonPropertySize / 2)));
    var dto = new GameModeDto { Name = "Classic", Triggers = triggers };
    var path = GameModesPath(organizationId, titleId, versionId);

    // WHEN
    var response = create ? await httpClient.PostAsJsonAsync(path, dto) : await httpClient.PutAsJsonAsync($"{path}/{id}", dto);

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Empty(testDao.QueryTriggers(versionId));
  }

  [Theory]
  [InlineData("[null]")]
  [InlineData("[{\"eventName\":\"E\",\"actions\":[{}]}]")]
  [InlineData("[{\"eventName\":\"E\",\"conditions\":[{\"left\":{},\"right\":{}}]}]")]
  [InlineData("[{\"eventName\":\"E\",\"actions\":[{\"$type\":\"Mutation\"}]}]")]
  [InlineData("[{\"eventName\":\"Unknown\",\"conditions\":[],\"actions\":[]}]")]
  [InlineData("[{\"eventName\":\"MatchInitializationEvent\",\"actions\":[{\"$type\":\"RepeatMutation\"}]}]")]
  [InlineData("[{\"eventName\":\"MatchInitializationEvent\",\"actions\":[{\"$type\":\"RepeatMutation\",\"times\":{\"$type\":\"FunctionExpression\",\"function\":{\"$type\":\"AddFunction\"}}}]}]")]
  [InlineData("[{\"eventName\":\"MatchInitializationEvent\",\"actions\":[{\"$type\":\"CompositeMutation\",\"mutations\":null}]}]")]
  [InlineData("[{\"eventName\":\"MatchInitializationEvent\",\"conditions\":[{\"left\":{\"$type\":\"LiteralExpression\",\"value\":{\"type\":\"Entity\",\"value\":null}},\"right\":{\"$type\":\"VariableExpression\",\"name\":\"x\"}}]}]")]
  public async Task RejectsMalformedTriggers(string triggersJson)
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var body = new StringContent($"{{\"name\":\"Classic\",\"triggers\":{triggersJson}}}", Encoding.UTF8, "application/json");

    // WHEN
    var response = await httpClient.PostAsync(GameModesPath(organizationId, titleId, versionId), body);

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Empty(testDao.QueryGameModesByTitleVersion(versionId));
  }

  [Fact]
  public async Task UpdateReordersTriggersWithoutChangingIds()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(versionId, "Classic");
    var triggers = new List<TriggerDto>
    {
      new() { EventName = "MatchInitializationEvent" },
      new() { EventName = "MatchInitializationEvent" }
    };
    await testDao.AddTriggerSnapshot(versionId, GameModeService.TriggerOwnerType, id, triggers);
    var ids = triggers.Select(t => t.Id).Reverse().ToArray();
    triggers.Reverse();

    // WHEN
    var response = await httpClient.PutAsJsonAsync($"{GameModesPath(organizationId, titleId, versionId)}/{id}",
        new GameModeDto { Name = "Classic", Triggers = triggers });

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var saved = (await response.Content.ReadFromJsonAsync<GameModeDto>())!;
    Assert.Equal(ids, saved.Triggers!.Select(t => t.Id));
    Assert.Equal(ids, testDao.QueryTriggers(versionId).Where(row => !row.IsManifest).OrderBy(row => row.Order).Select(row => row.TriggerId));
    Assert.Equal(3, testDao.QueryTriggers(versionId).Count);
  }

  [Fact]
  public async Task ParentAdditionPreservesEmptyChildSnapshot()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(parent, "Classic");
    var child = await testDao.AddVersion(titleId, "Child", parent);

    // WHEN
    var response = await httpClient.PutAsJsonAsync($"{GameModesPath(organizationId, titleId, parent)}/{id}",
        new GameModeDto { Name = "Classic", Triggers = SampleTriggers() });

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var manifest = Assert.Single(testDao.QueryTriggers(child));
    Assert.True(manifest.IsManifest);
    Assert.Equal(0, manifest.Count);
  }

  [Fact]
  public async Task LegacyReadDoesNotRemoveInlineData()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(versionId, "Classic", SampleTriggers());

    // WHEN
    var response = await httpClient.GetAsync($"{GameModesPath(organizationId, titleId, versionId)}/{id}");

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.NotNull(Assert.Single((await response.Content.ReadFromJsonAsync<GameModeDto>())!.Triggers!).Id);
    Assert.True(testDao.GetRawGameMode(versionId, id).ContainsKey("TriggersJson"));
    Assert.Empty(testDao.QueryTriggers(versionId));
  }

  [Fact]
  public async Task ExistingManifestTakesPrecedenceOverLegacyPayload()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameMode(versionId, "Classic", SampleTriggers());
    await testDao.AddTriggerSnapshot(versionId, GameModeService.TriggerOwnerType, id, new());

    // WHEN
    var response = await httpClient.GetAsync($"{GameModesPath(organizationId, titleId, versionId)}/{id}");

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Empty((await response.Content.ReadFromJsonAsync<GameModeDto>())!.Triggers!);
  }

  [Fact]
  public async Task MultipleTriggersCanExceedFormerAggregateLimit()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var triggers = SampleTriggers();
    triggers[0].Conditions[0].Right = new LiteralExpression(new TypedValue(new string('a', TriggerService.MaximumTriggerJsonPropertySize / 3)));
    triggers.AddRange(SampleTriggers());
    triggers[1].Conditions[0].Right = new LiteralExpression(new TypedValue(new string('b', TriggerService.MaximumTriggerJsonPropertySize / 3)));

    // WHEN
    var response = await httpClient.PostAsJsonAsync(GameModesPath(organizationId, titleId, versionId),
        new GameModeDto { Name = "Classic", Triggers = triggers });

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    Assert.Equal(2, testDao.QueryTriggers(versionId).Count(row => !row.IsManifest));
  }

  private static List<TriggerDto> SampleTriggers()
  {
    var entity = new Entity(42);
    entity.Tags.Add("Player");
    entity.Attributes["Health"] = new TypedValue(10);
    Expression player = new VariableExpression("player");
    Expression deck = new FunctionExpression(new EntityAttributeValueFunction
    {
      Entity = player,
      AttributeName = new LiteralExpression(new TypedValue("Deck"))
    });
    return
      new()
      {
        new TriggerDto
        {
          EventName = "MatchInitializationEvent",
          Conditions = new()
          {
            new ExpressionCondition
            {
              Left = new VariableExpression("player"),
              Operator = ComparisonOperator.Equal,
              Right = new LiteralExpression(new TypedValue(entity))
            },
            new ExpressionCondition
            {
              Left = new LiteralExpression(new TypedValue(new List<Entity> { entity })),
              Right = new LiteralExpression(new TypedValue(1))
            }
          },
          Actions = new()
          {
            new ForEachEntityMutation
            {
              LoopVariable = "player",
              EntityList = new FunctionExpression(new FindEntitiesByTagFunction { Tag = new LiteralExpression(new TypedValue("Player")) }),
              Mutations = new()
              {
                new ShuffleEntityListMutation { Entity = player, Attribute = "Deck" },
                new RepeatMutation
                {
                  Times = new LiteralExpression(new TypedValue(2)),
                  Mutations = new()
                  {
                    new MoveEntityMutation
                    {
                      EntityToMove = new FunctionExpression(new EntityAtIndexFunction { EntityList = deck, ListIndex = new LiteralExpression(new TypedValue(0)) }),
                      SourceEntity = player, SourceAttribute = "Deck", TargetEntity = player, TargetAttribute = "Hand"
                    }
                  }
                },
                new SetIntegerAttributeMutation { Entity = player, Attribute = "Health", NewValue = new LiteralExpression(new TypedValue(10)) }
              }
            }
          }
        }
      };
  }

  private static string GameModesPath(string organizationId, string titleId, string versionId)
  {
    return $"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes";
  }
}
