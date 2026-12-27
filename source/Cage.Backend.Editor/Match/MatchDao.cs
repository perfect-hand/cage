using Azure.Data.Tables;

namespace Cage.Backend.Editor.Match;

public class MatchDao : TableDao
{
  public const string TableName = "Matches";
  public const int MaximumHistorySize = 100;
  private readonly TableClient matches;

  public MatchDao()
  {
    matches = CreateTableClient(TableName);
  }

  public async Task<List<MatchMetadataEntity>> ReadRecent(string versionId)
  {
    var result = new List<MatchMetadataEntity>();
    string? continuation = null;
    do
    {
      var remaining = MaximumHistorySize - result.Count;
      var query = matches.QueryAsync<MatchMetadataEntity>(entity => entity.PartitionKey == versionId, maxPerPage: remaining);
      await foreach (var page in query.AsPages(continuation, remaining))
      {
        result.AddRange(page.Values);
        continuation = page.ContinuationToken;
        break;
      }
    } while (continuation is not null && result.Count < MaximumHistorySize);

    return result;
  }
}
