using System.Text;
using System.Text.Json;
using Azure;
using Cage.Backend.Editor.Title;
using Cage.Simulation.Events;

namespace Cage.Backend.Editor.Trigger;

public class TriggerService : VersionedTitleEntityService<TriggerEntity>
{
  public const int MaximumTriggerJsonPropertySize = 60 * 1024;
  private readonly TitleVersionDao titleVersionDao = new();
  private readonly TriggerDao triggerDao;
  private readonly TriggerMapper mapper = new();
  private readonly ILogger logger;

  public TriggerService(ILogger logger) : base(new TriggerDao())
  {
    this.logger = logger;
    triggerDao = (TriggerDao)entityDao;
  }

  public async Task<List<TriggerDto>> Read(string titleId, string versionId, string ownerType, string ownerId)
  {
    return (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .Where(entity => entity.OwnerType == ownerType && entity.OwnerId == ownerId)
        .Select(mapper.ToDto)
        .ToList();
  }

  public async Task<TriggerDto> Create(string titleId, string versionId, string ownerType, string ownerId,
      TriggerDto trigger)
  {
    ValidateTrigger(trigger);
    if (trigger.Revision is not null)
      throw new ArgumentException("New triggers cannot specify a revision.", nameof(trigger));
    var triggerId = trigger.Id ?? Guid.NewGuid().ToString();
    var entity = mapper.ToEntity(trigger, versionId, ownerType, ownerId, triggerId);
    await PreserveForChildren(titleId, versionId, entity, isDeleted: true);
    try
    {
      await entityDao.Add(entity);
    }
    catch (RequestFailedException exception) when (exception.Status == 409)
    {
      throw new InvalidOperationException("Trigger already exists.", exception);
    }
    var created = await entityDao.Get(versionId, entity.RowKey)
        ?? throw new InvalidOperationException("Created trigger could not be read.");
    logger.LogInformation("Trigger {} created for {} {} in version {}.", triggerId, ownerType, ownerId, versionId);
    return mapper.ToDto(created);
  }

  public async Task<TriggerDto> Update(string titleId, string versionId, string ownerType, string ownerId,
      string triggerId, string revision, TriggerDto trigger)
  {
    if (trigger.Id is not null && trigger.Id != triggerId)
      throw new ArgumentException("Trigger ID does not match the route.", nameof(trigger));
    ValidateTrigger(trigger);
    var rowKey = TriggerDao.TriggerRowKey(ownerType, ownerId, triggerId);
    var existing = (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .SingleOrDefault(entity => entity.RowKey == rowKey)
        ?? throw new KeyNotFoundException("Trigger does not exist.");
    if (string.IsNullOrEmpty(revision) || existing.ETag.ToString() != revision)
      throw new InvalidOperationException("Trigger was changed by another editor.");

    await PreserveForChildren(titleId, versionId, existing);
    var updated = mapper.ToEntity(trigger, versionId, ownerType, ownerId, triggerId);
    try
    {
      var local = await entityDao.Get(versionId, existing.RowKey);
      if (local is null)
      {
        await entityDao.Add(updated);
      }
      else
      {
        if (local.ETag.ToString() != revision)
          throw new InvalidOperationException("Trigger was changed by another editor.");
        await triggerDao.Update(updated, revision);
      }
    }
    catch (RequestFailedException exception) when (exception.Status is 404 or 409 or 412)
    {
      throw new InvalidOperationException("Trigger was changed by another editor.", exception);
    }

    var saved = await entityDao.Get(versionId, existing.RowKey)
        ?? throw new InvalidOperationException("Updated trigger could not be read.");
    logger.LogInformation("Trigger {TriggerId} updated for {OwnerType} {OwnerId} in version {VersionId}.",
        triggerId, ownerType, ownerId, versionId);
    return mapper.ToDto(saved);
  }

  public async Task<bool> Delete(string titleId, string versionId, string ownerType, string ownerId,
      string triggerId, string revision)
  {
    var rowKey = TriggerDao.TriggerRowKey(ownerType, ownerId, triggerId);
    var existing = (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .SingleOrDefault(entity => entity.RowKey == rowKey);
    if (existing is null) return true;
    if (string.IsNullOrEmpty(revision) || existing.ETag.ToString() != revision)
      throw new InvalidOperationException("Trigger was changed by another editor.");

    await PreserveForChildren(titleId, versionId, existing);
    var local = await entityDao.Get(versionId, existing.RowKey);
    try
    {
      if (local is null)
      {
        await entityDao.Add(CreateEntityVersion(existing, versionId, isDeleted: true));
      }
      else if (await titleVersionDao.Get(titleId, versionId) is { ParentVersionId: null })
      {
        await triggerDao.Delete(local, revision);
      }
      else
      {
        var tombstone = CreateEntityVersion(local, versionId, isDeleted: true);
        await triggerDao.Update(tombstone, revision);
      }
    }
    catch (RequestFailedException exception) when (exception.Status is 404 or 409 or 412)
    {
      var latest = await entityDao.Get(versionId, existing.RowKey);
      if (latest?.IsDeleted == true || latest is null) return true;
      throw new InvalidOperationException("Trigger was changed by another editor.", exception);
    }
    logger.LogInformation("Trigger {TriggerId} deleted for {OwnerType} {OwnerId} in version {VersionId}.",
        triggerId, ownerType, ownerId, versionId);
    return true;
  }

  public async Task OnOwnerDeleted(string versionId, string ownerType, string ownerId)
  {
    await triggerDao.OnOwnerDeleted(versionId, ownerType, ownerId);
    logger.LogInformation("Triggers deleted for {OwnerType} {OwnerId} in version {VersionId}.", ownerType, ownerId, versionId);
  }

  public async Task PreserveTriggersForChildren(string titleId, string versionId, string ownerType, string ownerId)
  {
    var triggers = (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .Where(entity => entity.OwnerType == ownerType && entity.OwnerId == ownerId)
        .ToList();
    foreach (var trigger in triggers)
      await PreserveForChildren(titleId, versionId, trigger);
  }

  protected override TriggerEntity CreateEntityVersion(TriggerEntity entity, string versionId, bool isDeleted) => new()
  {
    PartitionKey = versionId,
    RowKey = entity.RowKey,
    Name = entity.Name,
    OwnerType = entity.OwnerType,
    OwnerId = entity.OwnerId,
    TriggerId = entity.TriggerId,
    DefinitionJson = entity.DefinitionJson,
    IsDeleted = isDeleted
  };

  private static void ValidateTrigger(TriggerDto trigger)
  {
    if (trigger is null || !typeof(GameEvent).Assembly.GetTypes().Any(type => !type.IsAbstract &&
        typeof(GameEvent).IsAssignableFrom(type) && type.Name == trigger.EventName) ||
        trigger.Conditions is null || trigger.Actions is null ||
        !trigger.Conditions.All(condition => condition?.IsValid() == true) ||
        !trigger.Actions.All(mutation => mutation?.IsValid() == true))
      throw new ArgumentException("Invalid trigger data.", nameof(trigger));
    var json = JsonSerializer.Serialize(trigger);
    if (Encoding.Unicode.GetByteCount(json) > MaximumTriggerJsonPropertySize ||
        Encoding.UTF8.GetByteCount(json) > MaximumTriggerJsonPropertySize)
      throw new ArgumentException("Trigger exceeds the maximum storage size.", nameof(trigger));
  }

}
