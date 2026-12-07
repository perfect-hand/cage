using System.Net;
using System.Net.Http.Json;
using Cage.Backend.Editor.DeckList;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Cage.Backend.Editor.Tests;

public class DeckListEndpointTests : EndpointTest, IClassFixture<WebApplicationFactory<Program>>
{
  public DeckListEndpointTests(WebApplicationFactory<Program> factory) : base(factory)
  {
  }

  [Fact]
  public async Task CreatesDeckList()
  {
    // GIVEN
    var (organizationId, titleId, versionId, _, cardId) = await AddTitleVersionAndCard();
    var path = DeckListsPath(organizationId, titleId, versionId);

    // WHEN
    var response = await httpClient.PostAsJsonAsync(path, DeckList("Starter", (cardId, 3)));

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var created = (await response.Content.ReadFromJsonAsync<DeckListDto>())!;
    Assert.NotNull(created.Id);
    Assert.Equal("Starter", created.Name);
    Assert.True(created.IsValid);
    Assert.Equal($"{path}/{created.Id}", response.Headers.Location?.OriginalString);
    var card = Assert.Single(created.Cards);
    Assert.Equal(cardId, card.CardId);
    Assert.Equal(3, card.Count);
    var stored = Assert.Single(testDao.QueryDeckListsByTitleVersion(versionId));
    Assert.Equal(created.Id, stored.RowKey);
  }

