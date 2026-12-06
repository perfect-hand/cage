namespace Cage.Backend.Editor.GameLevel;

public class GameLevelMapper
{
  public GameLevelDto ToDto(GameLevelEntity entity)
  {
    return new GameLevelDto { Id = entity.RowKey, Name = entity.Name, PlayerCount = entity.PlayerCount };
  }

  public GameLevelEntity ToEntity(GameLevelDto dto, string titleVersionId)
  {
    return new GameLevelEntity
    {
      PartitionKey = titleVersionId,
      RowKey = Guid.NewGuid().ToString(),
      Name = dto.Name,
      PlayerCount = dto.PlayerCount
    };
  }
}
