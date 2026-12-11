using System.Text.Json.Serialization;
using Cage.Simulation.Types;

namespace Cage.Simulation.Expressions;

[JsonConverter(typeof(ExpressionJsonConverter))]
public abstract class Expression
{
  public abstract bool IsValid();

  internal abstract TypedValue Evaluate(EvaluationContext context);
}
