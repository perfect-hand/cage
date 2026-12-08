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
    dao = new TriggerDao(logger);
  }

  public async Task<List<TriggerDto>> Read(string titleId, string versionId, string ownerType, string ownerId)
  {
    var visited = new HashSet<string>();
    var current = versionId;
    while (true)
    {
      if (!visited.Add(current)) throw new InvalidOperationException("The title version hierarchy is invalid.");
      var manifest = await dao.GetManifest(current, ownerType, ownerId);
      if (manifest is not null)
      {
        if (manifest.IsDeleted) return new();
        var rows = dao.GetRows(current, ownerType, ownerId, manifest.Generation);
        if (rows.Count != manifest.Count)
        {
          var latest = await dao.GetManifest(current, ownerType, ownerId);
          if (latest?.Generation != manifest.Generation)
            return await Read(titleId, versionId, ownerType, ownerId);
          throw new InvalidOperationException("Trigger snapshot is incomplete.");
        }
        return rows
            .Select(row =>
            {
              var dto = JsonSerializer.Deserialize<TriggerDto>(row.DefinitionJson!)!;
              dto.Id = row.TriggerId;
              dto.Order = row.Order;
              dto.Revision = row.ETag.ToString();
              return dto;
            }).ToList();
      }
      var version = await versions.Get(titleId, current) ?? throw new UnauthorizedAccessException();
      if (version.ParentVersionId is null) return new();
      current = version.ParentVersionId;
    }
  }

  public async Task<TriggerDto> Create(string titleId, string versionId, string ownerType, string ownerId,
      TriggerDto trigger, Func<string, Task<List<TriggerDto>>>? readChild = null)
  {
    if (trigger.Revision is not null || trigger.Id is not null && !Guid.TryParse(trigger.Id, out _))
      throw new ArgumentException("New triggers must use a valid ID and cannot specify a revision.", nameof(trigger));
    trigger.Id ??= Guid.NewGuid().ToString();
    trigger.Revision = null;
    ValidateTrigger(trigger);
    await PreserveChildren(titleId, versionId, ownerType, ownerId, readChild);
    await EnsureLocalSnapshot(titleId, versionId, ownerType, ownerId);

    for (var attempt = 0; attempt < 5; attempt++)
    {
      var manifest = await dao.GetManifest(versionId, ownerType, ownerId)
          ?? throw new InvalidOperationException("Trigger snapshot is unavailable.");
      var existing = await dao.GetTrigger(versionId, ownerType, ownerId, manifest.Generation, trigger.Id);
      if (existing is not null)
      {
        var existingDto = FromEntity(existing);
        if (SameDefinition(existingDto, trigger, compareOrder: false)) return existingDto;
        throw new InvalidOperationException("Trigger ID is already in use.");
      }
      var rows = dao.GetRows(versionId, ownerType, ownerId, manifest.Generation);
      var entity = new TriggerEntity
      {
        PartitionKey = versionId,
        RowKey = TriggerDao.TriggerRowKey(ownerType, ownerId, manifest.Generation, trigger.Id),
        OwnerType = ownerType,
        OwnerId = ownerId,
        Generation = manifest.Generation,
        TriggerId = trigger.Id,
        Order = rows.Count == 0 ? 0 : rows.Max(row => row.Order) + 1,
        DefinitionJson = JsonSerializer.Serialize(trigger)
      };
      manifest.Count++;
      try
      {
        await dao.AddTrigger(entity, manifest);
        var saved = await dao.GetTrigger(versionId, ownerType, ownerId, manifest.Generation, trigger.Id)
            ?? throw new InvalidOperationException("Created trigger could not be read.");
        logger.LogInformation("Trigger {TriggerId} created for {OwnerType} {OwnerId} in version {VersionId}.",
            trigger.Id, ownerType, ownerId, versionId);
        return FromEntity(saved);
      }
      catch (RequestFailedException exception) when (exception.Status is 409 or 412)
      {
        if (attempt == 4) throw new InvalidOperationException("Trigger collection changed concurrently.", exception);
      }
    }
    throw new InvalidOperationException("Trigger collection changed concurrently.");
  }

  public async Task<TriggerDto> Update(string titleId, string versionId, string ownerType, string ownerId,
      string triggerId, string revision, TriggerDto trigger, Func<string, Task<List<TriggerDto>>>? readChild = null)
  {
    if (trigger.Id is not null && trigger.Id != triggerId)
      throw new ArgumentException("Trigger ID does not match the route.", nameof(trigger));
    trigger.Id = triggerId;
    trigger.Revision = null;
    ValidateTrigger(trigger);
    await PreserveChildren(titleId, versionId, ownerType, ownerId, readChild);
    await EnsureLocalSnapshot(titleId, versionId, ownerType, ownerId);
    var manifest = await dao.GetManifest(versionId, ownerType, ownerId)
        ?? throw new InvalidOperationException("Trigger snapshot is unavailable.");
    var existing = await dao.GetTrigger(versionId, ownerType, ownerId, manifest.Generation, triggerId)
        ?? throw new KeyNotFoundException("Trigger does not exist.");
    var existingDto = FromEntity(existing);
    if (SameDefinition(existingDto, trigger)) return existingDto;
    if (string.IsNullOrEmpty(revision) || existing.ETag.ToString() != revision)
      throw new InvalidOperationException("Trigger was changed by another editor.");

    existing.Order = trigger.Order;
    existing.DefinitionJson = JsonSerializer.Serialize(trigger);
    try
    {
      await dao.UpdateTrigger(existing, revision);
    }
    catch (RequestFailedException exception) when (exception.Status is 404 or 412)
    {
      throw new InvalidOperationException("Trigger was changed by another editor.", exception);
    }

    var saved = await dao.GetTrigger(versionId, ownerType, ownerId, manifest.Generation, triggerId)
        ?? throw new InvalidOperationException("Updated trigger could not be read.");
    logger.LogInformation("Trigger {TriggerId} updated for {OwnerType} {OwnerId} in version {VersionId}.",
        triggerId, ownerType, ownerId, versionId);
    return FromEntity(saved);
  }

  public async Task<bool> Delete(string titleId, string versionId, string ownerType, string ownerId,
      string triggerId, string revision, Func<string, Task<List<TriggerDto>>>? readChild = null)
  {
    await PreserveChildren(titleId, versionId, ownerType, ownerId, readChild);
    await EnsureLocalSnapshot(titleId, versionId, ownerType, ownerId);
    for (var attempt = 0; attempt < 5; attempt++)
    {
      var manifest = await dao.GetManifest(versionId, ownerType, ownerId)
          ?? throw new InvalidOperationException("Trigger snapshot is unavailable.");
      var existing = await dao.GetTrigger(versionId, ownerType, ownerId, manifest.Generation, triggerId);
      if (existing is null) return true;
      if (string.IsNullOrEmpty(revision) || existing.ETag.ToString() != revision)
        throw new InvalidOperationException("Trigger was changed by another editor.");

      manifest.Count--;
      try
      {
        await dao.DeleteTrigger(existing, manifest, revision);
        logger.LogInformation("Trigger {TriggerId} deleted for {OwnerType} {OwnerId} in version {VersionId}.",
            triggerId, ownerType, ownerId, versionId);
        return true;
      }
      catch (RequestFailedException exception) when (exception.Status == 412 && attempt < 4)
      {
        continue;
      }
      catch (RequestFailedException exception) when (exception.Status is 404 or 412)
      {
        throw new InvalidOperationException("Trigger was changed by another editor.", exception);
      }
    }
    throw new InvalidOperationException("Trigger collection changed concurrently.");
  }

  public async Task<bool> HasSnapshot(string versionId, string ownerType, string ownerId) =>
      await dao.GetManifest(versionId, ownerType, ownerId) is not null;

  public async Task DeleteOwner(string versionId, string ownerType, string ownerId)
  {
    await dao.DeleteOwner(versionId, ownerType, ownerId);
    logger.LogInformation("Trigger storage deleted for {OwnerType} {OwnerId} in version {VersionId}.", ownerType, ownerId, versionId);
  }

  public async Task PreserveChildren(string titleId, string versionId, string ownerType, string ownerId,
      Func<string, Task<List<TriggerDto>>>? readChild = null)
  {
    foreach (var child in (await versions.QueryByTitle(titleId)).Where(v => v.ParentVersionId == versionId))
    {
      if (await HasSnapshot(child.RowKey, ownerType, ownerId)) continue;
      var snapshot = readChild is null
          ? await Read(titleId, child.RowKey, ownerType, ownerId)
          : await readChild(child.RowKey);
      await dao.WriteSnapshot(child.RowKey, ownerType, ownerId, snapshot, onlyIfAbsent: true);
    }
  }

  private async Task EnsureLocalSnapshot(string titleId, string versionId, string ownerType, string ownerId)
  {
    var manifest = await dao.GetManifest(versionId, ownerType, ownerId);
    if (manifest is null)
    {
      var inherited = await Read(titleId, versionId, ownerType, ownerId);
      await dao.WriteSnapshot(versionId, ownerType, ownerId, inherited, onlyIfAbsent: true);
    }
    else if (manifest.IsDeleted)
    {
      await dao.WriteSnapshot(versionId, ownerType, ownerId, new List<TriggerDto>());
    }
  }

  private static TriggerDto FromEntity(TriggerEntity entity)
  {
    var trigger = JsonSerializer.Deserialize<TriggerDto>(entity.DefinitionJson!)!;
    trigger.Id = entity.TriggerId;
    trigger.Order = entity.Order;
    trigger.Revision = entity.ETag.ToString();
    return trigger;
  }

  private static bool SameDefinition(TriggerDto left, TriggerDto right, bool compareOrder = true) =>
      (!compareOrder || left.Order == right.Order) &&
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
