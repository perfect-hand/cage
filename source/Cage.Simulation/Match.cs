using System.Linq;
using Cage.Simulation.Entities;
using System.Text.Json.Serialization;

namespace Cage.Simulation;

public class Match
{
  private readonly EntityManager entityManager;

  public EntityManager EntityManager => entityManager;

  public Match() : this(new EntityManager())
  {
  }

  [JsonConstructor]
  public Match(EntityManager entityManager)
  {
    this.entityManager = entityManager;
  }
}
