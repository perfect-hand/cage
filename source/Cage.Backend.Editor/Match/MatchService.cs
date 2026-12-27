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

    return (await matches.ReadRecent(versionId)).Select(match => new MatchDto
    {
      Id = match.MatchId,
      StartedAt = match.StartedAt,
      GameModeId = match.GameModeId,
      GameLevelId = match.GameLevelId
    }).ToList();
  }
}
