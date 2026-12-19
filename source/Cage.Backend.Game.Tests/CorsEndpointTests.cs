using Microsoft.AspNetCore.Mvc.Testing;

namespace Cage.Backend.Game.Tests;

public class CorsEndpointTests : IClassFixture<WebApplicationFactory<Program>>
{
  private readonly HttpClient httpClient;

  public CorsEndpointTests(WebApplicationFactory<Program> factory)
  {
    httpClient = factory.CreateClient();
  }

  [Fact]
  public async Task AllowsEditorOriginToStartMatches()
  {
    // GIVEN
    var origin = Environment.GetEnvironmentVariable("CAGE_EDITOR_FRONTEND_URL") ?? "http://localhost:4200";
    using var request = new HttpRequestMessage(HttpMethod.Options, "/matches");
    request.Headers.Add("Origin", origin);
    request.Headers.Add("Access-Control-Request-Method", "POST");
    request.Headers.Add("Access-Control-Request-Headers", "content-type");

    // WHEN
    using var response = await httpClient.SendAsync(request);

    // THEN
    Assert.Equal(origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
  }

  [Fact]
  public async Task DoesNotAllowOtherOriginsToStartMatches()
  {
    // GIVEN
    using var request = new HttpRequestMessage(HttpMethod.Options, "/matches");
    request.Headers.Add("Origin", "https://untrusted.example");
    request.Headers.Add("Access-Control-Request-Method", "POST");

    // WHEN
    using var response = await httpClient.SendAsync(request);

    // THEN
    Assert.False(response.Headers.Contains("Access-Control-Allow-Origin"));
  }
}
