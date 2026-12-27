namespace Cage.Backend.Editor.Match;

public class MatchDto
{
  public required string Id { get; set; }
  public DateTimeOffset StartedAt { get; set; }
  public required string GameModeId { get; set; }
  public required string GameLevelId { get; set; }
}
