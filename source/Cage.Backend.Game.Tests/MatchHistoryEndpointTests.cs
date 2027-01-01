using System.Net;
using System.Net.Http.Json;
using System.Net.Http.Headers;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Cage.Backend.Game.Match;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Testcontainers.Azurite;

namespace Cage.Backend.Game.Tests;

[CollectionDefinition("Storage endpoint tests", DisableParallelization = true)]
public class StorageEndpointTestCollection { }

[Collection("Storage endpoint tests")]
public class MatchHistoryEndpointTests : IClassFixture<WebApplicationFactory<Program>>, IAsyncLifetime
{
  private const string GameClientId = "2ebc4419-dfb5-4db4-bf12-357ea2612167";
  private const string EditorClientId = "a6791fa3-10da-4339-8097-ba31b7245e02";
  private static readonly SymmetricSecurityKey SigningKey = new(Encoding.UTF8.GetBytes("test-signing-key-not-a-production-secret"));
  private readonly WebApplicationFactory<Program> factory;
  private WebApplicationFactory<Program> testFactory = null!;
  private HttpClient httpClient = null!;
  private HttpClient unauthorizedHttpClient = null!;
  private EndpointTestDao testDao = null!;
  private readonly AzuriteContainer azuriteContainer = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:3.38.0").Build();

  public MatchHistoryEndpointTests(WebApplicationFactory<Program> factory) => this.factory = factory;

