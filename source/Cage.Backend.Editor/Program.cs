using System.Text.Json;
using Cage.Backend.Editor.Attribute;
using Cage.Backend.Editor.CardType;
using Cage.Backend.Editor.CardSet;
using Cage.Backend.Editor.Card;
using Cage.Backend.Editor.DeckList;
using Cage.Backend.Editor.GameMode;
using Cage.Backend.Editor.GameLevel;
using Cage.Backend.Editor.Info;
using Cage.Backend.Editor.Organization;
using Cage.Backend.Editor.Tag;
using Cage.Backend.Editor.Title;
using Cage.Backend.Editor.Trigger;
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

// https://learn.microsoft.com/en-us/aspnet/core/fundamentals/minimal-apis/security?view=aspnetcore-10.0
// https://learn.microsoft.com/en-us/aspnet/core/security/authentication/configure-jwt-bearer-authentication?view=aspnetcore-10.0
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
      options.Authority = "https://81875ece-550a-4647-8561-ef29633bfe62.ciamlogin.com/81875ece-550a-4647-8561-ef29633bfe62/v2.0"; // Tenant ID
      options.Audience = "a6791fa3-10da-4339-8097-ba31b7245e02"; // Backend application client ID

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
builder.Services.AddScoped<OrganizationService>();
builder.Services.AddScoped<TitleService>();
builder.Services.AddScoped<TitleVersionService>();
builder.Services.AddScoped<AttributeService>();
builder.Services.AddScoped<TagService>();
builder.Services.AddScoped<CardSetService>();
builder.Services.AddScoped<GameModeService>();
builder.Services.AddScoped<GameLevelService>();
builder.Services.AddScoped<CardTypeService>();
builder.Services.AddScoped<CardService>();
builder.Services.AddScoped<DeckListService>();

var app = builder.Build();
app.UseHttpsRedirection();
app.UseHttpLogging();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

var info = app.MapGroup("/info");
info.MapGet("/", GetInfo);

var organizations = app.MapGroup("/organizations").RequireAuthorization();
organizations.MapGet("/", GetAllOrganizations);
organizations.MapPost("/", CreateOrganization);
organizations.MapPut("/{organizationId}", UpdateOrganization);
organizations.MapDelete("/{organizationId}", DeleteOrganization);

organizations.MapGet("/{organizationId}/titles", GetAllTitles);
organizations.MapPost("/{organizationId}/titles", CreateTitle);
organizations.MapPut("/{organizationId}/titles/{titleId}", UpdateTitle);
organizations.MapDelete("/{organizationId}/titles/{titleId}", DeleteTitle);
organizations.MapGet("/{organizationId}/titles/{titleId}/versions", GetAllTitleVersions);
organizations.MapPost("/{organizationId}/titles/{titleId}/versions", CreateTitleVersion);
organizations.MapPut("/{organizationId}/titles/{titleId}/versions/{versionId}", RenameTitleVersion);
organizations.MapPut("/{organizationId}/titles/{titleId}/versions/{versionId}/read-only", SetTitleVersionReadOnly);
organizations.MapDelete("/{organizationId}/titles/{titleId}/versions/{versionId}", DeleteTitleVersion);

organizations.MapGet("/{organizationId}/titles/{titleId}/versions/{versionId}/attributes", GetAllVersionAttributes);
organizations.MapPost("/{organizationId}/titles/{titleId}/versions/{versionId}/attributes", CreateVersionAttribute);
organizations.MapPut("/{organizationId}/titles/{titleId}/versions/{versionId}/attributes/{attributeId}", UpdateVersionAttribute);
organizations.MapDelete("/{organizationId}/titles/{titleId}/versions/{versionId}/attributes/{attributeId}", DeleteVersionAttribute);

