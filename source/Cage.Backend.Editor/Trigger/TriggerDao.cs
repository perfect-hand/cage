using System.Security.Cryptography;
using System.Text;
using Azure;
using Azure.Data.Tables;
using Cage.Backend.Editor.Title;

namespace Cage.Backend.Editor.Trigger;

public class TriggerDao : VersionedTitleEntityDao<TriggerEntity>
{
  public const string TableName = "Triggers";
  private readonly TableClient table;

  public TriggerDao()
  {
    table = CreateTableClient(TableName);
  }

  private static string OwnerPrefix(string ownerType, string ownerId) =>
      Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{ownerType.Length}:{ownerType}{ownerId}")));

  public static string TriggerRowKey(string ownerType, string ownerId, string triggerId)
  {
    if (!Guid.TryParse(triggerId, out var id))
      throw new ArgumentException("Trigger IDs must be GUIDs.", nameof(triggerId));
    return $"{OwnerPrefix(ownerType, ownerId)}!{id:N}";
  }

  public override async Task Add(TriggerEntity entity) =>
      await table.AddEntityAsync(entity);

  public override Task<List<TriggerEntity>> QueryByTitleVersion(string titleVersionId) =>
      Task.FromResult(table.Query<TriggerEntity>(entity => entity.PartitionKey == titleVersionId).ToList());

  public override async Task<TriggerEntity?> Get(string titleVersionId, string entityId)
  {
    var response = await table.GetEntityIfExistsAsync<TriggerEntity>(titleVersionId, entityId);
    return response.HasValue ? response.Value : null;
  }

  public override async Task Update(string titleVersionId, TriggerEntity entity)
  {
    entity.PartitionKey = titleVersionId;
    await table.UpsertEntityAsync(entity, TableUpdateMode.Replace);
  }

  public async Task Update(TriggerEntity entity, string revision)
  {
    await table.UpdateEntityAsync(entity, new ETag(revision), TableUpdateMode.Replace);
  }

  public override async Task<bool> Delete(string titleVersionId, string entityId)
  {
    var entity = await Get(titleVersionId, entityId);
    if (entity is null) return false;
    await table.DeleteEntityAsync(titleVersionId, entityId, entity.ETag);
    return true;
  }

  public async Task Delete(TriggerEntity entity, string revision)
  {
    await table.DeleteEntityAsync(entity.PartitionKey, entity.RowKey, new ETag(revision));
  }

  public override async Task DeleteByTitleVersion(string titleVersionId)
  {
    foreach (var entity in await QueryByTitleVersion(titleVersionId))
      await table.DeleteEntityAsync(titleVersionId, entity.RowKey, entity.ETag);
  }

  public async Task DeleteOwner(string versionId, string ownerType, string ownerId)
  {
    foreach (var entity in await QueryByTitleVersion(versionId))
    {
      if (entity.OwnerType == ownerType && entity.OwnerId == ownerId)
        await table.DeleteEntityAsync(versionId, entity.RowKey, entity.ETag);
    }
  }
}
