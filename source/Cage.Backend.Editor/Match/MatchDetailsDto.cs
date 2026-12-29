using System.Text.Json;

namespace Cage.Backend.Editor.Match;

public class MatchDetailsDto : MatchDto
{
  public JsonElement Match { get; set; }
}
