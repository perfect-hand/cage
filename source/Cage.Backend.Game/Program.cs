using Cage.Backend.Game.Info;
using Cage.Backend.Game.Match;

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

// https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/webapplication?view=aspnetcore-10.0#add-services
builder.Services.AddHttpLogging(options => { });
builder.Services.AddScoped<InfoService>();
builder.Services.AddSingleton<MatchMetadataDao>();
builder.Services.AddScoped<MatchService>();

var app = builder.Build();
app.UseHttpsRedirection();
app.UseHttpLogging();
app.UseCors();

var info = app.MapGroup("/info");
info.MapGet("/", GetInfo);

var matches = app.MapGroup("/matches");
matches.MapPost("/", CreateMatch);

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

app.Run();
