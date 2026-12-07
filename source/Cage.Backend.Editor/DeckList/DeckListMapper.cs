using System.Text.Json;

namespace Cage.Backend.Editor.DeckList;

public class DeckListMapper
{
  public DeckListDto ToDto(DeckListEntity entity)
  {
    return new DeckListDto
    {
      Id = entity.RowKey,
      Name = entity.Name,
      Cards = JsonSerializer.Deserialize<List<DeckListCardDto>>(entity.CardsJson) ?? new()
    };
  }

  public DeckListEntity ToEntity(DeckListDto dto, string titleVersionId)
  {
    return new DeckListEntity
    {
      PartitionKey = titleVersionId,
      RowKey = Guid.NewGuid().ToString(),
      Name = dto.Name,
      CardsJson = JsonSerializer.Serialize(dto.Cards)
    };
  }
}
