using System.Text;
using System.Text.Json;
using Azure;
using Cage.Backend.Editor.Title;
using Cage.Simulation.Events;

namespace Cage.Backend.Editor.Trigger;

public class TriggerService : VersionedTitleEntityService<TriggerEntity>
{
  public const int MaximumTriggerNameLength = 50;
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
    var triggerId = Guid.NewGuid().ToString();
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
    logger.LogInformation("Trigger {} created for {} {} in version {}.", triggerId, ownerType, ownerId, versionId);
    return mapper.ToDto(entity);
  }

  public async Task<TriggerDto> Update(string titleId, string versionId, string ownerType, string ownerId,
      string triggerId, TriggerDto trigger)
  {
    if (trigger.Id is not null && trigger.Id != triggerId)
      throw new ArgumentException("Trigger ID does not match the route.", nameof(trigger));
    ValidateTrigger(trigger);
    var existing = (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .SingleOrDefault(entity => entity.RowKey == triggerId &&
            entity.OwnerType == ownerType && entity.OwnerId == ownerId)
        ?? throw new KeyNotFoundException("Trigger does not exist.");

    await PreserveForChildren(titleId, versionId, existing);
    var updated = mapper.ToEntity(trigger, versionId, ownerType, ownerId, triggerId);
    await entityDao.Update(versionId, updated);
    logger.LogInformation("Trigger {TriggerId} updated for {OwnerType} {OwnerId} in version {VersionId}.",
        triggerId, ownerType, ownerId, versionId);
    return mapper.ToDto(updated);
  }

  public async Task<bool> Delete(string titleId, string versionId, string ownerType, string ownerId,
      string triggerId)
  {
    var existing = (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .SingleOrDefault(entity => entity.RowKey == triggerId &&
            entity.OwnerType == ownerType && entity.OwnerId == ownerId);
    if (existing is null) return true;

    await PreserveForChildren(titleId, versionId, existing);
    if (await titleVersionDao.Get(titleId, versionId) is { ParentVersionId: null })
    {
      try
      {
        await entityDao.Delete(versionId, existing.RowKey);
      }
      catch (RequestFailedException exception) when (exception.Status == 404)
      {
      }
    }
    else
    {
      await entityDao.Update(versionId, CreateEntityVersion(existing, versionId, isDeleted: true));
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
    DefinitionJson = entity.DefinitionJson,
    IsDeleted = isDeleted
  };

  private static void ValidateTrigger(TriggerDto trigger)
  {
    if (trigger?.Name is { } name && (string.IsNullOrWhiteSpace(name) || name.Length > MaximumTriggerNameLength))
      throw new ArgumentException($"Trigger names must be non-empty and cannot exceed {MaximumTriggerNameLength} characters.", nameof(trigger));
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
