using System.Text.Json.Serialization;
using Cage.Simulation.Events;

namespace Cage.Backend.Editor.GameMode;

public class GameModeDto
{
  public string? Id { get; set; }
  public required string Name { get; set; }
  [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
  [JsonConverter(typeof(TriggersJsonConverter))]
  public List<Trigger>? Triggers { get; set; }
}
