using System.Linq;
using Cage.Simulation.Entities;
using Cage.Simulation.Events;
using System.Text.Json.Serialization;

namespace Cage.Simulation;

public class Match
{
  private readonly EntityManager entityManager;

  public EntityManager EntityManager => entityManager;
  public EventManager EventManager { get; }

  public Match() : this(new EntityManager())
  {
  }

  [JsonConstructor]
  public Match(EntityManager entityManager, EventManager? eventManager = null)
  {
    this.entityManager = entityManager;
    EventManager = eventManager ?? new EventManager();
  }
}
