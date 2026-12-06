using System.Net;
using System.Net.Http.Json;
using Cage.Backend.Editor.GameLevel;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Cage.Backend.Editor.Tests;

public class GameLevelEndpointTests : EndpointTest, IClassFixture<WebApplicationFactory<Program>>
{
  public GameLevelEndpointTests(WebApplicationFactory<Program> factory) : base(factory) { }

  [Fact]
  public async Task CreatesGameLevel()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var path = Path(organizationId, titleId, versionId);

    // WHEN
    var response = await httpClient.PostAsJsonAsync(path, new GameLevelDto { Name = "Arena", PlayerCount = 4 });

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var dto = (await response.Content.ReadFromJsonAsync<GameLevelDto>())!;
    Assert.NotNull(dto.Id);
    Assert.Equal("Arena", dto.Name);
    Assert.Equal(4, dto.PlayerCount);
    Assert.Equal($"{path}/{dto.Id}", response.Headers.Location?.OriginalString);
    var stored = Assert.Single(testDao.QueryGameLevelsByTitleVersion(versionId));
    Assert.Equal(dto.Id, stored.RowKey);
    Assert.Equal(dto.Name, stored.Name);
    Assert.Equal(dto.PlayerCount, stored.PlayerCount);
  }

  [Fact]
  public async Task ReadsGameLevel()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(versionId, "Arena", 4);

    // WHEN
    var response = await httpClient.GetAsync($"{Path(organizationId, titleId, versionId)}/{id}");

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var dto = (await response.Content.ReadFromJsonAsync<GameLevelDto>())!;
    Assert.Equal(id, dto.Id);
    Assert.Equal("Arena", dto.Name);
    Assert.Equal(4, dto.PlayerCount);
  }

  [Fact]
  public async Task ListsGameLevels()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(versionId, "Arena", 4);
    await testDao.AddGameLevel(Guid.NewGuid().ToString(), "Other", 2);

    // WHEN
    var response = await httpClient.GetAsync(Path(organizationId, titleId, versionId));

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var dto = Assert.Single((await response.Content.ReadFromJsonAsync<List<GameLevelDto>>())!);
    Assert.Equal(id, dto.Id);
    Assert.Equal("Arena", dto.Name);
    Assert.Equal(4, dto.PlayerCount);
  }

  [Fact]
  public async Task UpdatesGameLevel()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(versionId, "Old", 2);

    // WHEN
    var response = await httpClient.PutAsJsonAsync($"{Path(organizationId, titleId, versionId)}/{id}", new GameLevelDto { Name = "New", PlayerCount = 5 });

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    var stored = Assert.Single(testDao.QueryGameLevelsByTitleVersion(versionId));
    Assert.Equal(id, stored.RowKey);
    Assert.Equal("New", stored.Name);
    Assert.Equal(5, stored.PlayerCount);
    Assert.False(stored.IsDeleted);
  }

  [Fact]
  public async Task ReadsInheritedGameLevel()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(parent, "Arena", 4);
    var child = await testDao.AddVersion(titleId, "2", parent);

    // WHEN
    var response = await httpClient.GetAsync($"{Path(organizationId, titleId, child)}/{id}");

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var dto = (await response.Content.ReadFromJsonAsync<GameLevelDto>())!;
    Assert.Equal(id, dto.Id);
    Assert.Equal("Arena", dto.Name);
    Assert.Equal(4, dto.PlayerCount);
  }

  [Fact]
  public async Task ListsInheritedGameLevels()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(parent, "Arena", 3);
    var child = await testDao.AddVersion(titleId, "2", parent);

    // WHEN
    var response = await httpClient.GetAsync(Path(organizationId, titleId, child));

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var level = Assert.Single((await response.Content.ReadFromJsonAsync<List<GameLevelDto>>())!);
    Assert.Equal(id, level.Id);
    Assert.Equal(3, level.PlayerCount);
  }

  [Fact]
  public async Task UpdatesInheritedGameLevelWithoutChangingParent()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(parent, "Old", 2);
    var child = await testDao.AddVersion(titleId, "2", parent);

    // WHEN
    var response = await httpClient.PutAsJsonAsync($"{Path(organizationId, titleId, child)}/{id}", new GameLevelDto { Name = "New", PlayerCount = 5 });

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    var updated = Assert.Single(testDao.QueryGameLevelsByTitleVersion(child));
    Assert.Equal("New", updated.Name);
    Assert.Equal(5, updated.PlayerCount);
    var original = Assert.Single(testDao.QueryGameLevelsByTitleVersion(parent));
    Assert.Equal("Old", original.Name);
    Assert.Equal(2, original.PlayerCount);
  }

  [Theory]
  [InlineData("update")]
  [InlineData("delete")]
  public async Task ParentChangesPreserveChildSnapshot(string action)
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(parent, "Old", 2);
    var child = await testDao.AddVersion(titleId, "2", parent);
    var path = $"{Path(organizationId, titleId, parent)}/{id}";

    // WHEN
    var response = action == "update"
        ? await httpClient.PutAsJsonAsync(path, new GameLevelDto { Name = "New", PlayerCount = 5 })
        : await httpClient.DeleteAsync(path);

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    var snapshot = Assert.Single(testDao.QueryGameLevelsByTitleVersion(child));
    Assert.Equal(id, snapshot.RowKey);
    Assert.Equal("Old", snapshot.Name);
    Assert.Equal(2, snapshot.PlayerCount);
    Assert.False(snapshot.IsDeleted);
  }

  [Fact]
  public async Task ParentCreateAfterForkCreatesChildTombstone()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var child = await testDao.AddVersion(titleId, "2", parent);

    // WHEN
    var response = await httpClient.PostAsJsonAsync(Path(organizationId, titleId, parent), new GameLevelDto { Name = "Late", PlayerCount = 3 });

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var snapshot = Assert.Single(testDao.QueryGameLevelsByTitleVersion(child));
    Assert.True(snapshot.IsDeleted);
    Assert.Equal(3, snapshot.PlayerCount);
  }

  [Fact]
  public async Task DeletesInheritedGameLevelWithTombstone()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(parent, "Arena", 2);
    var child = await testDao.AddVersion(titleId, "2", parent);

    // WHEN
    var response = await httpClient.DeleteAsync($"{Path(organizationId, titleId, child)}/{id}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.True(Assert.Single(testDao.QueryGameLevelsByTitleVersion(child)).IsDeleted);
    Assert.False(Assert.Single(testDao.QueryGameLevelsByTitleVersion(parent)).IsDeleted);
  }

  [Fact]
  public async Task DeletesRootGameLevel()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var version = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(version, "Arena", 2);

    // WHEN
    var response = await httpClient.DeleteAsync($"{Path(organizationId, titleId, version)}/{id}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryGameLevelsByTitleVersion(version));
  }

  [Theory]
  [InlineData("create", 0)]
  [InlineData("create", -1)]
  [InlineData("update", 0)]
  [InlineData("update", -1)]
  public async Task RejectsNonPositivePlayerCount(string action, int playerCount)
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var version = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(version, "Original", 2);
    var path = Path(organizationId, titleId, version);
    var dto = new GameLevelDto { Name = "New", PlayerCount = playerCount };

    // WHEN
    var response = action == "create" ? await httpClient.PostAsJsonAsync(path, dto)
        : await httpClient.PutAsJsonAsync($"{path}/{id}", dto);

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    var stored = Assert.Single(testDao.QueryGameLevelsByTitleVersion(version));
    Assert.Equal(2, stored.PlayerCount);
  }

  [Theory]
  [InlineData("create")]
  [InlineData("update")]
  public async Task RejectsNameOverMaximumLength(string action)
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var version = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(version, "Original", 2);
    var path = Path(organizationId, titleId, version);
    var dto = new GameLevelDto { Name = new string('a', GameLevelService.MaximumGameLevelNameLength + 1), PlayerCount = 1 };

    // WHEN
    var response = action == "create" ? await httpClient.PostAsJsonAsync(path, dto)
        : await httpClient.PutAsJsonAsync($"{path}/{id}", dto);

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Equal("Original", Assert.Single(testDao.QueryGameLevelsByTitleVersion(version)).Name);
  }

  [Theory]
  [InlineData("create")]
  [InlineData("update")]
  public async Task RejectsWhitespaceName(string action)
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var version = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(version, "Original", 2);
    var path = Path(organizationId, titleId, version);
    var dto = new GameLevelDto { Name = " ", PlayerCount = 1 };

    // WHEN
    var response = action == "create" ? await httpClient.PostAsJsonAsync(path, dto)
        : await httpClient.PutAsJsonAsync($"{path}/{id}", dto);

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Equal("Original", Assert.Single(testDao.QueryGameLevelsByTitleVersion(version)).Name);
  }

  [Fact]
  public async Task CreatesGameLevelAtLimit()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    for (var i = 0; i < GameLevelService.MaximumGameLevelsPerTitle - 1; i++)
    {
      await testDao.AddGameLevel(versionId, $"Level{i}", 1);
    }

    // WHEN
    var response = await httpClient.PostAsJsonAsync(Path(organizationId, titleId, versionId), new GameLevelDto { Name = "Last", PlayerCount = 1 });

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    Assert.Equal(GameLevelService.MaximumGameLevelsPerTitle, testDao.QueryGameLevelsByTitleVersion(versionId).Count);
  }

  [Fact]
  public async Task InheritedGameLevelsCountTowardsLimit()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    for (var i = 0; i < GameLevelService.MaximumGameLevelsPerTitle; i++)
    {
      await testDao.AddGameLevel(parent, $"Level{i}", 1);
    }
    var child = await testDao.AddVersion(titleId, "2", parent);

    // WHEN
    var response = await httpClient.PostAsJsonAsync(Path(organizationId, titleId, child), new GameLevelDto { Name = "Excess", PlayerCount = 1 });

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Empty(testDao.QueryGameLevelsByTitleVersion(child));
  }

  [Theory]
  [InlineData("list")]
  [InlineData("read")]
  [InlineData("create")]
  [InlineData("update")]
  [InlineData("delete")]
  public async Task RejectsUnauthenticatedRequests(string action)
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var version = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(version, "Original", 2);
    var path = Path(organizationId, titleId, version);
    var dto = new GameLevelDto { Name = "New", PlayerCount = 1 };

    // WHEN
    var response = action switch
    {
      "list" => await unauthorizedHttpClient.GetAsync(path),
      "read" => await unauthorizedHttpClient.GetAsync($"{path}/{id}"),
      "create" => await unauthorizedHttpClient.PostAsJsonAsync(path, dto),
      "update" => await unauthorizedHttpClient.PutAsJsonAsync($"{path}/{id}", dto),
      _ => await unauthorizedHttpClient.DeleteAsync($"{path}/{id}")
    };

    // THEN
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    Assert.Equal("Original", Assert.Single(testDao.QueryGameLevelsByTitleVersion(version)).Name);
  }

  [Theory]
  [InlineData("list")]
  [InlineData("read")]
  [InlineData("create")]
  [InlineData("update")]
  [InlineData("delete")]
  public async Task RejectsRequestsInForeignOrganization(string action)
  {
    // GIVEN
    var organizationId = Guid.NewGuid().ToString();
    var titleId = await testDao.AddTitle(organizationId, "Title");
    var version = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(version, "Original", 2);
    var path = Path(organizationId, titleId, version);
    var dto = new GameLevelDto { Name = "New", PlayerCount = 1 };

    // WHEN
    var response = action switch
    {
      "list" => await httpClient.GetAsync(path),
      "read" => await httpClient.GetAsync($"{path}/{id}"),
      "create" => await httpClient.PostAsJsonAsync(path, dto),
      "update" => await httpClient.PutAsJsonAsync($"{path}/{id}", dto),
      _ => await httpClient.DeleteAsync($"{path}/{id}")
    };

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    Assert.Equal("Original", Assert.Single(testDao.QueryGameLevelsByTitleVersion(version)).Name);
  }

  [Theory]
  [InlineData("create")]
  [InlineData("update")]
  [InlineData("delete")]
  public async Task ReadOnlyVersionRejectsChanges(string action)
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var version = testDao.GetInitialVersionId(titleId);
    var id = await testDao.AddGameLevel(version, "Original", 2);
    await testDao.SetVersionReadOnly(titleId, version, true);
    var path = Path(organizationId, titleId, version);
    var dto = new GameLevelDto { Name = "New", PlayerCount = 1 };

    // WHEN
    var response = action switch
    {
      "create" => await httpClient.PostAsJsonAsync(path, dto),
      "update" => await httpClient.PutAsJsonAsync($"{path}/{id}", dto),
      _ => await httpClient.DeleteAsync($"{path}/{id}")
    };

    // THEN
    Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    Assert.Equal("Original", Assert.Single(testDao.QueryGameLevelsByTitleVersion(version)).Name);
  }

  [Theory]
  [InlineData("read")]
  [InlineData("update")]
  [InlineData("delete")]
  public async Task MissingGameLevelReturnsNotFound(string action)
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var version = testDao.GetInitialVersionId(titleId);
    var path = $"{Path(organizationId, titleId, version)}/{Guid.NewGuid()}";

    // WHEN
    var response = action switch
    {
      "read" => await httpClient.GetAsync(path),
      "update" => await httpClient.PutAsJsonAsync(path, new GameLevelDto { Name = "New", PlayerCount = 1 }),
      _ => await httpClient.DeleteAsync(path)
    };

    // THEN
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Theory]
  [InlineData("version")]
  [InlineData("title")]
  [InlineData("organization")]
  [InlineData("pruned")]
  public async Task DeletingContainerCleansUpGameLevels(string container)
  {
    // GIVEN
    var organization = await testDao.AddOrganization("Organization");
    await testDao.AddUserToOrganization(TestAuthHandler.TestUser, organization.RowKey, organization.Name);
    var titleId = await testDao.AddTitle(organization.RowKey, "Title");
    var root = testDao.GetInitialVersionId(titleId);
    var target = container == "pruned"
        ? await testDao.AddVersion(titleId, "2", root, isDeleted: true)
        : container == "version" ? await testDao.AddVersion(titleId, "2", root) : root;
    var deleted = container == "pruned" ? await testDao.AddVersion(titleId, "3", target) : target;
    await testDao.AddGameLevel(target, "Arena", 2);

    // WHEN
    var response = await httpClient.DeleteAsync(container switch
    {
      "organization" => $"/organizations/{organization.RowKey}",
      "title" => $"/organizations/{organization.RowKey}/titles/{titleId}",
      _ => $"/organizations/{organization.RowKey}/titles/{titleId}/versions/{deleted}"
    });

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryGameLevelsByTitleVersion(target));
  }

  private static string Path(string organizationId, string titleId, string versionId)
  {
    return $"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/game-levels";
  }
}
