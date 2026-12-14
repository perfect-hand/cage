namespace Cage.Backend.Game.Match.Model;

public class CardTypeEntity : VersionedEntity
{
  public string? ParentId { get; set; }
  public string AttributesJson { get; set; } = "{}";
  public string TagsJson { get; set; } = "[]";
}
