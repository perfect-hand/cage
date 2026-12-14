using System.Text.Json.Serialization;

namespace Cage.Backend.Game.Match;

[JsonConverter(typeof(JsonStringEnumConverter<MatchPlayerType>))]
public enum MatchPlayerType
{
  Human,
  AI
}
