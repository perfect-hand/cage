using System.Text.Json.Serialization;

namespace Cage.Simulation.Events;

[JsonConverter(typeof(GameEventJsonConverter))]
public abstract class GameEvent
{
  public string Name => GetType().Name;
}
