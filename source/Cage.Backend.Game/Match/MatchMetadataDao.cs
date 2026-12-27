using Azure.Data.Tables;
using Azure.Identity;

namespace Cage.Backend.Game.Match;

public class MatchMetadataDao
{
  private readonly TableClient matches;
  private readonly SemaphoreSlim initializationLock = new(1, 1);
  private bool initialized;

  public MatchMetadataDao()
  {
    var uri = Environment.GetEnvironmentVariable("CAGE_TABLE_STORAGE_URI");
    var connectionString = Environment.GetEnvironmentVariable("CAGE_TABLE_STORAGE_CONNECTION_STRING") ?? "UseDevelopmentStorage=true";
    var tables = uri != null
        ? new TableServiceClient(new Uri(uri), new DefaultAzureCredential())
        : new TableServiceClient(connectionString);
    matches = tables.GetTableClient("Matches");
  }

  public async Task Add(MatchMetadataEntity match)
  {
    await initializationLock.WaitAsync();
    try
    {
      if (!initialized)
      {
        await matches.CreateIfNotExistsAsync();
        initialized = true;
      }
    }
    finally
    {
      initializationLock.Release();
    }

    await matches.AddEntityAsync(match);
  }
}
