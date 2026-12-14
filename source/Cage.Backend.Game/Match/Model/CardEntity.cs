namespace Cage.Backend.Game.Match.Model;

public class CardEntity : VersionedEntity
{
  public string? CardTypeId { get; set; }
  public string AttributesJson { get; set; } = "{}";
  public string TagsJson { get; set; } = "[]";
}
