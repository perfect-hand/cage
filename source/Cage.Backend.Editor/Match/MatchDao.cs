using System.Text.Json;
using Azure;
using Azure.Data.Tables;
using Azure.Identity;
using Azure.Storage.Blobs;

namespace Cage.Backend.Editor.Match;

public class MatchDao : TableDao
{
  public const string TableName = "Matches";
  public const string BlobName = "match.json";
  public const int MaximumHistorySize = 100;
  private readonly TableClient matches;
  private readonly BlobServiceClient blobServiceClient;

  public MatchDao()
  {
    matches = CreateTableClient(TableName);

    // Use CAGE_BLOB_STORAGE_URI to connect to Azure Blob Storage in production.
    // Use CAGE_BLOB_STORAGE_CONNECTION_STRING for connecting to Azurite in Testcontainers.
    var storageUri = Environment.GetEnvironmentVariable("CAGE_BLOB_STORAGE_URI");
    var connectionString = Environment.GetEnvironmentVariable("CAGE_BLOB_STORAGE_CONNECTION_STRING") ?? "UseDevelopmentStorage=true";
    blobServiceClient = storageUri != null
        ? new BlobServiceClient(new Uri(storageUri), new DefaultAzureCredential())
        : new BlobServiceClient(connectionString);
  }

  public static string ContainerName(string matchId) => "matches-" + matchId;

  public async Task<MatchMetadataEntity?> Read(string versionId, string matchId)
  {
    await foreach (var entity in matches.QueryAsync<MatchMetadataEntity>(
        entity => entity.PartitionKey == versionId && entity.MatchId == matchId))
    {
      return entity;
    }

    return null;
  }

  public async Task<JsonElement?> ReadBlob(string matchId)
  {
    try
    {
      var blob = blobServiceClient.GetBlobContainerClient(ContainerName(matchId)).GetBlobClient(BlobName);
      var content = await blob.DownloadContentAsync();
      return content.Value.Content.ToObjectFromJson<JsonElement>();
    }
    catch (RequestFailedException e) when (e.Status == 404)
    {
      return null;
    }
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
