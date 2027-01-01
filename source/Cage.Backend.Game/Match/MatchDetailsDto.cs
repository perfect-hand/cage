using System.Text.Json;

namespace Cage.Backend.Game.Match;

public class MatchDetailsDto : MatchHistoryDto
{
  public JsonElement Match { get; set; }
}