organizations.MapGet("/{organizationId}/titles/{titleId}/versions/{versionId}/tags", GetAllVersionTags);
organizations.MapPost("/{organizationId}/titles/{titleId}/versions/{versionId}/tags", CreateVersionTag);
organizations.MapPut("/{organizationId}/titles/{titleId}/versions/{versionId}/tags/{tagId}", UpdateVersionTag);
organizations.MapDelete("/{organizationId}/titles/{titleId}/versions/{versionId}/tags/{tagId}", DeleteVersionTag);
organizations.MapGet("/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes", GetAllVersionGameModes);
organizations.MapGet("/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes/{gameModeId}", GetVersionGameMode);
organizations.MapPost("/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes", CreateVersionGameMode);
organizations.MapPut("/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes/{gameModeId}", UpdateVersionGameMode);
organizations.MapDelete("/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes/{gameModeId}", DeleteVersionGameMode);
organizations.MapGet("/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes/{gameModeId}/triggers", GetVersionGameModeTriggers);
organizations.MapPost("/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes/{gameModeId}/triggers", CreateVersionGameModeTrigger);
organizations.MapPut("/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes/{gameModeId}/triggers/{triggerId}", UpdateVersionGameModeTrigger);
organizations.MapDelete("/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes/{gameModeId}/triggers/{triggerId}", DeleteVersionGameModeTrigger);

organizations.MapGet("/{organizationId}/titles/{titleId}/versions/{versionId}/game-levels", GetAllVersionGameLevels);
organizations.MapGet("/{organizationId}/titles/{titleId}/versions/{versionId}/game-levels/{gameLevelId}", GetVersionGameLevel);
organizations.MapPost("/{organizationId}/titles/{titleId}/versions/{versionId}/game-levels", CreateVersionGameLevel);
organizations.MapPut("/{organizationId}/titles/{titleId}/versions/{versionId}/game-levels/{gameLevelId}", UpdateVersionGameLevel);
organizations.MapDelete("/{organizationId}/titles/{titleId}/versions/{versionId}/game-levels/{gameLevelId}", DeleteVersionGameLevel);

organizations.MapGet("/{organizationId}/titles/{titleId}/versions/{versionId}/card-sets", GetAllVersionCardSets);
organizations.MapPost("/{organizationId}/titles/{titleId}/versions/{versionId}/card-sets", CreateVersionCardSet);
organizations.MapPut("/{organizationId}/titles/{titleId}/versions/{versionId}/card-sets/{cardSetId}", UpdateVersionCardSet);
organizations.MapDelete("/{organizationId}/titles/{titleId}/versions/{versionId}/card-sets/{cardSetId}", DeleteVersionCardSet);
organizations.MapGet("/{organizationId}/titles/{titleId}/versions/{versionId}/deck-lists", GetAllVersionDeckLists);
organizations.MapGet("/{organizationId}/titles/{titleId}/versions/{versionId}/deck-lists/{deckListId}", GetVersionDeckList);
organizations.MapPost("/{organizationId}/titles/{titleId}/versions/{versionId}/deck-lists", CreateVersionDeckList);
organizations.MapPut("/{organizationId}/titles/{titleId}/versions/{versionId}/deck-lists/{deckListId}", UpdateVersionDeckList);
organizations.MapDelete("/{organizationId}/titles/{titleId}/versions/{versionId}/deck-lists/{deckListId}", DeleteVersionDeckList);
organizations.MapGet("/{organizationId}/titles/{titleId}/versions/{versionId}/card-sets/{cardSetId}/cards", GetAllCards);
organizations.MapPost("/{organizationId}/titles/{titleId}/versions/{versionId}/card-sets/{cardSetId}/cards", CreateCard);
organizations.MapPut("/{organizationId}/titles/{titleId}/versions/{versionId}/card-sets/{cardSetId}/cards/{cardId}", UpdateCard);
organizations.MapDelete("/{organizationId}/titles/{titleId}/versions/{versionId}/card-sets/{cardSetId}/cards/{cardId}", DeleteCard);
organizations.MapGet("/{organizationId}/titles/{titleId}/versions/{versionId}/card-types", GetAllVersionCardTypes);
organizations.MapPost("/{organizationId}/titles/{titleId}/versions/{versionId}/card-types", CreateVersionCardType);
organizations.MapPut("/{organizationId}/titles/{titleId}/versions/{versionId}/card-types/{cardTypeId}", UpdateVersionCardType);
organizations.MapDelete("/{organizationId}/titles/{titleId}/versions/{versionId}/card-types/{cardTypeId}", DeleteVersionCardType);

