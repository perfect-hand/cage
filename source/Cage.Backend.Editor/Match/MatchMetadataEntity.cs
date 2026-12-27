using Azure;
using Azure.Data.Tables;

namespace Cage.Backend.Editor.Match;

public class MatchMetadataEntity : ITableEntity
{
  public string PartitionKey { get; set; } = string.Empty;
  public string RowKey { get; set; } = string.Empty;
  public DateTimeOffset? Timestamp { get; set; }
  public ETag ETag { get; set; }
  public string MatchId { get; set; } = string.Empty;
  public DateTimeOffset StartedAt { get; set; }
  public string GameModeId { get; set; } = string.Empty;
  public string GameLevelId { get; set; } = string.Empty;
}
