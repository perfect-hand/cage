using Azure;
using Azure.Data.Tables;

namespace Cage.Backend.Game.Match.Model;

public class VersionedEntity : ITableEntity
{
  public string PartitionKey { get; set; } = string.Empty;
  public string RowKey { get; set; } = string.Empty;
  public DateTimeOffset? Timestamp { get; set; }
  public ETag ETag { get; set; }
  public bool IsDeleted { get; set; }
}
