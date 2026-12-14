namespace Cage.Backend.Game.Match.Model;

public class DeckListEntity : VersionedEntity
{
  public string CardsJson { get; set; } = "[]";
}
