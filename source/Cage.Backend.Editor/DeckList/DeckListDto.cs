namespace Cage.Backend.Editor.DeckList;

public class DeckListDto
{
  public string? Id { get; set; }
  public required string Name { get; set; }
  public List<DeckListCardDto> Cards { get; set; } = new();
  public bool IsValid { get; set; } = true;
}
