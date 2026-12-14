namespace Cage.Backend.Game.Match.Model;

public class TriggerEntity : VersionedEntity
{
  public string? OwnerType { get; set; }
  public string? OwnerId { get; set; }
  public string? DefinitionJson { get; set; }
}