  public async ValueTask InitializeAsync()
  {
    await azuriteContainer.StartAsync();
    Environment.SetEnvironmentVariable("CAGE_TABLE_STORAGE_CONNECTION_STRING", azuriteContainer.GetConnectionString());
    Environment.SetEnvironmentVariable("CAGE_BLOB_STORAGE_CONNECTION_STRING", azuriteContainer.GetConnectionString());
    Environment.SetEnvironmentVariable("CAGE_GAME_BACKEND_CLIENT_ID", GameClientId);
    testDao = new EndpointTestDao(azuriteContainer.GetConnectionString());
    unauthorizedHttpClient = factory.CreateClient();
    testFactory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        services.AddAuthentication(options =>
        {
          options.DefaultAuthenticateScheme = "TestScheme";
          options.DefaultChallengeScheme = "TestScheme";
        }).AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("TestScheme", _ => { })));
    httpClient = testFactory.CreateClient();
    httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("TestScheme");
  }

  public async ValueTask DisposeAsync()
  {
    httpClient.Dispose();
    unauthorizedHttpClient.Dispose();
    await testFactory.DisposeAsync();
    Environment.SetEnvironmentVariable("CAGE_TABLE_STORAGE_CONNECTION_STRING", null);
    Environment.SetEnvironmentVariable("CAGE_BLOB_STORAGE_CONNECTION_STRING", null);
    Environment.SetEnvironmentVariable("CAGE_GAME_BACKEND_CLIENT_ID", null);
    await azuriteContainer.DisposeAsync();
  }

  [Fact]
  public async Task ReturnsOnlyLatestMatchesForVersion()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var startedAt = DateTimeOffset.UtcNow;
    for (var i = 0; i < MatchHistoryDao.MaximumHistorySize + 2; i++)
    {
      await testDao.AddMatch(versionId, i.ToString(), startedAt.AddMinutes(i), "mode", "level");
    }
    await testDao.AddMatch(Guid.NewGuid().ToString(), "other", startedAt.AddDays(1), "mode", "level");

    // WHEN
    var response = await httpClient.GetAsync(Path(organizationId, titleId, versionId));

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var matches = await response.Content.ReadFromJsonAsync<List<MatchHistoryDto>>();
    Assert.NotNull(matches);
    Assert.Equal(MatchHistoryDao.MaximumHistorySize, matches.Count);
    Assert.Equal(Enumerable.Range(2, MatchHistoryDao.MaximumHistorySize).Reverse().Select(i => i.ToString()), matches.Select(match => match.Id));
    Assert.All(matches, match =>
    {
      Assert.Equal("mode", match.GameModeId);
      Assert.Equal("level", match.GameLevelId);
    });
    Assert.Equal(startedAt.AddMinutes(MatchHistoryDao.MaximumHistorySize + 1), matches[0].StartedAt);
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

  [Theory]
  [InlineData(GameClientId, HttpStatusCode.OK)]
  [InlineData(EditorClientId, HttpStatusCode.Unauthorized)]
  public async Task ValidatesGameBackendAudience(string audience, HttpStatusCode expectedStatus)
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    await using var jwtFactory = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, options =>
        {
          options.Authority = null;
          options.Configuration = new OpenIdConnectConfiguration { Issuer = "test-issuer" };
          options.TokenValidationParameters.ValidIssuer = "test-issuer";
          options.TokenValidationParameters.IssuerSigningKey = SigningKey;
        })));
    using var client = jwtFactory.CreateClient();
    var token = new JwtSecurityToken(
        issuer: "test-issuer",
        audience: audience,
        claims: [new Claim("preferred_username", TestAuthHandler.TestUser)],
        expires: DateTime.UtcNow.AddMinutes(5),
        signingCredentials: new SigningCredentials(SigningKey, SecurityAlgorithms.HmacSha256));
    client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", new JwtSecurityTokenHandler().WriteToken(token));

    // WHEN
    var response = await client.GetAsync(Path(organizationId, titleId, versionId));

    // THEN
    Assert.True(response.StatusCode == expectedStatus, $"Expected {expectedStatus}, got {response.StatusCode}: {response.Headers.WwwAuthenticate}");
  }

  [Fact]
  public async Task RejectsHistoryInForeignOrganization()
  {
    // GIVEN
    var organizationId = Guid.NewGuid().ToString();
    var titleId = await testDao.AddTitleWithVersion(organizationId);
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
    var otherTitleId = await testDao.AddTitleWithVersion(organizationId);
    var versionId = testDao.GetInitialVersionId(otherTitleId);

    // WHEN
    var response = await httpClient.GetAsync(Path(organizationId, titleId, versionId));

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task RejectsForeignTitleUnderOwnOrganization()
  {
    // GIVEN
    var (organizationId, _) = await testDao.AddTitleToOwnOrganization();
    var foreignTitle = await testDao.AddTitleWithVersion(Guid.NewGuid().ToString());
    var versionId = testDao.GetInitialVersionId(foreignTitle);

    // WHEN
    var response = await httpClient.GetAsync(Path(organizationId, foreignTitle, versionId));

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task RejectsDeletedVersion()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    await testDao.DeleteTitleVersion(titleId, versionId);

    // WHEN
    var response = await httpClient.GetAsync(Path(organizationId, titleId, versionId));

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task ReturnsMatchDetails()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var startedAt = DateTimeOffset.UtcNow;
    await testDao.AddMatch(versionId, "match-1", startedAt, "mode", "level");
    await testDao.AddMatchBlob("match-1", "{\"entityManager\":{\"entities\":[]},\"eventManager\":{\"handledEvents\":[]}}");

    // WHEN
    var response = await httpClient.GetAsync(Path(organizationId, titleId, versionId) + "/match-1");

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var match = await response.Content.ReadFromJsonAsync<MatchDetailsDto>();
    Assert.NotNull(match);
    Assert.Equal("match-1", match.Id);
    Assert.Equal("mode", match.GameModeId);
    Assert.Equal("level", match.GameLevelId);
    Assert.Equal(startedAt, match.StartedAt);
    Assert.True(match.Match.GetProperty("entityManager").TryGetProperty("entities", out _));
  }

  [Fact]
  public async Task ReturnsNotFoundForUnknownMatch()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);

    // WHEN
    var response = await httpClient.GetAsync(Path(organizationId, titleId, versionId) + "/missing");

    // THEN
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task ReturnsNotFoundForMatchInAnotherVersion()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    await testDao.AddMatch(Guid.NewGuid().ToString(), "other-match", DateTimeOffset.UtcNow, "mode", "level");
    await testDao.AddMatchBlob("other-match", "{}");

    // WHEN
    var response = await httpClient.GetAsync(Path(organizationId, titleId, versionId) + "/other-match");

    // THEN
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task RejectsUnauthenticatedMatchDetails()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);

    // WHEN
    var response = await unauthorizedHttpClient.GetAsync(Path(organizationId, titleId, versionId) + "/match-1");

    // THEN
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task RejectsMatchDetailsInForeignOrganization()
  {
    // GIVEN
    var organizationId = Guid.NewGuid().ToString();
    var titleId = await testDao.AddTitleWithVersion(organizationId);
    var versionId = testDao.GetInitialVersionId(titleId);
    await testDao.AddMatch(versionId, "match-1", DateTimeOffset.UtcNow, "mode", "level");
    await testDao.AddMatchBlob("match-1", "{}");

    // WHEN
    var response = await httpClient.GetAsync(Path(organizationId, titleId, versionId) + "/match-1");

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  private static string Path(string organizationId, string titleId, string versionId) =>
      $"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/matches";
}
