using System.Text.Json;
using System.Text.Json.Serialization;

namespace Cage.Backend.Editor.Trigger;

[JsonConverter(typeof(TriggerListJsonConverter))]
public sealed class TriggerList : List<TriggerDto>
{
  public TriggerList() { }

  public TriggerList(IEnumerable<TriggerDto> triggers) : base(triggers) { }
}

public sealed class TriggerListJsonConverter : JsonConverter<TriggerList>
{
  public override bool HandleNull => true;

  public override TriggerList Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
  {
    if (reader.TokenType == JsonTokenType.Null)
      throw new JsonException("Triggers must be an array.");

    try
    {
      using var document = JsonDocument.ParseValue(ref reader);
      var root = document.RootElement;
      if (root.ValueKind != JsonValueKind.Array || root.EnumerateArray().Any(trigger =>
          trigger.ValueKind == JsonValueKind.Object
              ? trigger.EnumerateObject().Any(property =>
                  !(property.NameEquals("id") || property.NameEquals("Id")) && ContainsNull(property.Value))
              : ContainsNull(trigger)))
        throw new JsonException("Trigger data must be an array without null values.");

      var triggers = JsonSerializer.Deserialize<List<TriggerDto>>(root.GetRawText(), options)
          ?? throw new JsonException("Triggers must be an array.");
      return new TriggerList(triggers);
    }
    catch (Exception exception) when (exception is ArgumentException or InvalidOperationException or KeyNotFoundException or
        NotSupportedException or MissingMethodException or MemberAccessException or System.Reflection.TargetInvocationException or FormatException or OverflowException)
    {
      throw new JsonException("Invalid trigger data.", exception);
    }
  }

  public override void Write(Utf8JsonWriter writer, TriggerList value, JsonSerializerOptions options) =>
      JsonSerializer.Serialize(writer, value.ToList(), options);

  private static bool ContainsNull(JsonElement element) => element.ValueKind switch
  {
    JsonValueKind.Null => true,
    JsonValueKind.Array => element.EnumerateArray().Any(ContainsNull),
    JsonValueKind.Object => element.EnumerateObject().Any(property => ContainsNull(property.Value)),
    _ => false
  };
}
