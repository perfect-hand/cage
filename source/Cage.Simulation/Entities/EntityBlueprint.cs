using Cage.Simulation.Types;
using System.Text.Json.Serialization;

namespace Cage.Simulation.Entities;

/// <summary>
/// A blueprint for creating entities, containing default attributes and tags.
/// </summary>
public class EntityBlueprint
{
  [JsonInclude]
  public string Id { get; private set; }
  public string? ParentId { get; set; }
  [JsonInclude]
  public Dictionary<string, TypedValue> Attributes { get; private set; } = new();
  [JsonInclude]
  public List<string> Tags { get; private set; } = new();

  /// <summary>
  /// Parameterless constructor for JSON deserialization.
  /// </summary>
  public EntityBlueprint()
  {
    Id = string.Empty;
  }

  public EntityBlueprint(string id)
  {
    Id = id;
  }
}
