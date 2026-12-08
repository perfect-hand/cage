using System.Text;
using System.Text.Json;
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
              return dto;
            }).ToList();
      }
      var version = await versions.Get(titleId, current) ?? throw new UnauthorizedAccessException();
      if (version.ParentVersionId is null) return new();
      current = version.ParentVersionId;
    }
  }

  public async Task Write(string titleId, string versionId, string ownerType, string ownerId, List<TriggerDto> triggers,
      Func<string, Task<List<TriggerDto>>>? readChild = null)
  {
    var ids = new HashSet<string>();
    foreach (var trigger in triggers)
    {
      if (!IsValidTrigger(trigger))
        throw new ArgumentException("Invalid trigger data.", nameof(triggers));
      trigger.Id ??= Guid.NewGuid().ToString();
      if (string.IsNullOrWhiteSpace(trigger.Id) || !ids.Add(trigger.Id))
        throw new ArgumentException("Trigger IDs must be non-empty and unique.", nameof(triggers));
      var json = JsonSerializer.Serialize(trigger);
      if (Encoding.Unicode.GetByteCount(json) > MaximumTriggerJsonPropertySize ||
          Encoding.UTF8.GetByteCount(json) > MaximumTriggerJsonPropertySize)
        throw new ArgumentException("Trigger exceeds the maximum storage size.", nameof(triggers));
    }
    foreach (var child in (await versions.QueryByTitle(titleId)).Where(v => v.ParentVersionId == versionId))
    {
      if (await HasSnapshot(child.RowKey, ownerType, ownerId)) continue;
      var snapshot = readChild is null
          ? await Read(titleId, child.RowKey, ownerType, ownerId)
          : await readChild(child.RowKey);
      await dao.WriteSnapshot(child.RowKey, ownerType, ownerId, snapshot, onlyIfAbsent: true);
    }
    await dao.WriteSnapshot(versionId, ownerType, ownerId, triggers);
    logger.LogInformation("Trigger snapshot updated for {OwnerType} {OwnerId} in version {VersionId}.", ownerType, ownerId, versionId);
  }

  public async Task<bool> HasSnapshot(string versionId, string ownerType, string ownerId) =>
      await dao.GetManifest(versionId, ownerType, ownerId) is not null;

  public async Task DeleteOwner(string versionId, string ownerType, string ownerId)
  {
    await dao.DeleteOwner(versionId, ownerType, ownerId);
    logger.LogInformation("Trigger storage deleted for {OwnerType} {OwnerId} in version {VersionId}.", ownerType, ownerId, versionId);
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
