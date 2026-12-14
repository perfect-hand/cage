using System.Text.Json;
using Cage.Simulation.Entities;
using Cage.Simulation.Types;

namespace Cage.Simulation.Tests;

public class MatchSerializationTests
{
  [Fact]
  public void RejectsHighestEntityIdWhenRestoring()
  {
    var match = new Match(new EntityManager());
    var json = JsonSerializer.Serialize(match).Replace("\"Entities\":[]", "\"Entities\":[{\"Id\":2147483647,\"Attributes\":{},\"Tags\":[]}]");
    Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Match>(json));
  }

  [Fact]
  public void RestoresEntityReferences()
  {
    var match = CreateMatch();
    var restored = JsonSerializer.Deserialize<Match>(JsonSerializer.Serialize(match))!;
    var player = restored.EntityManager.FindEntitiesByTag("Player").Single();
    var card = player.Attributes["Deck"].AsEntityList().Single();
    Assert.Same(restored.EntityManager.FindEntity(card.Id), card);
    Assert.Same(card, player.Attributes["Selected"].AsEntity());
  }

  [Fact]
  public void RestoresBlueprints()
  {
    var match = CreateMatch();
    var restored = JsonSerializer.Deserialize<Match>(JsonSerializer.Serialize(match))!;
    var card = restored.EntityManager.CreateEntityFromBlueprint("card");
    Assert.NotNull(card);
    Assert.Contains("Creature", card.Tags);
    Assert.Equal(3, card.Attributes["Power"].AsInt());
  }

  [Fact]
  public void RestoresNextEntityId()
  {
    var match = CreateMatch();
    var restored = JsonSerializer.Deserialize<Match>(JsonSerializer.Serialize(match))!;
    var highestId = restored.EntityManager.Entities.Max(entity => entity.Id);
    Assert.Equal(highestId + 1, restored.EntityManager.CreateEntity().Id);
  }

  private static Match CreateMatch()
  {
    var blueprint = new EntityBlueprint("card");
    blueprint.Tags.Add("Creature");
    blueprint.Attributes["Power"] = new TypedValue(3);
    var registry = new EntityBlueprintRegistry();
    registry.Register(blueprint);
    var manager = new EntityManager(registry);
    var player = manager.CreateEntity();
    player.Tags.Add("Player");
    var card = manager.CreateEntityFromBlueprint("card")!;
    player.Attributes["Deck"] = new TypedValue(new List<Entity> { card });
    player.Attributes["Selected"] = new TypedValue(card);
    return new Match(manager);
  }
}
