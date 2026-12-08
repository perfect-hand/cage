using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cage.Backend.Editor.Title;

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

  public async Task<List<TriggerDto>> Read(string titleId, string versionId, string ownerType, string ownerId,
      string? legacyVersionId = null, string? legacyJson = null)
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
            return await Read(titleId, versionId, ownerType, ownerId, legacyVersionId, legacyJson);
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
      if (current == legacyVersionId && legacyJson is not null)
      {
        var triggers = JsonSerializer.Deserialize<List<TriggerDto>>(legacyJson) ?? new();
        for (var i = 0; i < triggers.Count; i++)
        {
          triggers[i].Id ??= Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{ownerType.Length}:{ownerType}{ownerId}:{i}"))).ToLowerInvariant();
        }
        return triggers;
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
}
