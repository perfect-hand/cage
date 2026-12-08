using System.Text.Json;
using System.Text.Json.Serialization;
using Cage.Backend.Editor.Trigger;

namespace Cage.Backend.Editor.GameMode;

public sealed class TriggersJsonConverter : JsonConverter<List<TriggerDto>>
{
  public override bool HandleNull => true;

  public override List<TriggerDto>? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
  {
    if (reader.TokenType == JsonTokenType.Null)
    {
      return null;
    }
    try
    {
      using var document = JsonDocument.ParseValue(ref reader);
      if (document.RootElement.ValueKind == JsonValueKind.Array &&
          document.RootElement.EnumerateArray().Any(trigger => trigger.ValueKind == JsonValueKind.Object
              ? trigger.EnumerateObject().Any(property => !(property.NameEquals("id") || property.NameEquals("Id")) && ContainsNull(property.Value))
              : ContainsNull(trigger)))
      {
        throw new JsonException("Trigger data cannot contain null values.");
      }
      return JsonSerializer.Deserialize<List<TriggerDto>>(document.RootElement.GetRawText(), options)
          ?? throw new JsonException("Triggers must be an array.");
    }
    catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or KeyNotFoundException or
        NotSupportedException or MissingMethodException or MemberAccessException or System.Reflection.TargetInvocationException or FormatException or OverflowException)
    {
      throw new JsonException("Invalid trigger data.", exception);
    }
  }

  private static bool ContainsNull(JsonElement element) => element.ValueKind switch
  {
    JsonValueKind.Null => true,
    JsonValueKind.Array => element.EnumerateArray().Any(ContainsNull),
    JsonValueKind.Object => element.EnumerateObject().Any(property => ContainsNull(property.Value)),
    _ => false
  };

  public override void Write(Utf8JsonWriter writer, List<TriggerDto> value, JsonSerializerOptions options)
  {
    JsonSerializer.Serialize(writer, value, options);
  }
}
