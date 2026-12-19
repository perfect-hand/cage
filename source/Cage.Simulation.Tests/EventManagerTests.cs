using Cage.Simulation.Entities;
using Cage.Simulation.Events;

namespace Cage.Simulation.Tests;

public class EventManagerTests
{
  [Fact]
  public void RecordsEveryHandledEventInOrderWithoutMatchingTriggers()
  {
    var manager = new EventManager();
    var first = new MatchInitializationEvent();
    var second = new IntegerAttributeChangedEvent { Attribute = "Health" };
    var entities = new EntityManager();

    manager.HandleEvent(first, Array.Empty<Trigger>(), entities);
    manager.HandleEvent(second, Array.Empty<Trigger>(), entities);
    manager.HandleEvent(first, Array.Empty<Trigger>(), entities);

    Assert.Equal(new GameEvent[] { first, second, first }, manager.HandledEvents);
  }
}
