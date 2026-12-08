using System.Text.Json.Serialization;
using Cage.Simulation.Expressions;
using Cage.Simulation.Events;
using Cage.Simulation.Mutations;

namespace Cage.Backend.Editor.Trigger;

public class TriggerDto
{
  [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
  public string? Id { get; set; }
  [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
  public string? Revision { get; set; }
  public int Order { get; set; }
  public string EventName { get; set; } = string.Empty;
  public List<ExpressionCondition> Conditions { get; set; } = new();
  public List<Mutation> Actions { get; set; } = new();
}
