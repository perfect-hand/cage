using Azure.Data.Tables;
using Azure.Identity;
using Cage.Backend.Game.Match.Model;

namespace Cage.Backend.Game.Match;

public class MatchHistoryService
{
  private readonly MatchHistoryDao matches;
  private readonly TableClient usersInOrganizations;
  private readonly TableClient titles;
  private readonly TableClient versions;

  public MatchHistoryService(MatchHistoryDao matches)
  {
    this.matches = matches;
    var editorStorageUri = Environment.GetEnvironmentVariable("CAGE_EDITOR_TABLE_STORAGE_URI");
    var editorStorageConnectionString = Environment.GetEnvironmentVariable("CAGE_EDITOR_TABLE_STORAGE_CONNECTION_STRING") ?? "UseDevelopmentStorage=true";
    var editorTables = editorStorageUri != null
        ? new TableServiceClient(new Uri(editorStorageUri), new DefaultAzureCredential())
        : new TableServiceClient(editorStorageConnectionString);
    usersInOrganizations = editorTables.GetTableClient("UsersInOrganizations");
    titles = editorTables.GetTableClient("Titles");
    versions = editorTables.GetTableClient("TitleVersions");
  }

  public async Task<List<MatchHistoryDto>> ReadRecent(string organizationId, string titleId, string versionId, string? user)
  {
    await EnsureVersionAccess(organizationId, titleId, versionId, user);

    return (await matches.ReadRecent(versionId)).Select(match => new MatchHistoryDto
    {
      Id = match.MatchId,
      StartedAt = match.StartedAt,
      GameModeId = match.GameModeId,
      GameLevelId = match.GameLevelId
    }).ToList();
  }

  public async Task<MatchDetailsDto?> Read(string organizationId, string titleId, string versionId, string matchId, string? user)
  {
    await EnsureVersionAccess(organizationId, titleId, versionId, user);

    var metadata = await matches.Read(versionId, matchId);
    var blob = metadata is null ? null : await matches.ReadBlob(matchId);
    if (metadata is null || blob is null)
    {
      return null;
    }

    return new MatchDetailsDto
    {
      Id = metadata.MatchId,
      StartedAt = metadata.StartedAt,
      GameModeId = metadata.GameModeId,
      GameLevelId = metadata.GameLevelId,
      Match = blob.Value
    };
  }

  private async Task EnsureVersionAccess(string organizationId, string titleId, string versionId, string? user)
  {
    if (string.IsNullOrEmpty(user) ||
        !(await usersInOrganizations.GetEntityIfExistsAsync<UserInOrganizationEntity>(organizationId, user)).HasValue ||
        !(await titles.GetEntityIfExistsAsync<TitleEntity>(organizationId, titleId)).HasValue)
    {
      throw new UnauthorizedAccessException();
    }

    var version = await versions.GetEntityIfExistsAsync<TitleVersionEntity>(titleId, versionId);
    if (!version.HasValue || version.Value is null || version.Value.IsDeleted)
    {
      throw new UnauthorizedAccessException();
    }
  }
}
