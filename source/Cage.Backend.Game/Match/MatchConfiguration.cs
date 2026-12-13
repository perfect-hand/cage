using System.Text.Json.Serialization;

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

public class MatchPlayerConfiguration
{
  public int PlayerIndex { get; set; }
  public int TeamIndex { get; set; }
  public required string PlayerId { get; set; }
  public PlayerType PlayerType { get; set; }
  public required string DeckId { get; set; }
}

[JsonConverter(typeof(JsonStringEnumConverter<PlayerType>))]
public enum PlayerType
{
  Human,
  AI
}
