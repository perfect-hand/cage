namespace Cage.Backend.Game.Match;

public class MatchHistoryDto
{
  public required string Id { get; set; }
  public DateTimeOffset StartedAt { get; set; }
  public required string GameModeId { get; set; }
  public required string GameLevelId { get; set; }
}
