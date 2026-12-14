namespace Cage.Backend.Game.Match.Model;

public class TitleVersionEntity : VersionedEntity
{
  public string? ParentVersionId { get; set; }
}
