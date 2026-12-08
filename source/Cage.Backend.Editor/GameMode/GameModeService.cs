using System.Text;
using System.Text.Json;
using Cage.Backend.Editor.Title;
using Cage.Simulation.Events;
using Cage.Simulation.Entities;
using Cage.Simulation.Expressions;
using Cage.Simulation.Functions;
using Cage.Simulation.Mutations;
using Cage.Simulation.Types;
using Cage.Backend.Editor.Trigger;

namespace Cage.Backend.Editor.GameMode;

public class GameModeService : VersionedTitleEntityService<GameModeEntity>
{
  public const int MaximumGameModesPerTitle = 10;
  public const int MaximumGameModeNameLength = 50;
  public const string TriggerOwnerType = "GameMode";

  private readonly GameModeMapper mapper = new();
  private readonly ILogger<GameModeService> logger;
  private readonly TriggerService triggers;
  private readonly GameModeDao gameModeDao;

  public GameModeService(ILogger<GameModeService> logger) : base(new GameModeDao())
  {
    this.logger = logger;
    triggers = new TriggerService(logger);
    gameModeDao = (GameModeDao)entityDao;
  }

  public async Task<GameModeDto> Create(string organizationId, string titleId, string versionId, GameModeDto dto, string? user)
  {
    var version = await EnsureAccess(organizationId, titleId, versionId, user);
    EnsureWritable(version);
    ValidateDto(dto);

    if ((await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId)).Count >= MaximumGameModesPerTitle)
    {
      throw new ArgumentException($"Titles cannot have more than {MaximumGameModesPerTitle} game modes.", nameof(dto));
    }

