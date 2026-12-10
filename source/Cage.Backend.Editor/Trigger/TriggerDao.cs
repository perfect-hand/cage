using Azure.Data.Tables;
using Cage.Backend.Editor.Title;

namespace Cage.Backend.Editor.Trigger;

public class TriggerDao : VersionedTitleEntityDao<TriggerEntity>
{
  public const string TableName = "Triggers";
  private readonly TableClient tableClient;

  public TriggerDao()
  {
    tableClient = CreateTableClient(TableName);
  }

  public override async Task Add(TriggerEntity entity) =>
      await tableClient.AddEntityAsync(entity);

  public override Task<List<TriggerEntity>> QueryByTitleVersion(string titleVersionId) =>
      Task.FromResult(tableClient.Query<TriggerEntity>(entity => entity.PartitionKey == titleVersionId).ToList());

  public override async Task<TriggerEntity?> Get(string titleVersionId, string entityId)
  {
    var response = await tableClient.GetEntityIfExistsAsync<TriggerEntity>(titleVersionId, entityId);
    return response.HasValue ? response.Value : null;
  }

  public override async Task Update(string titleVersionId, TriggerEntity entity)
  {
    entity.PartitionKey = titleVersionId;
    await tableClient.UpsertEntityAsync(entity, TableUpdateMode.Replace);
  }

  public override async Task<bool> Delete(string titleVersionId, string entityId)
  {
    var entity = await Get(titleVersionId, entityId);
    if (entity is null) return false;
    await tableClient.DeleteEntityAsync(titleVersionId, entityId, entity.ETag);
    return true;
  }

  public override async Task DeleteByTitleVersion(string titleVersionId)
  {
    foreach (var entity in await QueryByTitleVersion(titleVersionId))
      await tableClient.DeleteEntityAsync(titleVersionId, entity.RowKey, entity.ETag);
  }

  public async Task OnOwnerDeleted(string versionId, string ownerType, string ownerId)
  {
    foreach (var entity in await QueryByTitleVersion(versionId))
    {
      if (entity.OwnerType == ownerType && entity.OwnerId == ownerId)
        await tableClient.DeleteEntityAsync(versionId, entity.RowKey, entity.ETag);
    }
  }
}
