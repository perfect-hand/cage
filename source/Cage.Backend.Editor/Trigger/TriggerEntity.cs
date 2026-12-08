using Azure;
using Azure.Data.Tables;

namespace Cage.Backend.Editor.Trigger;

public class TriggerEntity : ITableEntity
{
  public required string PartitionKey { get; set; }
  public required string RowKey { get; set; }
  public DateTimeOffset? Timestamp { get; set; }
  public ETag ETag { get; set; }
  public required string OwnerType { get; set; }
  public required string OwnerId { get; set; }
  public required string Generation { get; set; }
  public string? TriggerId { get; set; }
  public int Order { get; set; }
  public string? DefinitionJson { get; set; }
  public bool IsManifest { get; set; }
  public bool IsDeleted { get; set; }
  public int Count { get; set; }
}
