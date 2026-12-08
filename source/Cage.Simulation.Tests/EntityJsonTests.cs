using System.Text.Json;
using Cage.Simulation.Entities;
using Cage.Simulation.Types;

namespace Cage.Simulation.Tests;

public class EntityJsonTests
{
  [Theory]
  [InlineData(false)]
  [InlineData(true)]
  public void TypedValueRoundTripsEntityData(bool list)
  {
    // GIVEN
    var entity = new Entity(42);
    entity.Tags.Add("Player");
    entity.Attributes["Health"] = new TypedValue(10);
    var original = list ? new TypedValue(new List<Entity> { entity }) : new TypedValue(entity);
    var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);

    // WHEN
    var result = JsonSerializer.Deserialize<TypedValue>(JsonSerializer.Serialize(original, options), options)!;

    // THEN
    var restored = list ? Assert.Single(result.AsEntityList()) : result.AsEntity();
    Assert.Equal(42, restored.Id);
    Assert.Equal("Player", Assert.Single(restored.Tags));
    Assert.Equal(10, restored.Attributes["Health"].AsInt());
  }
}
