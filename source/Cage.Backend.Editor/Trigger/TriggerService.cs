using System.Text;
using System.Text.Json;
using Azure;
using Cage.Backend.Editor.Title;
using Cage.Simulation.Events;
using Cage.Simulation.Entities;
using Cage.Simulation.Expressions;
using Cage.Simulation.Functions;
using Cage.Simulation.Mutations;
using Cage.Simulation.Types;

namespace Cage.Backend.Editor.Trigger;

// Owner access and existence are checked by the calling service.
public class TriggerService
{
  public const int MaximumTriggerJsonPropertySize = 60 * 1024;
  private readonly TriggerDao dao;
  private readonly TitleVersionDao versions = new();
  private readonly ILogger logger;

  public TriggerService(ILogger logger)
  {
    this.logger = logger;
    dao = new TriggerDao();
  }

  public async Task<List<TriggerDto>> Read(string titleId, string versionId, string ownerType, string ownerId)
  {
    return (await dao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .Where(entity => entity.OwnerType == ownerType && entity.OwnerId == ownerId)
        .Select(FromEntity)
        .ToList();
  }

  public async Task<TriggerDto> Create(string titleId, string versionId, string ownerType, string ownerId,
      TriggerDto trigger)
  {
    if (trigger.Revision is not null || trigger.Id is not null && !Guid.TryParse(trigger.Id, out _))
      throw new ArgumentException("New triggers must use a valid ID and cannot specify a revision.", nameof(trigger));
    trigger.Id ??= Guid.NewGuid().ToString();
    trigger.Revision = null;
    ValidateTrigger(trigger);
    var entity = new TriggerEntity
    {
      PartitionKey = versionId,
      RowKey = TriggerDao.TriggerRowKey(ownerType, ownerId, trigger.Id),
      Name = trigger.EventName,
      OwnerType = ownerType,
      OwnerId = ownerId,
      TriggerId = trigger.Id,
      DefinitionJson = JsonSerializer.Serialize(trigger)
    };
    var existing = await FindTrigger(titleId, versionId, ownerType, ownerId, trigger.Id);
    if (existing is not null)
    {
      if (SameDefinition(FromEntity(existing), trigger)) return FromEntity(existing);
      throw new InvalidOperationException("Trigger ID is already in use.");
    }

    await PreserveForChildren(titleId, versionId, entity, isDeleted: true);
    try
    {
      await dao.Add(entity);
    }
    catch (RequestFailedException exception) when (exception.Status == 409)
    {
      existing = await FindTrigger(titleId, versionId, ownerType, ownerId, trigger.Id);
      if (existing is not null && SameDefinition(FromEntity(existing), trigger)) return FromEntity(existing);
      throw new InvalidOperationException("Trigger ID is already in use.", exception);
    }

    var saved = await dao.Get(versionId, entity.RowKey)
        ?? throw new InvalidOperationException("Created trigger could not be read.");
    logger.LogInformation("Trigger {TriggerId} created for {OwnerType} {OwnerId} in version {VersionId}.",
        trigger.Id, ownerType, ownerId, versionId);
    return FromEntity(saved);
  }

  public async Task<TriggerDto> Update(string titleId, string versionId, string ownerType, string ownerId,
      string triggerId, string revision, TriggerDto trigger)
  {
    if (trigger.Id is not null && trigger.Id != triggerId)
      throw new ArgumentException("Trigger ID does not match the route.", nameof(trigger));
    trigger.Id = triggerId;
    trigger.Revision = null;
    ValidateTrigger(trigger);
    var existing = await FindTrigger(titleId, versionId, ownerType, ownerId, triggerId)
        ?? throw new KeyNotFoundException("Trigger does not exist.");
    var existingDto = FromEntity(existing);
    if (SameDefinition(existingDto, trigger)) return existingDto;
    if (string.IsNullOrEmpty(revision) || existing.ETag.ToString() != revision)
      throw new InvalidOperationException("Trigger was changed by another editor.");

    await PreserveForChildren(titleId, versionId, existing);
    var updated = CopyToVersion(existing, versionId, isDeleted: false);
    updated.Name = trigger.EventName;
    updated.DefinitionJson = JsonSerializer.Serialize(trigger);
    try
    {
      var local = await dao.Get(versionId, existing.RowKey);
      if (local is null)
      {
        await dao.Add(updated);
      }
      else
      {
        if (local.ETag.ToString() != revision)
          throw new InvalidOperationException("Trigger was changed by another editor.");
        await dao.Update(updated, revision);
      }
    }
    catch (RequestFailedException exception) when (exception.Status is 404 or 409 or 412)
    {
      throw new InvalidOperationException("Trigger was changed by another editor.", exception);
    }

    var saved = await dao.Get(versionId, existing.RowKey)
        ?? throw new InvalidOperationException("Updated trigger could not be read.");
    logger.LogInformation("Trigger {TriggerId} updated for {OwnerType} {OwnerId} in version {VersionId}.",
        triggerId, ownerType, ownerId, versionId);
    return FromEntity(saved);
  }

  public async Task<bool> Delete(string titleId, string versionId, string ownerType, string ownerId,
      string triggerId, string revision)
  {
    var existing = await FindTrigger(titleId, versionId, ownerType, ownerId, triggerId);
    if (existing is null) return true;
    if (string.IsNullOrEmpty(revision) || existing.ETag.ToString() != revision)
      throw new InvalidOperationException("Trigger was changed by another editor.");

    await PreserveForChildren(titleId, versionId, existing);
    var local = await dao.Get(versionId, existing.RowKey);
    try
    {
      if (local is null)
      {
        await dao.Add(CopyToVersion(existing, versionId, isDeleted: true));
      }
      else if (await versions.Get(titleId, versionId) is { ParentVersionId: null })
      {
        await dao.Delete(local, revision);
      }
      else
      {
        var tombstone = CopyToVersion(local, versionId, isDeleted: true);
        await dao.Update(tombstone, revision);
      }
    }
    catch (RequestFailedException exception) when (exception.Status is 404 or 409 or 412)
    {
      var latest = await dao.Get(versionId, existing.RowKey);
      if (latest?.IsDeleted == true || latest is null) return true;
      throw new InvalidOperationException("Trigger was changed by another editor.", exception);
    }
    logger.LogInformation("Trigger {TriggerId} deleted for {OwnerType} {OwnerId} in version {VersionId}.",
        triggerId, ownerType, ownerId, versionId);
    return true;
  }

  public async Task DeleteOwner(string versionId, string ownerType, string ownerId)
  {
    await dao.DeleteOwner(versionId, ownerType, ownerId);
    logger.LogInformation("Trigger storage deleted for {OwnerType} {OwnerId} in version {VersionId}.", ownerType, ownerId, versionId);
  }

  public async Task PreserveOwnerForChildren(string titleId, string versionId, string ownerType, string ownerId)
  {
    var triggers = (await dao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .Where(entity => entity.OwnerType == ownerType && entity.OwnerId == ownerId)
        .ToList();
    foreach (var trigger in triggers)
      await PreserveForChildren(titleId, versionId, trigger);
  }

  private async Task<TriggerEntity?> FindTrigger(string titleId, string versionId, string ownerType, string ownerId, string triggerId)
  {
    var rowKey = TriggerDao.TriggerRowKey(ownerType, ownerId, triggerId);
    return (await dao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .SingleOrDefault(entity => entity.RowKey == rowKey);
  }

  private async Task PreserveForChildren(string titleId, string versionId, TriggerEntity entity, bool isDeleted = false)
  {
    foreach (var child in (await versions.QueryByTitle(titleId)).Where(version => version.ParentVersionId == versionId))
    {
      if (await dao.Get(child.RowKey, entity.RowKey) is not null) continue;
      try
      {
        await dao.Add(CopyToVersion(entity, child.RowKey, isDeleted));
      }
      catch (RequestFailedException exception) when (exception.Status == 409)
      {
        // A concurrent child edit already established its local override.
      }
    }
  }

  private static TriggerEntity CopyToVersion(TriggerEntity entity, string versionId, bool isDeleted) => new()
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

  private static TriggerDto FromEntity(TriggerEntity entity)
  {
    var trigger = JsonSerializer.Deserialize<TriggerDto>(entity.DefinitionJson!)!;
    trigger.Id = entity.TriggerId;
    trigger.Revision = entity.ETag.ToString();
    return trigger;
  }

  private static bool SameDefinition(TriggerDto left, TriggerDto right) =>
      left.EventName == right.EventName &&
      JsonSerializer.Serialize(left.Conditions) == JsonSerializer.Serialize(right.Conditions) &&
      JsonSerializer.Serialize(left.Actions) == JsonSerializer.Serialize(right.Actions);

  private static void ValidateTrigger(TriggerDto trigger)
  {
    if (!IsValidTrigger(trigger))
      throw new ArgumentException("Invalid trigger data.", nameof(trigger));
    var json = JsonSerializer.Serialize(trigger);
    if (Encoding.Unicode.GetByteCount(json) > MaximumTriggerJsonPropertySize ||
        Encoding.UTF8.GetByteCount(json) > MaximumTriggerJsonPropertySize)
      throw new ArgumentException("Trigger exceeds the maximum storage size.", nameof(trigger));
  }

  private static bool IsValidTrigger(TriggerDto? trigger) =>
      trigger is not null &&
      typeof(GameEvent).Assembly.GetTypes().Any(type => !type.IsAbstract && typeof(GameEvent).IsAssignableFrom(type) && type.Name == trigger.EventName) &&
      trigger.Conditions is not null && trigger.Actions is not null &&
      trigger.Conditions.All(condition => condition is not null && Enum.IsDefined(condition.Operator) &&
          IsValidExpression(condition.Left) && IsValidExpression(condition.Right)) &&
      trigger.Actions.All(IsValidMutation);

  private static bool IsValidExpression(Expression? expression) => expression switch
  {
    VariableExpression variable => !string.IsNullOrWhiteSpace(variable.Name),
    LiteralExpression literal => IsValidValue(literal.Value),
    FunctionExpression function => IsValidFunction(function.Function),
    _ => false
  };

  private static bool IsValidValue(TypedValue? value) => value?.Type switch
  {
    CageType.Int => value.Value is int,
    CageType.String => value.Value is string,
    CageType.Entity => value.Value is Entity entity && IsValidEntity(entity),
    CageType.EntityList => value.Value is List<Entity> entities && entities.All(IsValidEntity),
    _ => false
  };

  private static bool IsValidEntity(Entity? entity) => entity is not null &&
      entity.Attributes is not null && entity.Tags is not null &&
      entity.Attributes.All(attribute => IsValidValue(attribute.Value)) &&
      entity.Tags.All(tag => tag is not null);

  private static bool IsValidFunction(Function? function) => function switch
  {
    AddFunction add => IsValidExpression(add.Operand1) && IsValidExpression(add.Operand2),
    EntityAtIndexFunction at => IsValidExpression(at.EntityList) && IsValidExpression(at.ListIndex),
    EntityAttributeValueFunction attribute => IsValidExpression(attribute.Entity) && IsValidExpression(attribute.AttributeName),
    FindEntitiesByTagFunction find => IsValidExpression(find.Tag),
    _ => false
  };

  private static bool IsValidMutation(Mutation? mutation) => mutation switch
  {
    CompositeMutation composite => ValidMutations(composite.Mutations),
    ForEachEntityMutation each => !string.IsNullOrWhiteSpace(each.LoopVariable) &&
        IsValidExpression(each.EntityList) && ValidMutations(each.Mutations),
    MoveEntityMutation move => IsValidExpression(move.EntityToMove) && IsValidExpression(move.SourceEntity) &&
        !string.IsNullOrWhiteSpace(move.SourceAttribute) && IsValidExpression(move.TargetEntity) &&
        !string.IsNullOrWhiteSpace(move.TargetAttribute),
    RepeatMutation repeat => IsValidExpression(repeat.Times) && ValidMutations(repeat.Mutations),
    SetIntegerAttributeMutation set => IsValidExpression(set.Entity) && !string.IsNullOrWhiteSpace(set.Attribute) &&
        IsValidExpression(set.NewValue),
    ShuffleEntityListMutation shuffle => IsValidExpression(shuffle.Entity) && !string.IsNullOrWhiteSpace(shuffle.Attribute),
    _ => false
  };

  private static bool ValidMutations(List<Mutation>? mutations) => mutations is not null && mutations.All(IsValidMutation);
}
