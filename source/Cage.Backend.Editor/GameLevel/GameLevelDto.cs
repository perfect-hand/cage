namespace Cage.Backend.Editor.GameLevel;

public class GameLevelDto
{
  public string? Id { get; set; }
  public required string Name { get; set; }
  public int PlayerCount { get; set; }
}
