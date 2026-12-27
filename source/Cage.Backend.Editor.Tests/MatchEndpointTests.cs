using System.Net;
using System.Net.Http.Json;
using Cage.Backend.Editor.Match;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Cage.Backend.Editor.Tests;

public class MatchEndpointTests : EndpointTest, IClassFixture<WebApplicationFactory<Program>>
{
  public MatchEndpointTests(WebApplicationFactory<Program> factory) : base(factory) { }

  [Fact]
  public async Task ReturnsOnlyLatestMatchesForVersion()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var startedAt = DateTimeOffset.UtcNow;
    for (var i = 0; i < MatchDao.MaximumHistorySize + 2; i++)
    {
      await testDao.AddMatch(versionId, i.ToString(), startedAt.AddMinutes(i), "mode", "level");
    }
    await testDao.AddMatch(Guid.NewGuid().ToString(), "other", startedAt.AddDays(1), "mode", "level");

    // WHEN
    var response = await httpClient.GetAsync(Path(organizationId, titleId, versionId));

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var matches = await response.Content.ReadFromJsonAsync<List<MatchDto>>();
    Assert.NotNull(matches);
    Assert.Equal(MatchDao.MaximumHistorySize, matches.Count);
    Assert.Equal(Enumerable.Range(2, MatchDao.MaximumHistorySize).Reverse().Select(i => i.ToString()), matches.Select(match => match.Id));
    Assert.All(matches, match =>
    {
      Assert.Equal("mode", match.GameModeId);
      Assert.Equal("level", match.GameLevelId);
    });
    Assert.Equal(startedAt.AddMinutes(MatchDao.MaximumHistorySize + 1), matches[0].StartedAt);
  }

  [Fact]
  public async Task RejectsUnauthenticatedHistory()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);

    // WHEN
    var response = await unauthorizedHttpClient.GetAsync(Path(organizationId, titleId, versionId));

    // THEN
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task RejectsHistoryInForeignOrganization()
  {
    // GIVEN
    var organizationId = Guid.NewGuid().ToString();
    var titleId = await testDao.AddTitle(organizationId, "Foreign");
    var versionId = testDao.GetInitialVersionId(titleId);

    // WHEN
    var response = await httpClient.GetAsync(Path(organizationId, titleId, versionId));

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task RejectsVersionFromAnotherTitle()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var otherTitleId = await testDao.AddTitle(organizationId, "Other");
    var versionId = testDao.GetInitialVersionId(otherTitleId);

    // WHEN
    var response = await httpClient.GetAsync(Path(organizationId, titleId, versionId));

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  private static string Path(string organizationId, string titleId, string versionId) =>
      $"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/matches";
}
