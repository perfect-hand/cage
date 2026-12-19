using System.Buffers;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cage.Simulation.Events;

public class GameEventJsonConverter : JsonConverter<GameEvent>
{
  private static readonly IReadOnlyDictionary<string, Type> eventTypes = typeof(GameEvent).Assembly.GetTypes()
      .Where(type => type.Namespace == typeof(GameEvent).Namespace && type.DeclaringType is null &&
          !type.IsAbstract && !type.ContainsGenericParameters && typeof(GameEvent).IsAssignableFrom(type))
      .ToDictionary(type => type.Name, StringComparer.Ordinal);

  public override GameEvent Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
  {
    using var document = JsonDocument.ParseValue(ref reader);
    var root = document.RootElement;
    if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("$type", out var typeElement) ||
        typeElement.ValueKind != JsonValueKind.String)
      throw new JsonException("Missing or invalid $type for GameEvent.");

    var typeName = typeElement.GetString();
    if (typeName is null || !eventTypes.TryGetValue(typeName, out var type))
      throw new JsonException($"Unknown GameEvent type: {typeName}");

    var buffer = new ArrayBufferWriter<byte>();
    using (var writer = new Utf8JsonWriter(buffer))
    {
      writer.WriteStartObject();
      var foundType = false;
      foreach (var property in root.EnumerateObject())
      {
        if (property.NameEquals("$type"))
        {
          if (foundType) throw new JsonException("Duplicate $type for GameEvent.");
          foundType = true;
        }
        else
          property.WriteTo(writer);
      }
      writer.WriteEndObject();
    }

    return (GameEvent?)JsonSerializer.Deserialize(buffer.WrittenSpan, type, options)
        ?? throw new JsonException($"Invalid GameEvent: {typeName}");
  }

  public override void Write(Utf8JsonWriter writer, GameEvent value, JsonSerializerOptions options)
  {
    var type = value.GetType();
    if (!eventTypes.TryGetValue(type.Name, out var registeredType) || registeredType != type)
      throw new JsonException($"Unsupported GameEvent type: {type.FullName}");

    var element = JsonSerializer.SerializeToElement(value, type, options);
    writer.WriteStartObject();
    writer.WriteString("$type", type.Name);
    foreach (var property in element.EnumerateObject())
    {
      if (property.NameEquals("$type")) throw new JsonException($"GameEvent '{type.Name}' has a reserved $type property.");
      property.WriteTo(writer);
    }
    writer.WriteEndObject();
  }
}
