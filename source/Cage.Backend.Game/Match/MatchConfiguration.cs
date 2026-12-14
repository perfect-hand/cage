namespace Cage.Backend.Game.Match;

public class MatchConfiguration
{
  public required string OrganizationId { get; set; }
  public required string TitleId { get; set; }
  public required string TitleVersionId { get; set; }
  public required List<MatchPlayerConfiguration> Players { get; set; }
  public required string GameModeId { get; set; }
  public required string GameLevelId { get; set; }
}
