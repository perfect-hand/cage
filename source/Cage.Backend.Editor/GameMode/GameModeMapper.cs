using System.Text.Json;
using Cage.Simulation.Events;

namespace Cage.Backend.Editor.GameMode;

public class GameModeMapper
{
  public GameModeDto ToDto(GameModeEntity entity)
  {
    return new GameModeDto
    {
      Id = entity.RowKey,
      Name = entity.Name,
      Triggers = JsonSerializer.Deserialize<List<Trigger>>(entity.TriggersJson ?? "[]") ?? new()
    };
  }

  public GameModeEntity ToEntity(GameModeDto dto, string titleVersionId)
  {
    return new GameModeEntity
    {
      PartitionKey = titleVersionId,
      RowKey = Guid.NewGuid().ToString(),
      Name = dto.Name,
      TriggersJson = JsonSerializer.Serialize(dto.Triggers ?? new())
    };
  }
}
