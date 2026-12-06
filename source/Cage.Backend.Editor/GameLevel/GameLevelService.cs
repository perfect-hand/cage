using Cage.Backend.Editor.Title;

namespace Cage.Backend.Editor.GameLevel;

public class GameLevelService : VersionedTitleEntityService<GameLevelEntity>
{
  public const int MaximumGameLevelsPerTitle = 100;
  public const int MaximumGameLevelNameLength = 50;

  private readonly GameLevelMapper mapper = new();
  private readonly ILogger<GameLevelService> logger;

  public GameLevelService(ILogger<GameLevelService> logger) : base(new GameLevelDao())
  {
    this.logger = logger;
  }

  public async Task<GameLevelDto> Create(string organizationId, string titleId, string versionId, GameLevelDto dto, string? user)
  {
    var version = await EnsureAccess(organizationId, titleId, versionId, user);
    EnsureWritable(version);
    ValidateDto(dto);
    if ((await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId)).Count >= MaximumGameLevelsPerTitle)
    {
      throw new ArgumentException($"Titles cannot have more than {MaximumGameLevelsPerTitle} game levels.", nameof(dto));
    }

    var gameLevel = mapper.ToEntity(dto, versionId);
    await PreserveForChildren(titleId, versionId, gameLevel, isDeleted: true);
    await entityDao.Add(gameLevel);
    logger.LogInformation("Game level {} created in title version {}.", gameLevel.RowKey, versionId);
    return mapper.ToDto(gameLevel);
  }

  public async Task<List<GameLevelDto>> ReadAll(string organizationId, string titleId, string versionId, string? user)
  {
    await EnsureAccess(organizationId, titleId, versionId, user);
    return (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId)).Select(mapper.ToDto).ToList();
  }

  public async Task<GameLevelDto?> Read(string organizationId, string titleId, string versionId, string gameLevelId, string? user)
  {
    await EnsureAccess(organizationId, titleId, versionId, user);
    var gameLevel = (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .SingleOrDefault(entity => entity.RowKey == gameLevelId);
    return gameLevel is null ? null : mapper.ToDto(gameLevel);
  }

  public async Task<bool> Update(string organizationId, string titleId, string versionId, string gameLevelId, GameLevelDto dto, string? user)
  {
    var version = await EnsureAccess(organizationId, titleId, versionId, user);
    EnsureWritable(version);
    ValidateDto(dto);
    var existing = (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .SingleOrDefault(gameLevel => gameLevel.RowKey == gameLevelId);
    if (existing is null)
    {
      return false;
    }

    await PreserveForChildren(titleId, versionId, existing);
    existing.PartitionKey = versionId;
    existing.Name = dto.Name;
    existing.PlayerCount = dto.PlayerCount;
    existing.IsDeleted = false;
    await entityDao.Update(versionId, existing);
    logger.LogInformation("Game level {} updated in title version {}.", gameLevelId, versionId);
    return true;
  }

  public async Task<bool> Delete(string organizationId, string titleId, string versionId, string gameLevelId, string? user)
  {
    var version = await EnsureAccess(organizationId, titleId, versionId, user);
    EnsureWritable(version);
    var existing = (await entityDao.QueryByTitleVersionAndAncestors(titleId, versionId))
        .SingleOrDefault(gameLevel => gameLevel.RowKey == gameLevelId);
    if (existing is null)
    {
      return false;
    }

    await PreserveForChildren(titleId, versionId, existing);
    if (version.ParentVersionId is null)
    {
      await entityDao.Delete(versionId, gameLevelId);
    }
    else
    {
      existing.PartitionKey = versionId;
      existing.IsDeleted = true;
      await entityDao.Update(versionId, existing);
    }
    logger.LogInformation("Game level {} deleted from title version {}.", gameLevelId, versionId);
    return true;
  }

  protected override GameLevelEntity CreateEntityVersion(GameLevelEntity gameLevel, string versionId, bool isDeleted)
  {
    return new GameLevelEntity
    {
      PartitionKey = versionId,
      RowKey = gameLevel.RowKey,
      Name = gameLevel.Name,
      PlayerCount = gameLevel.PlayerCount,
      IsDeleted = isDeleted
    };
  }

  private static void ValidateDto(GameLevelDto dto)
  {
    if (string.IsNullOrWhiteSpace(dto.Name) || dto.Name.Length > MaximumGameLevelNameLength)
    {
      throw new ArgumentException($"Game level names must be non-empty and cannot exceed {MaximumGameLevelNameLength} characters.", nameof(dto));
    }
    if (dto.PlayerCount <= 0)
    {
      throw new ArgumentException("Player count must be positive.", nameof(dto));
    }
  }
}
