using System.Text.Json.Serialization;

namespace Cage.Simulation.Events;

[JsonPolymorphic]
[JsonDerivedType(typeof(MatchInitializationEvent), nameof(MatchInitializationEvent))]
[JsonDerivedType(typeof(IntegerAttributeChangedEvent), nameof(IntegerAttributeChangedEvent))]
public abstract class GameEvent
{
  public string Name => GetType().Name;
}
