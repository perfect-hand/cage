using Azure;
using Azure.Data.Tables;
using Cage.Backend.Editor.Title;

namespace Cage.Backend.Editor.DeckList;

public class DeckListDao : VersionedTitleEntityDao<DeckListEntity>
{
  public const string DeckListsTableName = "DeckLists";

  private readonly TableClient deckListsTableClient;

  public DeckListDao()
  {
    deckListsTableClient = CreateTableClient(DeckListsTableName);
  }

  public override async Task Add(DeckListEntity deckList)
  {
    await deckListsTableClient.AddEntityAsync(deckList);
  }

  public override Task<List<DeckListEntity>> QueryByTitleVersion(string titleVersionId)
  {
    return Task.FromResult(deckListsTableClient.Query<DeckListEntity>(entity => entity.PartitionKey == titleVersionId).ToList());
  }

  public override async Task<DeckListEntity?> Get(string titleVersionId, string deckListId)
  {
    var response = await deckListsTableClient.GetEntityIfExistsAsync<DeckListEntity>(titleVersionId, deckListId);
    return response.HasValue ? response.Value : null;
  }

  public override async Task Update(string titleVersionId, DeckListEntity deckList)
  {
    deckList.PartitionKey = titleVersionId;
    await deckListsTableClient.UpsertEntityAsync(deckList, TableUpdateMode.Replace);
  }

  public override async Task<bool> Delete(string titleVersionId, string deckListId)
  {
    var deckList = await deckListsTableClient.GetEntityIfExistsAsync<DeckListEntity>(titleVersionId, deckListId);
    if (!deckList.HasValue)
    {
      return false;
    }

    await deckListsTableClient.DeleteEntityAsync(titleVersionId, deckListId);
    return true;
  }

  public override async Task DeleteByTitleVersion(string titleVersionId)
  {
    foreach (var deckList in await QueryByTitleVersion(titleVersionId))
    {
      await deckListsTableClient.DeleteEntityAsync(titleVersionId, deckList.RowKey);
    }
  }
}
