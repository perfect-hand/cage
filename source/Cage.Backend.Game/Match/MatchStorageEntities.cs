using Azure;
using Azure.Data.Tables;

namespace Cage.Backend.Game.Match;

public class VersionedEntity : ITableEntity
{
  public string PartitionKey { get; set; } = string.Empty;
  public string RowKey { get; set; } = string.Empty;
  public DateTimeOffset? Timestamp { get; set; }
  public ETag ETag { get; set; }
  public bool IsDeleted { get; set; }
}

public class TitleVersionEntity : VersionedEntity
{
  public string? ParentVersionId { get; set; }
}

public class DeckListEntity : VersionedEntity
{
  public string CardsJson { get; set; } = "[]";
}

public class CardTypeEntity : VersionedEntity
{
  public string? ParentId { get; set; }
  public string AttributesJson { get; set; } = "{}";
  public string TagsJson { get; set; } = "[]";
}

public class CardEntity : VersionedEntity
{
  public string? CardTypeId { get; set; }
  public string AttributesJson { get; set; } = "{}";
  public string TagsJson { get; set; } = "[]";
}

public class GameModeEntity : VersionedEntity { }

public class GameLevelEntity : VersionedEntity { }

public class TriggerEntity : VersionedEntity
{
  public string? OwnerType { get; set; }
  public string? OwnerId { get; set; }
  public string? DefinitionJson { get; set; }
}