static async Task<IResult> GetInfo(InfoService infoService)
{
  var info = infoService.GetInfo();
  return TypedResults.Ok(info);
}

static async Task<IResult> GetAllOrganizations(OrganizationService organizationService, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var organizations = await organizationService.ReadAll(user);
    return TypedResults.Ok(organizations);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> CreateOrganization(OrganizationService organizationService, OrganizationDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var organization = await organizationService.Create(dto, user);
    return TypedResults.Created($"/organizations/{organization.Id}", organization);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
}

static async Task<IResult> UpdateOrganization(OrganizationService organizationService, string organizationId, OrganizationDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await organizationService.Update(organizationId, dto, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
}

static async Task<IResult> DeleteOrganization(OrganizationService organizationService, string organizationId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await organizationService.Delete(organizationId, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> GetAllTitles(TitleService titleService, string organizationId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var titles = await titleService.ReadAll(organizationId, user);
    return TypedResults.Ok(titles);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> CreateTitle(TitleService titleService, string organizationId, TitleDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var title = await titleService.Create(organizationId, dto, user);
    return TypedResults.Created($"/organizations/{organizationId}/titles/{title.Id}", title);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
}

static async Task<IResult> UpdateTitle(TitleService titleService, string organizationId, string titleId, TitleDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await titleService.Update(organizationId, titleId, dto, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
}

static async Task<IResult> DeleteTitle(TitleService titleService, string organizationId, string titleId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await titleService.Delete(organizationId, titleId, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> GetAllTitleVersions(TitleVersionService titleVersionService, string organizationId, string titleId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return TypedResults.Ok(await titleVersionService.ReadAll(organizationId, titleId, user));
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> CreateTitleVersion(TitleVersionService titleVersionService, string organizationId, string titleId, TitleVersionDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var version = await titleVersionService.Create(organizationId, titleId, dto, user);
    return TypedResults.Created($"/organizations/{organizationId}/titles/{titleId}/versions/{version.Id}", version);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
}

static async Task<IResult> RenameTitleVersion(TitleVersionService titleVersionService, string organizationId, string titleId, string versionId, TitleVersionDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await titleVersionService.Rename(organizationId, titleId, versionId, dto, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
}

static async Task<IResult> SetTitleVersionReadOnly(TitleVersionService titleVersionService, string organizationId, string titleId, string versionId, TitleVersionReadOnlyDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await titleVersionService.SetReadOnly(organizationId, titleId, versionId, dto.IsReadOnly, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> DeleteTitleVersion(TitleVersionService titleVersionService, string organizationId, string titleId, string versionId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await titleVersionService.Delete(organizationId, titleId, versionId, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> GetAllVersionAttributes(AttributeService attributeService, string organizationId, string titleId, string versionId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return TypedResults.Ok(await attributeService.ReadAll(organizationId, titleId, versionId, user));
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> CreateVersionAttribute(AttributeService attributeService, string organizationId, string titleId, string versionId, AttributeDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var attribute = await attributeService.Create(organizationId, titleId, versionId, dto, user);
    return TypedResults.Created($"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/attributes/{attribute.Id}", attribute);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> UpdateVersionAttribute(AttributeService attributeService, string organizationId, string titleId, string versionId, string attributeId, AttributeDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await attributeService.Update(organizationId, titleId, versionId, attributeId, dto, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> DeleteVersionAttribute(AttributeService attributeService, string organizationId, string titleId, string versionId, string attributeId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await attributeService.Delete(organizationId, titleId, versionId, attributeId, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> GetAllVersionTags(TagService tagService, string organizationId, string titleId, string versionId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return TypedResults.Ok(await tagService.ReadAll(organizationId, titleId, versionId, user));
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> CreateVersionTag(TagService tagService, string organizationId, string titleId, string versionId, TagDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var tag = await tagService.Create(organizationId, titleId, versionId, dto, user);
    return TypedResults.Created($"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/tags/{tag.Id}", tag);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> UpdateVersionTag(TagService tagService, string organizationId, string titleId, string versionId, string tagId, TagDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await tagService.Update(organizationId, titleId, versionId, tagId, dto, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> DeleteVersionTag(TagService tagService, string organizationId, string titleId, string versionId, string tagId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await tagService.Delete(organizationId, titleId, versionId, tagId, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> GetVersionGameMode(GameModeService gameModeService, string organizationId, string titleId, string versionId, string gameModeId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var gameMode = await gameModeService.Read(organizationId, titleId, versionId, gameModeId, user);
    return gameMode is null ? TypedResults.NotFound() : TypedResults.Ok(gameMode);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> GetAllVersionGameModes(GameModeService gameModeService, string organizationId, string titleId, string versionId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return TypedResults.Ok(await gameModeService.ReadAll(organizationId, titleId, versionId, user));
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> CreateVersionGameMode(GameModeService gameModeService, string organizationId, string titleId, string versionId, GameModeDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var gameMode = await gameModeService.Create(organizationId, titleId, versionId, dto, user);
    return TypedResults.Created($"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes/{gameMode.Id}", gameMode);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> UpdateVersionGameMode(GameModeService gameModeService, string organizationId, string titleId, string versionId, string gameModeId, GameModeDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var updated = await gameModeService.Update(organizationId, titleId, versionId, gameModeId, dto, user);
    return updated is null ? TypedResults.NotFound() : TypedResults.NoContent();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> GetVersionGameModeTriggers(GameModeService gameModeService, string organizationId, string titleId, string versionId, string gameModeId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var triggers = await gameModeService.ReadTriggers(organizationId, titleId, versionId, gameModeId, user);
    return triggers is null ? TypedResults.NotFound() : TypedResults.Ok(triggers);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> CreateVersionGameModeTrigger(GameModeService gameModeService, string organizationId, string titleId, string versionId, string gameModeId, HttpRequest request, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var trigger = await ReadTrigger(request);
    if (trigger is null) return TypedResults.BadRequest();
    var created = await gameModeService.CreateTrigger(organizationId, titleId, versionId, gameModeId, trigger, user);
    return created is null
        ? TypedResults.NotFound()
        : TypedResults.Created($"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes/{gameModeId}/triggers/{created.Id}", created);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> UpdateVersionGameModeTrigger(GameModeService gameModeService, string organizationId, string titleId, string versionId, string gameModeId, string triggerId, HttpRequest request, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var trigger = await ReadTrigger(request);
    if (trigger is null) return TypedResults.BadRequest();
    var revision = request.Headers.IfMatch.ToString();
    if (string.IsNullOrWhiteSpace(revision)) throw new ArgumentException("If-Match header is required.");
    var updated = await gameModeService.UpdateTrigger(organizationId, titleId, versionId, gameModeId, triggerId, revision, trigger, user);
    return updated is null ? TypedResults.NotFound() : TypedResults.Ok(updated);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<TriggerDto?> ReadTrigger(HttpRequest request)
{
  try
  {
    using var document = await JsonDocument.ParseAsync(request.Body);
    var root = document.RootElement;
    if (root.ValueKind != JsonValueKind.Object || root.EnumerateObject().Any(property =>
        !(property.NameEquals("id") || property.NameEquals("Id") ||
          property.NameEquals("revision") || property.NameEquals("Revision")) && ContainsNull(property.Value)))
      return null;
    return JsonSerializer.Deserialize<TriggerDto>(root.GetRawText(), new JsonSerializerOptions(JsonSerializerDefaults.Web));
  }
  catch (Exception exception) when (exception is JsonException or ArgumentException or InvalidOperationException or
      KeyNotFoundException or NotSupportedException or MissingMethodException or MemberAccessException or
      System.Reflection.TargetInvocationException or FormatException or OverflowException)
  {
    return null;
  }
}

static bool ContainsNull(JsonElement element) => element.ValueKind switch
{
  JsonValueKind.Null => true,
  JsonValueKind.Array => element.EnumerateArray().Any(ContainsNull),
  JsonValueKind.Object => element.EnumerateObject().Any(property => ContainsNull(property.Value)),
  _ => false
};

static async Task<IResult> DeleteVersionGameModeTrigger(GameModeService gameModeService, string organizationId, string titleId, string versionId, string gameModeId, string triggerId, HttpRequest request, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var revision = request.Headers.IfMatch.ToString();
    if (string.IsNullOrWhiteSpace(revision)) throw new ArgumentException("If-Match header is required.");
    return await gameModeService.DeleteTrigger(organizationId, titleId, versionId, gameModeId, triggerId, revision, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> DeleteVersionGameMode(GameModeService gameModeService, string organizationId, string titleId, string versionId, string gameModeId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await gameModeService.Delete(organizationId, titleId, versionId, gameModeId, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> GetVersionGameLevel(GameLevelService service, string organizationId, string titleId, string versionId, string gameLevelId, HttpContext httpContext)
{
  try
  {
    var level = await service.Read(organizationId, titleId, versionId, gameLevelId, GetUser(httpContext));
    return level is null ? TypedResults.NotFound() : TypedResults.Ok(level);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> GetAllVersionGameLevels(GameLevelService service, string organizationId, string titleId, string versionId, HttpContext httpContext)
{
  try
  {
    return TypedResults.Ok(await service.ReadAll(organizationId, titleId, versionId, GetUser(httpContext)));
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> CreateVersionGameLevel(GameLevelService service, string organizationId, string titleId, string versionId, GameLevelDto dto, HttpContext httpContext)
{
  try
  {
    var level = await service.Create(organizationId, titleId, versionId, dto, GetUser(httpContext));
    return TypedResults.Created($"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/game-levels/{level.Id}", level);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> UpdateVersionGameLevel(GameLevelService service, string organizationId, string titleId, string versionId, string gameLevelId, GameLevelDto dto, HttpContext httpContext)
{
  try
  {
    return await service.Update(organizationId, titleId, versionId, gameLevelId, dto, GetUser(httpContext))
        ? TypedResults.NoContent() : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> DeleteVersionGameLevel(GameLevelService service, string organizationId, string titleId, string versionId, string gameLevelId, HttpContext httpContext)
{
  try
  {
    return await service.Delete(organizationId, titleId, versionId, gameLevelId, GetUser(httpContext))
        ? TypedResults.NoContent() : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> GetAllVersionCardSets(CardSetService cardSetService, string organizationId, string titleId, string versionId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return TypedResults.Ok(await cardSetService.ReadAll(organizationId, titleId, versionId, user));
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> CreateVersionCardSet(CardSetService cardSetService, string organizationId, string titleId, string versionId, CardSetDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var cardSet = await cardSetService.Create(organizationId, titleId, versionId, dto, user);
    return TypedResults.Created($"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/card-sets/{cardSet.Id}", cardSet);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> UpdateVersionCardSet(CardSetService cardSetService, string organizationId, string titleId, string versionId, string cardSetId, CardSetDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await cardSetService.Update(organizationId, titleId, versionId, cardSetId, dto, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> DeleteVersionCardSet(CardSetService cardSetService, string organizationId, string titleId, string versionId, string cardSetId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await cardSetService.Delete(organizationId, titleId, versionId, cardSetId, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> GetAllVersionDeckLists(DeckListService service, string organizationId, string titleId, string versionId, HttpContext httpContext)
{
  try
  {
    return TypedResults.Ok(await service.ReadAll(organizationId, titleId, versionId, GetUser(httpContext)));
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> GetVersionDeckList(DeckListService service, string organizationId, string titleId, string versionId, string deckListId, HttpContext httpContext)
{
  try
  {
    var deckList = await service.Read(organizationId, titleId, versionId, deckListId, GetUser(httpContext));
    return deckList is null ? TypedResults.NotFound() : TypedResults.Ok(deckList);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> CreateVersionDeckList(DeckListService service, string organizationId, string titleId, string versionId, DeckListDto dto, HttpContext httpContext)
{
  try
  {
    var deckList = await service.Create(organizationId, titleId, versionId, dto, GetUser(httpContext));
    return TypedResults.Created($"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/deck-lists/{deckList.Id}", deckList);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> UpdateVersionDeckList(DeckListService service, string organizationId, string titleId, string versionId, string deckListId, DeckListDto dto, HttpContext httpContext)
{
  try
  {
    return await service.Update(organizationId, titleId, versionId, deckListId, dto, GetUser(httpContext))
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> DeleteVersionDeckList(DeckListService service, string organizationId, string titleId, string versionId, string deckListId, HttpContext httpContext)
{
  try
  {
    return await service.Delete(organizationId, titleId, versionId, deckListId, GetUser(httpContext))
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> GetAllCards(CardService cardService, string organizationId, string titleId, string versionId, string cardSetId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return TypedResults.Ok(await cardService.ReadAll(organizationId, titleId, versionId, cardSetId, user));
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> CreateCard(CardService cardService, string organizationId, string titleId, string versionId, string cardSetId, CardDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var card = await cardService.Create(organizationId, titleId, versionId, cardSetId, dto, user);
    return TypedResults.Created($"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/card-sets/{cardSetId}/cards/{card.Id}", card);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> UpdateCard(CardService cardService, string organizationId, string titleId, string versionId, string cardSetId, string cardId, CardDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await cardService.Update(organizationId, titleId, versionId, cardSetId, cardId, dto, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> DeleteCard(CardService cardService, string organizationId, string titleId, string versionId, string cardSetId, string cardId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await cardService.Delete(organizationId, titleId, versionId, cardSetId, cardId, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> GetAllVersionCardTypes(CardTypeService cardTypeService, string organizationId, string titleId, string versionId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return TypedResults.Ok(await cardTypeService.ReadAll(organizationId, titleId, versionId, user));
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
}

static async Task<IResult> CreateVersionCardType(CardTypeService cardTypeService, string organizationId, string titleId, string versionId, CardTypeDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    var cardType = await cardTypeService.Create(organizationId, titleId, versionId, dto, user);
    return TypedResults.Created($"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/card-types/{cardType.Id}", cardType);
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> UpdateVersionCardType(CardTypeService cardTypeService, string organizationId, string titleId, string versionId, string cardTypeId, CardTypeDto dto, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await cardTypeService.Update(organizationId, titleId, versionId, cardTypeId, dto, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (ArgumentException)
  {
    return TypedResults.BadRequest();
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

static async Task<IResult> DeleteVersionCardType(CardTypeService cardTypeService, string organizationId, string titleId, string versionId, string cardTypeId, HttpContext httpContext)
{
  var user = GetUser(httpContext);
  try
  {
    return await cardTypeService.Delete(organizationId, titleId, versionId, cardTypeId, user)
        ? TypedResults.NoContent()
        : TypedResults.NotFound();
  }
  catch (UnauthorizedAccessException)
  {
    return TypedResults.StatusCode(StatusCodes.Status403Forbidden);
  }
  catch (InvalidOperationException)
  {
    return TypedResults.StatusCode(StatusCodes.Status409Conflict);
  }
}

// https://learn.microsoft.com/en-us/aspnet/core/fundamentals/use-http-context?view=aspnetcore-10.0
static string? GetUser(HttpContext httpContext)
{
  return httpContext.User.Claims.FirstOrDefault(c => c.Type == "preferred_username")?.Value;
}

app.Run();
