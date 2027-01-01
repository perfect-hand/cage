using Cage.Backend.Game.Info;
using Cage.Backend.Game.Match;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

// https://learn.microsoft.com/en-us/aspnet/core/tutorials/min-web-api?view=aspnetcore-10.0&tabs=visual-studio-code
var builder = WebApplication.CreateBuilder(args);

// https://learn.microsoft.com/en-us/aspnet/core/security/cors?view=aspnetcore-10.0
var frontendUrl = Environment.GetEnvironmentVariable("CAGE_EDITOR_FRONTEND_URL") ?? "http://localhost:4200";

builder.Services.AddCors(options =>
{
  options.AddDefaultPolicy(
      policy =>
      {
        policy.WithOrigins(frontendUrl)
              .AllowAnyHeader()
              .AllowAnyMethod();
      });
});

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
      options.Authority = "https://81875ece-550a-4647-8561-ef29633bfe62.ciamlogin.com/81875ece-550a-4647-8561-ef29633bfe62/v2.0";
      options.Audience = "2ebc4419-dfb5-4db4-bf12-357ea2612167"; // Game backend application client ID
      options.TokenValidationParameters = new TokenValidationParameters
      {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true
      };
    });
builder.Services.AddAuthorization();

// https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/webapplication?view=aspnetcore-10.0#add-services
builder.Services.AddHttpLogging(options => { });
builder.Services.AddScoped<InfoService>();
builder.Services.AddSingleton<MatchMetadataDao>();
builder.Services.AddSingleton<MatchHistoryDao>();
builder.Services.AddScoped<MatchService>();
builder.Services.AddScoped<MatchHistoryService>();

var app = builder.Build();
app.UseHttpsRedirection();
app.UseHttpLogging();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

var info = app.MapGroup("/info");
info.MapGet("/", GetInfo);

var matches = app.MapGroup("/matches");
matches.MapPost("/", CreateMatch);

var history = app.MapGroup("/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/matches").RequireAuthorization();
history.MapGet("/", GetRecentMatches);
history.MapGet("/{matchId}", GetMatch);

static async Task<IResult> GetInfo(InfoService infoService)
{
  var info = infoService.GetInfo();
  return TypedResults.Ok(info);
}

static async Task<IResult> CreateMatch(MatchService matchService, MatchConfiguration configuration)
{
  try
  {
    var match = await matchService.CreateMatch(configuration);
    return TypedResults.Created($"/matches/{match.Id}", match);
  }
  catch (ArgumentException exception)
  {
    return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, detail: exception.Message);
  }
}

static async Task<IResult> GetRecentMatches(MatchHistoryService matchService, string organizationId, string titleId, string versionId, HttpContext context)
{
  try
  {
    return TypedResults.Ok(await matchService.ReadRecent(organizationId, titleId, versionId, GetUser(context)));
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> GetMatch(MatchHistoryService matchService, string organizationId, string titleId, string versionId, string matchId, HttpContext context)
{
  try
  {
    var match = await matchService.Read(organizationId, titleId, versionId, matchId, GetUser(context));
    return match is null ? TypedResults.NotFound() : TypedResults.Ok(match);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static string? GetUser(HttpContext context) =>
    context.User.Claims.FirstOrDefault(c => c.Type == "preferred_username")?.Value;

app.Run();
