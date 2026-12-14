namespace Cage.Backend.Game.Match;

public class MatchPlayerConfiguration
{
  public int PlayerIndex { get; set; }
  public int TeamIndex { get; set; }
  public required string PlayerId { get; set; }
  public MatchPlayerType PlayerType { get; set; }
  public required string DeckId { get; set; }
}
