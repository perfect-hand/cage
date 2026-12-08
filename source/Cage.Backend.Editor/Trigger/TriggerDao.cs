using System.Security.Cryptography;
using System.Text;
using Azure;
using Azure.Data.Tables;

namespace Cage.Backend.Editor.Trigger;

public class TriggerDao : TableDao
{
  public const string TableName = "Triggers";
  private readonly TableClient table;
  private readonly ILogger? logger;

  public TriggerDao(ILogger? logger = null)
  {
    this.logger = logger;
    table = CreateTableClient(TableName);
  }

  private static string Prefix(string ownerType, string ownerId) =>
      Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{ownerType.Length}:{ownerType}{ownerId}")));

  public static string TriggerRowKey(string ownerType, string ownerId, string generation, string triggerId) =>
      Prefix(ownerType, ownerId) + "!" + generation + "!" + Prefix("", triggerId);

  public async Task<TriggerEntity?> GetManifest(string versionId, string ownerType, string ownerId)
  {
    var response = await table.GetEntityIfExistsAsync<TriggerEntity>(versionId, Prefix(ownerType, ownerId));
    return response.HasValue ? response.Value : null;
  }

  public List<TriggerEntity> GetRows(string versionId, string ownerType, string ownerId, string generation)
  {
    var prefix = Prefix(ownerType, ownerId) + "!" + generation + "!";
    return table.Query<TriggerEntity>(e => e.PartitionKey == versionId && e.RowKey.CompareTo(prefix) >= 0 && e.RowKey.CompareTo(prefix + "~") < 0)
        .OrderBy(e => e.Order).ThenBy(e => e.RowKey).ToList();
  }

  public async Task<TriggerEntity?> GetTrigger(string versionId, string ownerType, string ownerId, string generation, string triggerId)
  {
    var rowKey = TriggerRowKey(ownerType, ownerId, generation, triggerId);
    var response = await table.GetEntityIfExistsAsync<TriggerEntity>(versionId, rowKey);
    return response.HasValue ? response.Value : null;
  }

  public async Task AddTrigger(TriggerEntity trigger, TriggerEntity manifest)
  {
    await table.SubmitTransactionAsync(new[]
    {
      new TableTransactionAction(TableTransactionActionType.Add, trigger),
      new TableTransactionAction(TableTransactionActionType.UpdateReplace, manifest, manifest.ETag)
    });
  }

  public async Task UpdateTrigger(TriggerEntity trigger, string revision)
  {
    await table.UpdateEntityAsync(trigger, new ETag(revision), TableUpdateMode.Replace);
  }

  public async Task DeleteTrigger(TriggerEntity trigger, TriggerEntity manifest, string revision)
  {
    await table.SubmitTransactionAsync(new[]
    {
      new TableTransactionAction(TableTransactionActionType.Delete, trigger, new ETag(revision)),
      new TableTransactionAction(TableTransactionActionType.UpdateReplace, manifest, manifest.ETag)
    });
  }

  public async Task<bool> WriteSnapshot(string versionId, string ownerType, string ownerId, IReadOnlyList<TriggerDto> triggers, bool onlyIfAbsent = false)
  {
    var prefix = Prefix(ownerType, ownerId);
    var generation = Guid.NewGuid().ToString("N");
    var previous = await GetManifest(versionId, ownerType, ownerId);
    if (onlyIfAbsent && previous is not null) return false;
    var committed = false;
    try
    {
      for (var i = 0; i < triggers.Count; i++)
      {
        var trigger = triggers[i];
        await table.AddEntityAsync(new TriggerEntity
        {
          PartitionKey = versionId, RowKey = prefix + "!" + generation + "!" + Prefix("", trigger.Id!),
          OwnerType = ownerType, OwnerId = ownerId, Generation = generation,
          TriggerId = trigger.Id, Order = i, DefinitionJson = System.Text.Json.JsonSerializer.Serialize(trigger)
        });
      }
      var manifest = new TriggerEntity
      {
        PartitionKey = versionId, RowKey = prefix, OwnerType = ownerType,
        OwnerId = ownerId, Generation = generation, IsManifest = true, Count = triggers.Count
      };
      if (previous is null) await table.AddEntityAsync(manifest);
      else await table.UpdateEntityAsync(manifest, previous.ETag, TableUpdateMode.Replace);
      committed = true;
    }
    catch (RequestFailedException e) when (e.Status is 409 or 412)
    {
      if (!onlyIfAbsent) throw new InvalidOperationException("Trigger snapshot changed concurrently.", e);
      return false;
    }
    finally
    {
      if (!committed) await DeleteGeneration(versionId, ownerType, ownerId, generation);
    }
    if (previous is not null)
    {
      try
      {
        await DeleteGeneration(versionId, ownerType, ownerId, previous.Generation);
      }
      catch (RequestFailedException exception)
      {
        logger?.LogWarning(exception, "Could not prune old trigger generation {Generation} in version {VersionId}.", previous.Generation, versionId);
      }
    }
    return true;
  }

  private async Task DeleteGeneration(string versionId, string ownerType, string ownerId, string generation)
  {
    foreach (var row in GetRows(versionId, ownerType, ownerId, generation))
      await table.DeleteEntityAsync(versionId, row.RowKey);
  }

  public async Task DeleteOwner(string versionId, string ownerType, string ownerId)
  {
    var prefix = Prefix(ownerType, ownerId);
    foreach (var row in table.Query<TriggerEntity>(e => e.PartitionKey == versionId && e.RowKey.CompareTo(prefix) >= 0 && e.RowKey.CompareTo(prefix + "~") < 0))
      await table.DeleteEntityAsync(versionId, row.RowKey);
  }
  public async Task DeleteByTitleVersion(string versionId)
  {
    foreach (var row in table.Query<TriggerEntity>(e => e.PartitionKey == versionId))
    {
      await table.DeleteEntityAsync(versionId, row.RowKey);
    }
  }
}
