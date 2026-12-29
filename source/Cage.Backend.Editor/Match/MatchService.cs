using Cage.Backend.Editor.Organization;
using Cage.Backend.Editor.Title;

namespace Cage.Backend.Editor.Match;

public class MatchService
{
  private readonly MatchDao matches = new();
  private readonly OrganizationDao organizations = new();
  private readonly TitleDao titles = new();
  private readonly TitleVersionDao versions = new();

  public async Task<List<MatchDto>> ReadRecent(string organizationId, string titleId, string versionId, string? user)
  {
    await EnsureVersionAccess(organizationId, titleId, versionId, user);

    return (await matches.ReadRecent(versionId)).Select(match => new MatchDto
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
    if (string.IsNullOrEmpty(user) || !await organizations.IsUserInOrganization(organizationId, user) ||
        !await titles.TitleExists(organizationId, titleId))
    {
      throw new UnauthorizedAccessException();
    }

    var version = await versions.Get(titleId, versionId);
    if (version is null || version.IsDeleted)
    {
      throw new UnauthorizedAccessException();
    }
  }
}
