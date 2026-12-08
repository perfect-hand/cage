using Cage.Backend.Editor.Attribute;
using Cage.Backend.Editor.CardType;
using Cage.Backend.Editor.CardSet;
using Cage.Backend.Editor.Card;
using Cage.Backend.Editor.Organization;
using Cage.Backend.Editor.Tag;
using Cage.Backend.Editor.GameMode;
using Cage.Backend.Editor.GameLevel;
using Cage.Backend.Editor.DeckList;
using Cage.Backend.Editor.Trigger;

namespace Cage.Backend.Editor.Title;

public class TitleVersionService
{
  public const string InitialVersionName = "1.0";
  public const int MaximumVersionsPerTitle = 100;
  public const int MaximumVersionNameLength = 50;

  private readonly TitleVersionMapper mapper = new();
  private readonly TitleVersionDao titleVersionDao = new();
  private readonly TitleDao titleDao = new();
  private readonly AttributeDao attributeDao = new();
  private readonly TagDao tagDao = new();
  private readonly GameModeDao gameModeDao = new();
  private readonly GameLevelDao gameLevelDao = new();
  private readonly CardTypeDao cardTypeDao = new();
  private readonly CardSetDao cardSetDao = new();
  private readonly CardDao cardDao = new();
  private readonly DeckListDao deckListDao = new();
  private readonly TriggerDao triggerDao = new();
  private readonly OrganizationDao organizationDao = new();
  private readonly ILogger<TitleVersionService> logger;

  public TitleVersionService(ILogger<TitleVersionService> logger)
  {
    this.logger = logger;
  }

  public async Task<List<TitleVersionDto>> ReadAll(string organizationId, string titleId, string? user)
  {
    await EnsureTitleAccess(organizationId, titleId, user);
    return (await titleVersionDao.QueryByTitle(titleId))
        .Where(version => !version.IsDeleted)
        .Select(mapper.ToDto)
        .ToList();
  }

  public async Task<TitleVersionDto> Create(string organizationId, string titleId, TitleVersionDto dto, string? user)
  {
    await EnsureTitleAccess(organizationId, titleId, user);
    ValidateName(dto.Name);

    var versions = await titleVersionDao.QueryByTitle(titleId);
    if (versions.Count(version => !version.IsDeleted) >= MaximumVersionsPerTitle)
    {
      throw new ArgumentException($"Titles cannot have more than {MaximumVersionsPerTitle} versions.", nameof(dto));
    }

    var parentVersionId = dto.ParentVersionId;
    var parent = parentVersionId is null ? null : await titleVersionDao.Get(titleId, parentVersionId);
    if (parentVersionId is not null && (parent is null || parent.IsDeleted))
    {
      throw new ArgumentException("Parent version does not exist.", nameof(dto));
    }

    var version = mapper.ToEntity(dto, titleId, parentVersionId);
    await titleVersionDao.Add(version);
    logger.LogInformation("Version {} created for title {}.", version.RowKey, titleId);
    return mapper.ToDto(version);
  }

  public async Task<bool> Rename(string organizationId, string titleId, string versionId, TitleVersionDto dto, string? user)
  {
    await EnsureTitleAccess(organizationId, titleId, user);
    ValidateName(dto.Name);
    var version = await GetActiveVersion(titleId, versionId);
    if (version is null)
    {
      return false;
    }

    version.Name = dto.Name;
    await titleVersionDao.Update(version);
    logger.LogInformation("Version {} renamed in title {}.", versionId, titleId);
    return true;
  }

  public async Task<bool> SetReadOnly(string organizationId, string titleId, string versionId, bool isReadOnly, string? user)
  {
    await EnsureTitleAccess(organizationId, titleId, user);
    var version = await GetActiveVersion(titleId, versionId);
    if (version is null)
    {
      return false;
    }

    version.IsReadOnly = isReadOnly;
    await titleVersionDao.Update(version);
    logger.LogInformation("Version {} read-only state set to {} in title {}.", versionId, isReadOnly, titleId);
    return true;
  }

  public async Task<bool> Delete(string organizationId, string titleId, string versionId, string? user)
  {
    await EnsureTitleAccess(organizationId, titleId, user);
    var version = await GetActiveVersion(titleId, versionId);
    if (version is null)
    {
      return false;
    }

    var versions = await titleVersionDao.QueryByTitle(titleId);
    if (versions.Count(candidate => !candidate.IsDeleted) <= 1)
    {
      throw new InvalidOperationException("Titles must have at least one version.");
    }

    if (versions.Any(candidate => candidate.ParentVersionId == versionId))
    {
      version.IsDeleted = true;
      await titleVersionDao.Update(version);
    }
    else
    {
      var parentVersionId = version.ParentVersionId;
      await attributeDao.DeleteByTitleVersion(versionId);
      await tagDao.DeleteByTitleVersion(versionId);
      await gameModeDao.DeleteByTitleVersion(versionId);
      await gameLevelDao.DeleteByTitleVersion(versionId);
      await cardTypeDao.DeleteByTitleVersion(versionId);
      await cardSetDao.DeleteByTitleVersion(versionId);
      await cardDao.DeleteByTitleVersion(versionId);
      await deckListDao.DeleteByTitleVersion(versionId);
      await triggerDao.DeleteByTitleVersion(versionId);
      await titleVersionDao.Delete(titleId, versionId);
      await PruneDeletedAncestors(titleId, parentVersionId);
    }

    logger.LogInformation("Version {} deleted from title {}.", versionId, titleId);
    return true;
  }

  private async Task PruneDeletedAncestors(string titleId, string? versionId)
  {
    while (versionId is not null)
    {
      var version = await titleVersionDao.Get(titleId, versionId);
      if (version is not { IsDeleted: true })
      {
        return;
      }

      var versions = await titleVersionDao.QueryByTitle(titleId);
      if (versions.Any(candidate => candidate.ParentVersionId == versionId))
      {
        return;
      }

      var parentVersionId = version.ParentVersionId;
      await attributeDao.DeleteByTitleVersion(versionId);
      await tagDao.DeleteByTitleVersion(versionId);
      await gameModeDao.DeleteByTitleVersion(versionId);
      await gameLevelDao.DeleteByTitleVersion(versionId);
      await cardTypeDao.DeleteByTitleVersion(versionId);
      await cardSetDao.DeleteByTitleVersion(versionId);
      await cardDao.DeleteByTitleVersion(versionId);
      await deckListDao.DeleteByTitleVersion(versionId);
      await triggerDao.DeleteByTitleVersion(versionId);
      await titleVersionDao.Delete(titleId, versionId);
      logger.LogInformation("Deleted version {} storage pruned from title {}.", versionId, titleId);
      versionId = parentVersionId;
    }
  }

  private async Task<TitleVersionEntity?> GetActiveVersion(string titleId, string versionId)
  {
    var version = await titleVersionDao.Get(titleId, versionId);
    return version is { IsDeleted: false } ? version : null;
  }

  private static void ValidateName(string name)
  {
    if (name.Length > MaximumVersionNameLength)
    {
      throw new ArgumentException($"Version names cannot exceed {MaximumVersionNameLength} characters.", nameof(name));
    }
  }

  private async Task EnsureTitleAccess(string organizationId, string titleId, string? user)
  {
    if (string.IsNullOrEmpty(user) || !await organizationDao.IsUserInOrganization(organizationId, user))
    {
      throw new UnauthorizedAccessException();
    }

    if (!await titleDao.TitleExists(organizationId, titleId))
    {
      throw new UnauthorizedAccessException();
    }
  }
}
