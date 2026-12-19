using System.Text.Json;
using Cage.Simulation.Entities;
using Cage.Simulation.Events;
using Cage.Simulation.Types;

namespace Cage.Simulation.Tests;

public class MatchSerializationTests
{
  [Theory]
  [InlineData("{}")]
  [InlineData("{\"$type\":\"UnknownEvent\"}")]
  [InlineData("{\"$type\":\"Trigger\"}")]
  [InlineData("{\"$type\":\"MatchInitializationEvent\",\"$type\":\"MatchInitializationEvent\"}")]
  public void RejectsInvalidEventDiscriminators(string json)
  {
    Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<GameEvent>(json));
  }

  [Fact]
  public void RestoresHandledEventsWithWebJsonOptions()
  {
    var match = new Match();
    match.EventManager.HandleEvent(new IntegerAttributeChangedEvent
    {
      EntityId = 42,
      Attribute = "Health",
      OldValue = 10,
      NewValue = 5
    }, Array.Empty<Trigger>(), match.EntityManager);
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

    var restored = JsonSerializer.Deserialize<Match>(JsonSerializer.Serialize(match, options), options)!;

    var changed = Assert.IsType<IntegerAttributeChangedEvent>(Assert.Single(restored.EventManager.HandledEvents));
    Assert.Equal("Health", changed.Attribute);
    Assert.Equal(42, changed.EntityId);
    Assert.Equal(10, changed.OldValue);
    Assert.Equal(5, changed.NewValue);
  }

  [Fact]
  public void RestoresHandledEventsAndContinuesRecording()
  {
    var match = new Match();
    match.EventManager.HandleEvent(new MatchInitializationEvent(), Array.Empty<Trigger>(), match.EntityManager);
    match.EventManager.HandleEvent(new IntegerAttributeChangedEvent
    {
      EntityId = 42,
      Attribute = "Health",
      OldValue = 10,
      NewValue = 5
    }, Array.Empty<Trigger>(), match.EntityManager);

    var restored = JsonSerializer.Deserialize<Match>(JsonSerializer.Serialize(match))!;
    restored.EventManager.HandleEvent(new MatchInitializationEvent(), Array.Empty<Trigger>(), restored.EntityManager);

    Assert.Collection(restored.EventManager.HandledEvents,
      e => Assert.IsType<MatchInitializationEvent>(e),
      e =>
      {
        var changed = Assert.IsType<IntegerAttributeChangedEvent>(e);
        Assert.Equal(42, changed.EntityId);
        Assert.Equal("Health", changed.Attribute);
        Assert.Equal(10, changed.OldValue);
        Assert.Equal(5, changed.NewValue);
      },
      e => Assert.IsType<MatchInitializationEvent>(e));
  }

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
