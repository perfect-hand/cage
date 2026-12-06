using Azure.Data.Tables;
using Cage.Backend.Editor.Title;

namespace Cage.Backend.Editor.GameLevel;

public class GameLevelDao : VersionedTitleEntityDao<GameLevelEntity>
{
  public const string GameLevelsTableName = "GameLevels";
  private readonly TableClient gameLevelsTableClient;

  public GameLevelDao()
  {
    gameLevelsTableClient = CreateTableClient(GameLevelsTableName);
  }

  public override async Task Add(GameLevelEntity gameLevel)
  {
    await gameLevelsTableClient.AddEntityAsync(gameLevel);
  }

  public override Task<List<GameLevelEntity>> QueryByTitleVersion(string titleVersionId)
  {
    return Task.FromResult(gameLevelsTableClient.Query<GameLevelEntity>(entity => entity.PartitionKey == titleVersionId).ToList());
  }

  public override async Task<GameLevelEntity?> Get(string titleVersionId, string gameLevelId)
  {
    var response = await gameLevelsTableClient.GetEntityIfExistsAsync<GameLevelEntity>(titleVersionId, gameLevelId);
    return response.HasValue ? response.Value : null;
  }

  public override async Task Update(string titleVersionId, GameLevelEntity gameLevel)
  {
    gameLevel.PartitionKey = titleVersionId;
    await gameLevelsTableClient.UpsertEntityAsync(gameLevel, TableUpdateMode.Replace);
  }

  public override async Task<bool> Delete(string titleVersionId, string gameLevelId)
  {
    var gameLevel = await gameLevelsTableClient.GetEntityIfExistsAsync<GameLevelEntity>(titleVersionId, gameLevelId);
    if (!gameLevel.HasValue)
    {
      return false;
    }

    await gameLevelsTableClient.DeleteEntityAsync(titleVersionId, gameLevelId);
    return true;
  }

  public override async Task DeleteByTitleVersion(string titleVersionId)
  {
    foreach (var gameLevel in await QueryByTitleVersion(titleVersionId))
    {
      await gameLevelsTableClient.DeleteEntityAsync(titleVersionId, gameLevel.RowKey);
    }
  }
}
