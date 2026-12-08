using Cage.Backend.Editor.Title;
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

  public GameModeService(ILogger<GameModeService> logger) : base(new GameModeDao())
  {
    this.logger = logger;
    triggers = new TriggerService(logger);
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
    await PreserveForChildren(titleId, versionId, gameMode, isDeleted: true);
    await entityDao.Add(gameMode);
    logger.LogInformation("Game mode {} created in title version {}.", gameMode.RowKey, versionId);
    return mapper.ToDto(gameMode);
  }

  public async Task<List<GameModeDto>> ReadAll(string organizationId, string titleId, string versionId, string? user)
  {
    await EnsureAccess(organizationId, titleId, versionId, user);
    var result = new List<GameModeDto>();
    foreach (var entity in await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
    {
      result.Add(mapper.ToDto(entity));
    }
    return result;
  }

  public async Task<GameModeDto?> Read(string organizationId, string titleId, string versionId, string gameModeId, string? user)
  {
    await EnsureAccess(organizationId, titleId, versionId, user);
    var gameMode = (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .SingleOrDefault(entity => entity.RowKey == gameModeId);
    return gameMode is null ? null : mapper.ToDto(gameMode);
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

    await PreserveForChildren(titleId, versionId, existing);
    existing.PartitionKey = versionId;
    existing.Name = dto.Name;
    existing.IsDeleted = false;
    await entityDao.Update(versionId, existing);
    logger.LogInformation("Game mode {} updated in title version {}.", gameModeId, versionId);
    return mapper.ToDto(existing);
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

    await triggers.PreserveChildren(titleId, versionId, TriggerOwnerType, gameModeId,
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

  }

  public async Task<List<TriggerDto>?> ReadTriggers(string organizationId, string titleId, string versionId, string gameModeId, string? user)
  {
    await EnsureAccess(organizationId, titleId, versionId, user);
    if (await FindGameMode(titleId, versionId, gameModeId) is null) return null;
    return await triggers.Read(titleId, versionId, TriggerOwnerType, gameModeId);
  }

  public async Task<TriggerDto?> CreateTrigger(string organizationId, string titleId, string versionId, string gameModeId, TriggerDto trigger, string? user)
  {
    var version = await EnsureAccess(organizationId, titleId, versionId, user);
    EnsureWritable(version);
    if (await FindGameMode(titleId, versionId, gameModeId) is null) return null;
    return await triggers.Create(titleId, versionId, TriggerOwnerType, gameModeId, trigger,
        child => ReadChildTriggers(titleId, child, gameModeId));
  }

  public async Task<TriggerDto?> UpdateTrigger(string organizationId, string titleId, string versionId, string gameModeId,
      string triggerId, string revision, TriggerDto trigger, string? user)
  {
    var version = await EnsureAccess(organizationId, titleId, versionId, user);
    EnsureWritable(version);
    if (await FindGameMode(titleId, versionId, gameModeId) is null) return null;
    try
    {
      return await triggers.Update(titleId, versionId, TriggerOwnerType, gameModeId, triggerId, revision, trigger,
          child => ReadChildTriggers(titleId, child, gameModeId));
    }
    catch (KeyNotFoundException)
    {
      return null;
    }
  }

  public async Task<bool> DeleteTrigger(string organizationId, string titleId, string versionId, string gameModeId,
      string triggerId, string revision, string? user)
  {
    var version = await EnsureAccess(organizationId, titleId, versionId, user);
    EnsureWritable(version);
    if (await FindGameMode(titleId, versionId, gameModeId) is null) return false;
    return await triggers.Delete(titleId, versionId, TriggerOwnerType, gameModeId, triggerId, revision,
        child => ReadChildTriggers(titleId, child, gameModeId));
  }

  private async Task<GameModeEntity?> FindGameMode(string titleId, string versionId, string gameModeId) =>
      (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
          .SingleOrDefault(entity => entity.RowKey == gameModeId);

  private async Task<List<TriggerDto>> ReadChildTriggers(string titleId, string versionId, string ownerId)
  {
    var entity = (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .SingleOrDefault(e => e.RowKey == ownerId);
    return entity is null ? new() : await triggers.Read(titleId, versionId, TriggerOwnerType, ownerId);
  }

}
