using Cage.Simulation.Types;
using System.Text.Json.Serialization;

namespace Cage.Simulation.Entities;

public class Entity
{
  [JsonInclude]
  public int Id { get; private set; }
  [JsonInclude]
  public Dictionary<string, TypedValue> Attributes { get; private set; } = new();
  [JsonInclude]
  public List<string> Tags { get; private set; } = new();

  /// <summary>
  /// Parameterless constructor for JSON deserialization.
  /// </summary>
  public Entity() { }

  public Entity(int id)
  {
    Id = id;
  }
}
