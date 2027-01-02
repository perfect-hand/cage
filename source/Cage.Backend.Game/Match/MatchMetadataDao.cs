using Azure.Data.Tables;
using Azure.Identity;

namespace Cage.Backend.Game.Match;

public class MatchMetadataDao
{
  private readonly TableClient matches;

  public MatchMetadataDao()
  {
    var uri = Environment.GetEnvironmentVariable("CAGE_GAME_TABLE_STORAGE_URI");
    var connectionString = Environment.GetEnvironmentVariable("CAGE_GAME_TABLE_STORAGE_CONNECTION_STRING") ?? "UseDevelopmentStorage=true";
    var tables = uri != null
        ? new TableServiceClient(new Uri(uri), new DefaultAzureCredential())
        : new TableServiceClient(connectionString);
    matches = tables.GetTableClient("Matches");
    matches.CreateIfNotExists();
  }

  public async Task Add(MatchMetadataEntity match) => await matches.AddEntityAsync(match);
}
