using Azure;
using Azure.Data.Tables;
using Cage.Backend.Editor.Title;

namespace Cage.Backend.Editor.Trigger;

public class TriggerEntity : ITableEntity, IVersionedTitleEntity
{
  public required string PartitionKey { get; set; }
  public required string RowKey { get; set; }
  public DateTimeOffset? Timestamp { get; set; }
  public ETag ETag { get; set; }
  public required string Name { get; set; }
  public required string OwnerType { get; set; }
  public required string OwnerId { get; set; }
  public required string TriggerId { get; set; }
  public string? DefinitionJson { get; set; }
  public bool IsDeleted { get; set; }
}