  [Fact]
  public async Task ReadsDeckList()
  {
    // GIVEN
    var (organizationId, titleId, versionId, _, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(versionId, "Starter", [new DeckListCardDto { CardId = cardId, Count = 2 }]);

    // WHEN
    var response = await httpClient.GetAsync($"{DeckListsPath(organizationId, titleId, versionId)}/{deckListId}");

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var dto = (await response.Content.ReadFromJsonAsync<DeckListDto>())!;
    Assert.Equal(deckListId, dto.Id);
    Assert.Equal("Starter", dto.Name);
    Assert.True(dto.IsValid);
    var card = Assert.Single(dto.Cards);
    Assert.Equal(cardId, card.CardId);
    Assert.Equal(2, card.Count);
  }

  [Fact]
  public async Task UnmodifiedInheritedDeckListAndCardRemainValidInDeeperVersion()
  {
    // GIVEN
    var (organizationId, titleId, rootVersionId, _, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(rootVersionId, "Starter", [new DeckListCardDto { CardId = cardId, Count = 2 }]);
    var childVersionId = await testDao.AddVersion(titleId, "2", rootVersionId);
    var grandchildVersionId = await testDao.AddVersion(titleId, "3", childVersionId);

    // WHEN
    var response = await httpClient.GetAsync($"{DeckListsPath(organizationId, titleId, grandchildVersionId)}/{deckListId}");

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var dto = (await response.Content.ReadFromJsonAsync<DeckListDto>())!;
    Assert.Equal(deckListId, dto.Id);
    Assert.True(dto.IsValid);
    var card = Assert.Single(dto.Cards);
    Assert.Equal(cardId, card.CardId);
    Assert.Equal(2, card.Count);
  }

  [Fact]
  public async Task ListsDeckListsForTitleVersion()
  {
    // GIVEN
    var (organizationId, titleId, versionId, _, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(versionId, "Starter", [new DeckListCardDto { CardId = cardId, Count = 1 }]);
    await testDao.AddDeckList(Guid.NewGuid().ToString(), "Other");

    // WHEN
    var response = await httpClient.GetAsync(DeckListsPath(organizationId, titleId, versionId));

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var dto = Assert.Single((await response.Content.ReadFromJsonAsync<List<DeckListDto>>())!);
    Assert.Equal(deckListId, dto.Id);
    Assert.True(dto.IsValid);
  }

  [Fact]
  public async Task UpdatesDeckList()
  {
    // GIVEN
    var (organizationId, titleId, versionId, _, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(versionId, "Old", [new DeckListCardDto { CardId = cardId, Count = 1 }]);

    // WHEN
    var response = await httpClient.PutAsJsonAsync(
        $"{DeckListsPath(organizationId, titleId, versionId)}/{deckListId}",
        DeckList("New", (cardId, 4)));

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    var stored = Assert.Single(testDao.QueryDeckListsByTitleVersion(versionId));
    Assert.Equal("New", stored.Name);
    Assert.Equal(4, Assert.Single(System.Text.Json.JsonSerializer.Deserialize<List<DeckListCardDto>>(stored.CardsJson)!).Count);
  }

  [Fact]
  public async Task DeletesDeckList()
  {
    // GIVEN
    var (organizationId, titleId, versionId, _, cardId) = await AddTitleVersionAndCard();
    await testDao.AddDeckList(versionId, "Starter", [new DeckListCardDto { CardId = cardId, Count = 1 }]);

    // WHEN
    var response = await httpClient.DeleteAsync($"{DeckListsPath(organizationId, titleId, versionId)}/{Assert.Single(testDao.QueryDeckListsByTitleVersion(versionId)).RowKey}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryDeckListsByTitleVersion(versionId));
  }

  [Theory]
  [InlineData("create")]
  [InlineData("update")]
  public async Task RejectsNameOverMaximumLength(string action)
  {
    // GIVEN
    var (organizationId, titleId, versionId, _, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(versionId, "Original");
    var path = DeckListsPath(organizationId, titleId, versionId);

    // WHEN
    var response = action == "create"
        ? await httpClient.PostAsJsonAsync(path, DeckList(new string('a', DeckListService.MaximumDeckListNameLength + 1)))
        : await httpClient.PutAsJsonAsync($"{path}/{deckListId}", DeckList(new string('a', DeckListService.MaximumDeckListNameLength + 1), (cardId, 1)));

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Equal("Original", Assert.Single(testDao.QueryDeckListsByTitleVersion(versionId)).Name);
  }

  [Theory]
  [InlineData("create")]
  [InlineData("update")]
  public async Task RejectsNonPositiveCardCount(string action)
  {
    // GIVEN
    var (organizationId, titleId, versionId, _, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(versionId, "Original", [new DeckListCardDto { CardId = cardId, Count = 1 }]);
    var path = DeckListsPath(organizationId, titleId, versionId);

    // WHEN
    var response = action == "create"
        ? await httpClient.PostAsJsonAsync(path, DeckList("Invalid", (cardId, 0)))
        : await httpClient.PutAsJsonAsync($"{path}/{deckListId}", DeckList("Invalid", (cardId, 0)));

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Equal("Original", Assert.Single(testDao.QueryDeckListsByTitleVersion(versionId)).Name);
  }

  [Fact]
  public async Task RejectsCardsThatDoNotExistInTitleVersion()
  {
    // GIVEN
    var (organizationId, titleId, versionId, _, _) = await AddTitleVersionAndCard();

    // WHEN
    var response = await httpClient.PostAsJsonAsync(
        DeckListsPath(organizationId, titleId, versionId),
        DeckList("Invalid", (Guid.NewGuid().ToString(), 1)));

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Empty(testDao.QueryDeckListsByTitleVersion(versionId));
  }

  [Fact]
  public async Task RejectsDuplicateCards()
  {
    // GIVEN
    var (organizationId, titleId, versionId, _, cardId) = await AddTitleVersionAndCard();

    // WHEN
    var response = await httpClient.PostAsJsonAsync(
        DeckListsPath(organizationId, titleId, versionId),
        DeckList("Invalid", (cardId, 1), (cardId, 2)));

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Empty(testDao.QueryDeckListsByTitleVersion(versionId));
  }

  [Fact]
  public async Task RejectsMoreThanMaximumDeckListsInTitle()
  {
    // GIVEN
    var (organizationId, titleId, versionId, _, _) = await AddTitleVersionAndCard();
    for (var i = 0; i < DeckListService.MaximumDeckListsPerTitle; i++)
    {
      await testDao.AddDeckList(versionId, $"List {i}");
    }

    // WHEN
    var response = await httpClient.PostAsJsonAsync(
        DeckListsPath(organizationId, titleId, versionId),
        DeckList("Excess"));

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Equal(DeckListService.MaximumDeckListsPerTitle, testDao.QueryDeckListsByTitleVersion(versionId).Count);
  }

  [Fact]
  public async Task ChildVersionInheritsDeckListAndCanOverrideItWithoutChangingParent()
  {
    // GIVEN
    var (organizationId, titleId, parentVersionId, _, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(parentVersionId, "Parent", [new DeckListCardDto { CardId = cardId, Count = 1 }]);
    var childVersionId = await testDao.AddVersion(titleId, "2", parentVersionId);

    // WHEN
    var response = await httpClient.PutAsJsonAsync(
        $"{DeckListsPath(organizationId, titleId, childVersionId)}/{deckListId}",
        DeckList("Child", (cardId, 5)));

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    var parent = Assert.Single(testDao.QueryDeckListsByTitleVersion(parentVersionId));
    Assert.Equal("Parent", parent.Name);
    Assert.Equal(1, Assert.Single(System.Text.Json.JsonSerializer.Deserialize<List<DeckListCardDto>>(parent.CardsJson)!).Count);
    var child = Assert.Single(testDao.QueryDeckListsByTitleVersion(childVersionId));
    Assert.Equal("Child", child.Name);
    Assert.Equal(5, Assert.Single(System.Text.Json.JsonSerializer.Deserialize<List<DeckListCardDto>>(child.CardsJson)!).Count);
  }

  [Fact]
  public async Task ParentUpdatePreservesChildDeckListSnapshot()
  {
    // GIVEN
    var (organizationId, titleId, parentVersionId, _, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(parentVersionId, "Original", [new DeckListCardDto { CardId = cardId, Count = 1 }]);
    var childVersionId = await testDao.AddVersion(titleId, "2", parentVersionId);

    // WHEN
    var response = await httpClient.PutAsJsonAsync(
        $"{DeckListsPath(organizationId, titleId, parentVersionId)}/{deckListId}",
        DeckList("Updated", (cardId, 4)));

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    var child = Assert.Single(testDao.QueryDeckListsByTitleVersion(childVersionId));
    Assert.Equal("Original", child.Name);
    Assert.Equal(1, Assert.Single(System.Text.Json.JsonSerializer.Deserialize<List<DeckListCardDto>>(child.CardsJson)!).Count);
  }

  [Fact]
  public async Task ParentDeckListCreatedAfterForkIsHiddenFromChildVersion()
  {
    // GIVEN
    var (organizationId, titleId, parentVersionId, _, cardId) = await AddTitleVersionAndCard();
    var childVersionId = await testDao.AddVersion(titleId, "2", parentVersionId);

    // WHEN
    var response = await httpClient.PostAsJsonAsync(
        DeckListsPath(organizationId, titleId, parentVersionId),
        DeckList("Late", (cardId, 1)));

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    Assert.Contains(testDao.QueryDeckListsByTitleVersion(childVersionId), deckList => deckList.IsDeleted);
  }

  [Fact]
  public async Task InheritedDeckListRemainsVisibleButInvalidAfterCardIsDeletedInDescendant()
  {
    // GIVEN
    var (organizationId, titleId, parentVersionId, cardSetId, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(parentVersionId, "Starter", [new DeckListCardDto { CardId = cardId, Count = 1 }]);
    var childVersionId = await testDao.AddVersion(titleId, "2", parentVersionId);

    // GIVEN
    await testDao.AddCardSnapshot(childVersionId, cardId, cardSetId, Guid.NewGuid().ToString(), "Deleted", isDeleted: true);

    // WHEN
    var childReadResponse = await httpClient.GetAsync(DeckListsPath(organizationId, titleId, childVersionId));

    // THEN
    Assert.Equal(HttpStatusCode.OK, childReadResponse.StatusCode);
    var childDeckList = Assert.Single((await childReadResponse.Content.ReadFromJsonAsync<List<DeckListDto>>())!);
    Assert.False(childDeckList.IsValid);
    Assert.Equal(cardId, Assert.Single(childDeckList.Cards).CardId);
    Assert.Single(testDao.QueryCardsByTitleVersion(parentVersionId));
  }

  [Fact]
  public async Task InvalidInheritedDeckListCanBeEditedToRemoveDeletedCard()
  {
    // GIVEN
    var (organizationId, titleId, parentVersionId, cardSetId, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(parentVersionId, "Starter", [new DeckListCardDto { CardId = cardId, Count = 1 }]);
    var childVersionId = await testDao.AddVersion(titleId, "2", parentVersionId);
    await testDao.AddCardSnapshot(childVersionId, cardId, cardSetId, Guid.NewGuid().ToString(), "Deleted", isDeleted: true);

    // WHEN
    var response = await httpClient.PutAsJsonAsync(
        $"{DeckListsPath(organizationId, titleId, childVersionId)}/{deckListId}",
        DeckList("Starter", Array.Empty<(string CardId, int Count)>()));

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    var child = Assert.Single(testDao.QueryDeckListsByTitleVersion(childVersionId));
    Assert.Empty(System.Text.Json.JsonSerializer.Deserialize<List<DeckListCardDto>>(child.CardsJson)!);
    Assert.Equal(cardId, Assert.Single(System.Text.Json.JsonSerializer.Deserialize<List<DeckListCardDto>>(
        Assert.Single(testDao.QueryDeckListsByTitleVersion(parentVersionId)).CardsJson)!).CardId);
  }

  [Fact]
  public async Task UpdatingInheritedCardInDescendantKeepsDeckListValid()
  {
    // GIVEN
    var (organizationId, titleId, parentVersionId, cardSetId, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(parentVersionId, "Starter", [new DeckListCardDto { CardId = cardId, Count = 1 }]);
    var childVersionId = await testDao.AddVersion(titleId, "2", parentVersionId);
    var cardTypeId = testDao.QueryCardTypesByTitleVersion(parentVersionId).Single().RowKey;
    await testDao.AddCardSnapshot(childVersionId, cardId, cardSetId, cardTypeId, "Updated card");

    // WHEN
    var readDeckListResponse = await httpClient.GetAsync($"{DeckListsPath(organizationId, titleId, childVersionId)}/{deckListId}");

    // THEN
    Assert.Equal(HttpStatusCode.OK, readDeckListResponse.StatusCode);
    var dto = (await readDeckListResponse.Content.ReadFromJsonAsync<DeckListDto>())!;
    Assert.True(dto.IsValid);
    Assert.Equal(cardId, Assert.Single(dto.Cards).CardId);
  }

  [Fact]
  public async Task DeletingInheritedDeckListInChildDoesNotDeleteParent()
  {
    // GIVEN
    var (organizationId, titleId, parentVersionId, _, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(parentVersionId, "Starter", [new DeckListCardDto { CardId = cardId, Count = 1 }]);
    var childVersionId = await testDao.AddVersion(titleId, "2", parentVersionId);

    // WHEN
    var response = await httpClient.DeleteAsync($"{DeckListsPath(organizationId, titleId, childVersionId)}/{deckListId}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Single(testDao.QueryDeckListsByTitleVersion(parentVersionId));
    Assert.Contains(testDao.QueryDeckListsByTitleVersion(childVersionId), deckList => deckList.RowKey == deckListId && deckList.IsDeleted);
  }

  [Fact]
  public async Task DeletingDeckListInParentPreservesChildVersionSnapshot()
  {
    // GIVEN
    var (organizationId, titleId, parentVersionId, _, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(
        parentVersionId,
        "Starter",
        [new DeckListCardDto { CardId = cardId, Count = 2 }]);
    var childVersionId = await testDao.AddVersion(titleId, "2", parentVersionId);

    // WHEN
    var response = await httpClient.DeleteAsync(
        $"{DeckListsPath(organizationId, titleId, parentVersionId)}/{deckListId}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryDeckListsByTitleVersion(parentVersionId));
    var childResponse = await httpClient.GetAsync(
        DeckListsPath(organizationId, titleId, childVersionId));
    Assert.Equal(HttpStatusCode.OK, childResponse.StatusCode);
    var childDeckList = Assert.Single(
        (await childResponse.Content.ReadFromJsonAsync<List<DeckListDto>>())!);
    Assert.Equal(deckListId, childDeckList.Id);
    Assert.True(childDeckList.IsValid);
    Assert.Equal(2, Assert.Single(childDeckList.Cards).Count);
    var childSnapshot = Assert.Single(testDao.QueryDeckListsByTitleVersion(childVersionId));
    Assert.Equal(deckListId, childSnapshot.RowKey);
    Assert.False(childSnapshot.IsDeleted);
  }

  [Theory]
  [InlineData("list")]
  [InlineData("read")]
  [InlineData("create")]
  [InlineData("update")]
  [InlineData("delete")]
  public async Task RejectsUnauthenticatedRequests(string action)
  {
    // GIVEN
    var (organizationId, titleId, versionId, _, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(versionId, "Original", [new DeckListCardDto { CardId = cardId, Count = 1 }]);
    var path = DeckListsPath(organizationId, titleId, versionId);
    var dto = DeckList("Changed", (cardId, 2));

    // WHEN
    var response = action switch
    {
      "list" => await unauthorizedHttpClient.GetAsync(path),
      "read" => await unauthorizedHttpClient.GetAsync($"{path}/{deckListId}"),
      "create" => await unauthorizedHttpClient.PostAsJsonAsync(path, dto),
      "update" => await unauthorizedHttpClient.PutAsJsonAsync($"{path}/{deckListId}", dto),
      _ => await unauthorizedHttpClient.DeleteAsync($"{path}/{deckListId}")
    };

    // THEN
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    Assert.Equal("Original", Assert.Single(testDao.QueryDeckListsByTitleVersion(versionId)).Name);
  }

  [Theory]
  [InlineData("list")]
  [InlineData("read")]
  [InlineData("create")]
  [InlineData("update")]
  [InlineData("delete")]
  public async Task RejectsRequestsInForeignOrganization(string action)
  {
    // GIVEN
    var organizationId = Guid.NewGuid().ToString();
    var titleId = await testDao.AddTitle(organizationId, "Title");
    var versionId = testDao.GetInitialVersionId(titleId);
    var cardSetId = await testDao.AddCardSet(versionId, "Characters");
    var cardTypeId = await testDao.AddCardType(versionId, "Hero");
    var cardId = await testDao.AddCard(versionId, cardSetId, cardTypeId, "Knight");
    var deckListId = await testDao.AddDeckList(versionId, "Original", [new DeckListCardDto { CardId = cardId, Count = 1 }]);
    var path = DeckListsPath(organizationId, titleId, versionId);

    // WHEN
    var response = action switch
    {
      "list" => await httpClient.GetAsync(path),
      "read" => await httpClient.GetAsync($"{path}/{deckListId}"),
      "create" => await httpClient.PostAsJsonAsync(path, DeckList("Changed", (cardId, 2))),
      "update" => await httpClient.PutAsJsonAsync($"{path}/{deckListId}", DeckList("Changed", (cardId, 2))),
      _ => await httpClient.DeleteAsync($"{path}/{deckListId}")
    };

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    Assert.Equal("Original", Assert.Single(testDao.QueryDeckListsByTitleVersion(versionId)).Name);
  }

  [Fact]
  public async Task ReadOnlyVersionRejectsChanges()
  {
    // GIVEN
    var (organizationId, titleId, versionId, _, cardId) = await AddTitleVersionAndCard();
    var deckListId = await testDao.AddDeckList(versionId, "Original");
    await testDao.SetVersionReadOnly(titleId, versionId, true);

    // WHEN
    var response = await httpClient.PutAsJsonAsync(
        $"{DeckListsPath(organizationId, titleId, versionId)}/{deckListId}",
        DeckList("Changed", (cardId, 1)));

    // THEN
    Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    Assert.Equal("Original", Assert.Single(testDao.QueryDeckListsByTitleVersion(versionId)).Name);
  }

  [Fact]
  public async Task MissingDeckListReturnsNotFound()
  {
    // GIVEN
    var (organizationId, titleId, versionId, _, cardId) = await AddTitleVersionAndCard();
    var path = $"{DeckListsPath(organizationId, titleId, versionId)}/{Guid.NewGuid()}";

    // WHEN
    var response = await httpClient.PutAsJsonAsync(path, DeckList("Missing", (cardId, 1)));

    // THEN
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Theory]
  [InlineData("version")]
  [InlineData("title")]
  [InlineData("organization")]
  public async Task DeletingContainerCleansUpDeckLists(string container)
  {
    // GIVEN
    var organization = await testDao.AddOrganization("Organization");
    await testDao.AddUserToOrganization(TestAuthHandler.TestUser, organization.RowKey, organization.Name);
    var titleId = await testDao.AddTitle(organization.RowKey, "Title");
    var rootVersionId = testDao.GetInitialVersionId(titleId);
    var versionId = container == "version" ? await testDao.AddVersion(titleId, "2", rootVersionId) : rootVersionId;
    await testDao.AddDeckList(versionId, "Cleanup");

    // WHEN
    var response = await httpClient.DeleteAsync(container switch
    {
      "organization" => $"/organizations/{organization.RowKey}",
      "title" => $"/organizations/{organization.RowKey}/titles/{titleId}",
      _ => $"/organizations/{organization.RowKey}/titles/{titleId}/versions/{versionId}"
    });

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryDeckListsByTitleVersion(versionId));
  }

  private async Task<(string OrganizationId, string TitleId, string VersionId, string CardSetId, string CardId)> AddTitleVersionAndCard()
  {
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var cardSetId = await testDao.AddCardSet(versionId, "Characters");
    var cardTypeId = await testDao.AddCardType(versionId, "Hero");
    var cardId = await testDao.AddCard(versionId, cardSetId, cardTypeId, "Knight");
    return (organizationId, titleId, versionId, cardSetId, cardId);
  }

  private static DeckListDto DeckList(string name, params (string CardId, int Count)[] cards)
  {
    return new DeckListDto
    {
      Name = name,
      Cards = cards.Select(card => new DeckListCardDto { CardId = card.CardId, Count = card.Count }).ToList()
    };
  }

  private static string DeckListsPath(string organizationId, string titleId, string versionId)
  {
    return $"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/deck-lists";
  }

}