    var gameMode = mapper.ToEntity(dto, versionId);
    var savedTriggers = PrepareTriggers(dto.Triggers ?? new(), new());
    await PreserveForChildren(titleId, versionId, gameMode, isDeleted: true);
    await triggers.Write(titleId, versionId, TriggerOwnerType, gameMode.RowKey, savedTriggers);
    await entityDao.Add(gameMode);
    logger.LogInformation("Game mode {} created in title version {}.", gameMode.RowKey, versionId);
    var result = mapper.ToDto(gameMode);
    result.Triggers = savedTriggers;
    return result;
  }

  public async Task<List<GameModeDto>> ReadAll(string organizationId, string titleId, string versionId, string? user)
  {
    await EnsureAccess(organizationId, titleId, versionId, user);
    var result = new List<GameModeDto>();
    foreach (var entity in await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
    {
      result.Add(await ToDto(titleId, versionId, entity));
    }
    return result;
  }

  public async Task<GameModeDto?> Read(string organizationId, string titleId, string versionId, string gameModeId, string? user)
  {
    await EnsureAccess(organizationId, titleId, versionId, user);
    var gameMode = (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .SingleOrDefault(entity => entity.RowKey == gameModeId);
    return gameMode is null ? null : await ToDto(titleId, versionId, gameMode);
  }

  public async Task<GameModeDto?> Update(string organizationId, string titleId, string versionId, string gameModeId, GameModeDto dto, string? user)
  {
    var version = await EnsureAccess(organizationId, titleId, versionId, user);
    EnsureWritable(version);
    ValidateDto(dto);

    var gameModes = await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId);
    var existing = gameModes.SingleOrDefault(gameMode => gameMode.RowKey == gameModeId);
    if (existing is null)
    {
      return null;
    }

    var previous = await ReadTriggers(titleId, versionId, existing);
    var savedTriggers = dto.Triggers is null ? previous : PrepareTriggers(dto.Triggers, previous);
    await triggers.Write(titleId, versionId, TriggerOwnerType, gameModeId, savedTriggers,
        child => ReadChildTriggers(titleId, child, gameModeId));
    await PreserveForChildren(titleId, versionId, existing);
    existing.PartitionKey = versionId;
    existing.Name = dto.Name;
    existing.IsDeleted = false;
    await entityDao.Update(versionId, existing);
    logger.LogInformation("Game mode {} updated in title version {}.", gameModeId, versionId);
    var result = mapper.ToDto(existing);
    result.Triggers = savedTriggers;
    return result;
  }

  public async Task<bool> Delete(string organizationId, string titleId, string versionId, string gameModeId, string? user)
  {
    var version = await EnsureAccess(organizationId, titleId, versionId, user);
    EnsureWritable(version);

    var gameModes = await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId);
    var existing = gameModes.SingleOrDefault(gameMode => gameMode.RowKey == gameModeId);
    if (existing is null)
    {
      return false;
    }

    await triggers.Write(titleId, versionId, TriggerOwnerType, gameModeId, await ReadTriggers(titleId, versionId, existing),
        child => ReadChildTriggers(titleId, child, gameModeId));
    await PreserveForChildren(titleId, versionId, existing);
    if (version.ParentVersionId is null)
    {
      await entityDao.Delete(versionId, gameModeId);
      await triggers.DeleteOwner(versionId, TriggerOwnerType, gameModeId);
    }
    else
    {
      existing.PartitionKey = versionId;
      existing.IsDeleted = true;
      await entityDao.Update(versionId, existing);
    }
    logger.LogInformation("Game mode {} deleted from title version {}.", gameModeId, versionId);
    return true;
  }

  protected override GameModeEntity CreateEntityVersion(GameModeEntity gameMode, string versionId, bool isDeleted)
  {
    return new GameModeEntity
    {
      PartitionKey = versionId,
      RowKey = gameMode.RowKey,
      Name = gameMode.Name,
      IsDeleted = isDeleted
    };
  }

  private static void ValidateDto(GameModeDto dto)
  {
    if (string.IsNullOrWhiteSpace(dto.Name) || dto.Name.Length > MaximumGameModeNameLength)
    {
      throw new ArgumentException($"Game mode names must be non-empty and cannot exceed {MaximumGameModeNameLength} characters.", nameof(dto));
    }

    if (dto.Triggers is not null)
    {
      if (dto.Triggers.Any(trigger => !IsValidTrigger(trigger)))
      {
        throw new ArgumentException("Invalid trigger data.", nameof(dto));
      }

      if (dto.Triggers.Any(trigger =>
          Encoding.Unicode.GetByteCount(JsonSerializer.Serialize(trigger)) > TriggerService.MaximumTriggerJsonPropertySize ||
          Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(trigger)) > TriggerService.MaximumTriggerJsonPropertySize))
      {
        throw new ArgumentException("Triggers exceed the maximum storage size.", nameof(dto));
      }
    }
  }

  private static bool IsValidTrigger(TriggerDto? trigger) =>
      trigger is not null &&
      typeof(GameEvent).Assembly.GetTypes().Any(type => !type.IsAbstract && typeof(GameEvent).IsAssignableFrom(type) && type.Name == trigger.EventName) &&
      trigger.Conditions is not null && trigger.Actions is not null &&
      trigger.Conditions.All(condition => condition is not null && Enum.IsDefined(condition.Operator) &&
          IsValidExpression(condition.Left) && IsValidExpression(condition.Right)) &&
      trigger.Actions.All(IsValidMutation);

  private async Task<List<TriggerDto>> ReadTriggers(string titleId, string versionId, GameModeEntity entity) =>
      await triggers.Read(titleId, versionId, TriggerOwnerType, entity.RowKey, entity.PartitionKey,
          await gameModeDao.GetLegacyTriggers(entity.PartitionKey, entity.RowKey));

  private async Task<GameModeDto> ToDto(string titleId, string versionId, GameModeEntity entity)
  {
    var dto = mapper.ToDto(entity);
    dto.Triggers = await ReadTriggers(titleId, versionId, entity);
    return dto;
  }

  private async Task<List<TriggerDto>> ReadChildTriggers(string titleId, string versionId, string ownerId)
  {
    var entity = (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .SingleOrDefault(e => e.RowKey == ownerId);
    return entity is null ? new() : await ReadTriggers(titleId, versionId, entity);
  }

  private static List<TriggerDto> PrepareTriggers(List<TriggerDto> requested, List<TriggerDto> previous)
  {
    var known = previous.Select(t => t.Id).ToHashSet();
    var used = new HashSet<string>();
    foreach (var trigger in requested)
    {
      if (trigger.Id is null) trigger.Id = Guid.NewGuid().ToString();
      else if (!known.Contains(trigger.Id)) throw new ArgumentException("Unknown trigger ID.");
      if (!used.Add(trigger.Id)) throw new ArgumentException("Duplicate trigger ID.");
    }
    return requested;
  }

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
