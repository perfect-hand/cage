using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
using Cage.Simulation.Entities;

namespace Cage.Simulation.Events;

public class EventManager
{
  private readonly List<GameEvent> handledEvents = new();

  public IReadOnlyList<GameEvent> HandledEvents => handledEvents.AsReadOnly();

  public EventManager()
  {
  }

  [JsonConstructor]
  public EventManager(IReadOnlyList<GameEvent>? handledEvents)
  {
    if (handledEvents != null)
      this.handledEvents.AddRange(handledEvents);
  }

  public IReadOnlyList<Trigger> HandleEvent(GameEvent e, IEnumerable<Trigger> triggers, EntityManager entityManager)
  {
    handledEvents.Add(e);
    var executed = new List<Trigger>();
    var contextBuilder = new EvaluationContextBuilder();
    var context = contextBuilder.BuildContextForEvent(e, entityManager);

    foreach (var trigger in triggers)
    {
      if (!trigger.MatchesEvent(e))
        continue;

      if (!trigger.AreAllConditionsFulfilled(context))
        continue;

      trigger.ExecuteActions(context);
      executed.Add(trigger);
    }

    return executed;
  }
}
