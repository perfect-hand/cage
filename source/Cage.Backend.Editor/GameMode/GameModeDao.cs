using Azure;
using Azure.Data.Tables;
using Cage.Backend.Editor.Title;

namespace Cage.Backend.Editor.GameMode;

public class GameModeDao : VersionedTitleEntityDao<GameModeEntity>
{
  public const string GameModesTableName = "GameModes";

  private readonly TableClient gameModesTableClient;

  public GameModeDao()
  {
    gameModesTableClient = CreateTableClient(GameModesTableName);
  }

  public override async Task Add(GameModeEntity gameMode)
  {
    await gameModesTableClient.AddEntityAsync(gameMode);
  }

  public override Task<List<GameModeEntity>> QueryByTitleVersion(string titleVersionId)
  {
    return Task.FromResult(gameModesTableClient.Query<GameModeEntity>(entity => entity.PartitionKey == titleVersionId).ToList());
  }

  public override async Task<GameModeEntity?> Get(string titleVersionId, string gameModeId)
  {
    var response = await gameModesTableClient.GetEntityIfExistsAsync<GameModeEntity>(titleVersionId, gameModeId);
    return response.HasValue ? response.Value : null;
  }

  public async Task<string?> GetLegacyTriggers(string titleVersionId, string gameModeId)
  {
    var response = await gameModesTableClient.GetEntityIfExistsAsync<TableEntity>(titleVersionId, gameModeId);
    return response.HasValue && response.Value is { } entity && entity.TryGetValue("TriggersJson", out var value) ? value as string : null;
  }

  public override async Task Update(string titleVersionId, GameModeEntity gameMode)
  {
    gameMode.PartitionKey = titleVersionId;
    await gameModesTableClient.UpsertEntityAsync(gameMode, TableUpdateMode.Replace);
  }

  public override async Task<bool> Delete(string titleVersionId, string gameModeId)
  {
    var gameMode = await gameModesTableClient.GetEntityIfExistsAsync<GameModeEntity>(titleVersionId, gameModeId);
    if (!gameMode.HasValue)
    {
      return false;
    }

    await gameModesTableClient.DeleteEntityAsync(titleVersionId, gameModeId);
    return true;
  }

  public override async Task DeleteByTitleVersion(string titleVersionId)
  {
    foreach (var gameMode in await QueryByTitleVersion(titleVersionId))
    {
      await gameModesTableClient.DeleteEntityAsync(titleVersionId, gameMode.RowKey);
    }
  }
}
