using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Cage.Backend.Editor.GameMode;
using Cage.Backend.Editor.Trigger;
using Cage.Simulation.Events;
using Cage.Simulation.Expressions;
using Cage.Simulation.Functions;
using Cage.Simulation.Mutations;
using Cage.Simulation.Types;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Cage.Backend.Editor.Tests;

public class TriggerEndpointTests : EndpointTest, IClassFixture<WebApplicationFactory<Program>>
{
  public TriggerEndpointTests(WebApplicationFactory<Program> factory) : base(factory)
  {
  }

  [Fact]
  public async Task ReadsTriggersForGameMode()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggers(versionId, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);

    // WHEN
    var response = await httpClient.GetAsync(TriggersPath(organizationId, titleId, versionId, gameModeId));

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var triggers = (await response.Content.ReadFromJsonAsync<List<TriggerDto>>())!;
    Assert.NotNull(Assert.Single(triggers).Id);
  }

  [Fact]
  public async Task ReadsLegacyTriggerNameFromStoredEventName()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic", [NewTrigger()]);

    // WHEN
    var response = await httpClient.GetAsync(TriggersPath(organizationId, titleId, versionId, gameModeId));

    // THEN
    var triggers = (await response.Content.ReadFromJsonAsync<List<TriggerDto>>())!;
    Assert.Equal("MatchInitializationEvent", Assert.Single(triggers).Name);
  }

  [Fact]
  public async Task CreatesTriggerWithName()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    var trigger = NewTrigger();
    trigger.Name = "Start of match";

    // WHEN
    var response = await CreateTrigger(organizationId, titleId, versionId, gameModeId, trigger);

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    Assert.Equal(trigger.Name, (await response.Content.ReadFromJsonAsync<TriggerDto>())!.Name);
    Assert.Equal(trigger.Name, Assert.Single(testDao.QueryTriggers(versionId)).Name);
  }

  [Fact]
  public async Task FailsToCreateTriggerWithOversizedName()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    var trigger = NewTrigger();
    trigger.Name = new string('a', TriggerService.MaximumTriggerNameLength + 1);

    // WHEN
    var response = await CreateTrigger(organizationId, titleId, versionId, gameModeId, trigger);

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Empty(testDao.QueryTriggers(versionId));
  }

  [Fact]
  public async Task FailsToReadTriggersWithoutAuthentication()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");

    // WHEN
    var response = await unauthorizedHttpClient.GetAsync(TriggersPath(organizationId, titleId, versionId, gameModeId));

    // THEN
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
  }

  [Fact]
  public async Task FailsToReadTriggersFromForeignOrganization()
  {
    // GIVEN
    var organizationId = Guid.NewGuid().ToString();
    var titleId = await testDao.AddTitle(organizationId, "Title");
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");

    // WHEN
    var response = await httpClient.GetAsync(TriggersPath(organizationId, titleId, versionId, gameModeId));

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
  }

  [Fact]
  public async Task CreatesTrigger()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    var trigger = NewTrigger();

    // WHEN
    var response = await CreateTrigger(organizationId, titleId, versionId, gameModeId, trigger);

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var created = (await response.Content.ReadFromJsonAsync<TriggerDto>())!;
    Assert.NotNull(created.Id);
    Assert.Equal(trigger.EventName, created.EventName);
    Assert.Equal($"{TriggersPath(organizationId, titleId, versionId, gameModeId)}/{created.Id}",
        response.Headers.Location?.OriginalString);
    var stored = Assert.Single(testDao.QueryTriggers(versionId));
    Assert.Equal(created.Id, stored.RowKey);
    Assert.Equal(gameModeId, stored.OwnerId);
  }

  [Fact]
  public async Task FailsToCreateTriggerWithoutAuthentication()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");

    // WHEN
    var response = await unauthorizedHttpClient.PostAsJsonAsync(
        TriggersPath(organizationId, titleId, versionId, gameModeId), NewTrigger());

    // THEN
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    Assert.Empty(testDao.QueryTriggers(versionId));
  }

  [Fact]
  public async Task FailsToCreateTriggerInForeignOrganization()
  {
    // GIVEN
    var organizationId = Guid.NewGuid().ToString();
    var titleId = await testDao.AddTitle(organizationId, "Title");
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");

    // WHEN
    var response = await CreateTrigger(organizationId, titleId, versionId, gameModeId, NewTrigger());

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    Assert.Empty(testDao.QueryTriggers(versionId));
  }

  [Fact]
  public async Task FailsToCreateTriggerForMissingGameMode()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);

    // WHEN
    var response = await CreateTrigger(organizationId, titleId, versionId, Guid.NewGuid().ToString(), NewTrigger());

    // THEN
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    Assert.Empty(testDao.QueryTriggers(versionId));
  }

  [Fact]
  public async Task CreatesTriggerWithNestedExpressionsAndMutations()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    var trigger = NewTrigger();
    trigger.Conditions.Add(new ExpressionCondition
    {
      Left = new LiteralExpression(new TypedValue(1)),
      Operator = ComparisonOperator.Equal,
      Right = new LiteralExpression(new TypedValue(1))
    });
    trigger.Actions.Add(new RepeatMutation
    {
      Times = new FunctionExpression(new AddFunction(
          new LiteralExpression(new TypedValue(1)),
          new LiteralExpression(new TypedValue(1)))),
      Mutations = [new CompositeMutation()]
    });

    // WHEN
    var response = await CreateTrigger(organizationId, titleId, versionId, gameModeId, trigger);

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    var created = (await response.Content.ReadFromJsonAsync<TriggerDto>())!;
    Assert.IsType<RepeatMutation>(Assert.Single(created.Actions));
    var expression = Assert.IsType<FunctionExpression>(Assert.IsType<RepeatMutation>(created.Actions[0]).Times);
    Assert.IsType<AddFunction>(expression.Function);
  }

  [Fact]
  public async Task FailsToCreateOversizedTrigger()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    var trigger = NewTrigger();
    trigger.Conditions.Add(new ExpressionCondition
    {
      Left = new LiteralExpression(new TypedValue(new string('a', TriggerService.MaximumTriggerJsonPropertySize / 2))),
      Operator = ComparisonOperator.Equal,
      Right = new LiteralExpression(new TypedValue("b"))
    });

    // WHEN
    var response = await CreateTrigger(organizationId, titleId, versionId, gameModeId, trigger);

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Empty(testDao.QueryTriggers(versionId));
  }

  [Fact]
  public async Task UpdatesTrigger()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggers(versionId, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);
    var triggerId = Assert.Single(testDao.QueryTriggers(versionId)).RowKey;
    var update = NewTrigger("IntegerAttributeChangedEvent");

    // WHEN
    var response = await UpdateTrigger(organizationId, titleId, versionId, gameModeId, triggerId, update);

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var updated = (await response.Content.ReadFromJsonAsync<TriggerDto>())!;
    Assert.Equal(triggerId, updated.Id);
    Assert.Equal(update.EventName, updated.EventName);
    Assert.Equal(update.EventName, Assert.Single(testDao.QueryTriggers(versionId)).Name);
  }

  [Fact]
  public async Task UpdatesTriggerName()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic", [NewTrigger()]);
    var triggerId = Assert.Single(testDao.QueryTriggers(versionId)).RowKey;
    var update = NewTrigger();
    update.Name = "Renamed";

    // WHEN
    var response = await UpdateTrigger(organizationId, titleId, versionId, gameModeId, triggerId, update);

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    Assert.Equal(update.Name, (await response.Content.ReadFromJsonAsync<TriggerDto>())!.Name);
    Assert.Equal(update.Name, Assert.Single(testDao.QueryTriggers(versionId)).Name);
  }

  [Fact]
  public async Task FailsToUpdateTriggerWithOversizedName()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic", [NewTrigger()]);
    var triggerId = Assert.Single(testDao.QueryTriggers(versionId)).RowKey;
    var update = NewTrigger();
    update.Name = new string('a', TriggerService.MaximumTriggerNameLength + 1);

    // WHEN
    var response = await UpdateTrigger(organizationId, titleId, versionId, gameModeId, triggerId, update);

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Equal("MatchInitializationEvent", Assert.Single(testDao.QueryTriggers(versionId)).Name);
  }

  [Fact]
  public async Task FailsToUpdateMissingTrigger()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");

    // WHEN
    var response = await UpdateTrigger(organizationId, titleId, versionId, gameModeId, Guid.NewGuid().ToString(), NewTrigger());

    // THEN
    Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
  }

  [Fact]
  public async Task FailsToUpdateTriggerWithInvalidDefinition()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggers(versionId, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);
    var triggerId = Assert.Single(testDao.QueryTriggers(versionId)).RowKey;

    // WHEN
    var response = await UpdateTrigger(organizationId, titleId, versionId, gameModeId, triggerId, NewTrigger("UnknownEvent"));

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Equal("MatchInitializationEvent", Assert.Single(ReadStoredTriggers(versionId)).EventName);
  }

  [Fact]
  public async Task FailsToUpdateTriggerWithOversizedDefinition()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggers(versionId, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);
    var triggerId = Assert.Single(testDao.QueryTriggers(versionId)).RowKey;
    var oversized = NewTrigger();
    oversized.Conditions.Add(new ExpressionCondition
    {
      Left = new LiteralExpression(new TypedValue(new string('a', TriggerService.MaximumTriggerJsonPropertySize / 2))),
      Operator = ComparisonOperator.Equal,
      Right = new LiteralExpression(new TypedValue("b"))
    });

    // WHEN
    var response = await UpdateTrigger(organizationId, titleId, versionId, gameModeId, triggerId, oversized);

    // THEN
    Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    Assert.Equal("MatchInitializationEvent", Assert.Single(ReadStoredTriggers(versionId)).EventName);
  }

  [Fact]
  public async Task FailsToUpdateTriggerWithoutAuthentication()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggers(versionId, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);
    var triggerId = Assert.Single(testDao.QueryTriggers(versionId)).RowKey;

    // WHEN
    var response = await unauthorizedHttpClient.PutAsJsonAsync(
        $"{TriggersPath(organizationId, titleId, versionId, gameModeId)}/{triggerId}", NewTrigger("IntegerAttributeChangedEvent"));

    // THEN
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    Assert.Equal("MatchInitializationEvent", Assert.Single(ReadStoredTriggers(versionId)).EventName);
  }

  [Fact]
  public async Task FailsToUpdateTriggerInForeignOrganization()
  {
    // GIVEN
    var organizationId = Guid.NewGuid().ToString();
    var titleId = await testDao.AddTitle(organizationId, "Title");
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggers(versionId, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);
    var triggerId = Assert.Single(testDao.QueryTriggers(versionId)).RowKey;

    // WHEN
    var response = await UpdateTrigger(organizationId, titleId, versionId, gameModeId, triggerId, NewTrigger("IntegerAttributeChangedEvent"));

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    Assert.Equal("MatchInitializationEvent", Assert.Single(ReadStoredTriggers(versionId)).EventName);
  }

  [Fact]
  public async Task DeletesTriggerWithoutDeletingOtherTriggers()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggers(versionId, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger(), NewTrigger()]);
    var triggerIds = testDao.QueryTriggers(versionId).Select(entity => entity.RowKey).OrderBy(id => id).ToList();

    // WHEN
    var response = await httpClient.DeleteAsync($"{TriggersPath(organizationId, titleId, versionId, gameModeId)}/{triggerIds[0]}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    var remaining = testDao.QueryTriggers(versionId).Where(entity => !entity.IsDeleted).ToList();
    Assert.Equal(triggerIds[1], Assert.Single(remaining).RowKey);
  }

  [Fact]
  public async Task DeletingMissingTriggerIsSuccessful()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");

    // WHEN
    var response = await httpClient.DeleteAsync(
        $"{TriggersPath(organizationId, titleId, versionId, gameModeId)}/{Guid.NewGuid()}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
  }

  [Fact]
  public async Task FailsToDeleteTriggerWithoutAuthentication()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggers(versionId, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);
    var triggerId = Assert.Single(testDao.QueryTriggers(versionId)).RowKey;

    // WHEN
    var response = await unauthorizedHttpClient.DeleteAsync(
        $"{TriggersPath(organizationId, titleId, versionId, gameModeId)}/{triggerId}");

    // THEN
    Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    Assert.Single(ReadStoredTriggers(versionId));
  }

  [Fact]
  public async Task FailsToDeleteTriggerInForeignOrganization()
  {
    // GIVEN
    var organizationId = Guid.NewGuid().ToString();
    var titleId = await testDao.AddTitle(organizationId, "Title");
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggers(versionId, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);
    var triggerId = Assert.Single(testDao.QueryTriggers(versionId)).RowKey;

    // WHEN
    var response = await httpClient.DeleteAsync(
        $"{TriggersPath(organizationId, titleId, versionId, gameModeId)}/{triggerId}");

    // THEN
    Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    Assert.Single(ReadStoredTriggers(versionId));
  }

  [Fact]
  public async Task ParentTriggerCreatePreservesChildSnapshot()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(parent, "Classic");
    var child = await testDao.AddVersion(titleId, "Child", parent);

    // WHEN
    var response = await CreateTrigger(organizationId, titleId, parent, gameModeId, NewTrigger());

    // THEN
    Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    Assert.True(Assert.Single(testDao.QueryTriggers(child)).IsDeleted);
  }

  [Fact]
  public async Task ParentTriggerUpdatePreservesChildDefinition()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(parent, "Classic");
    await testDao.AddTriggers(parent, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);
    var triggerId = Assert.Single(testDao.QueryTriggers(parent)).RowKey;
    var child = await testDao.AddVersion(titleId, "Child", parent);

    // WHEN
    var response = await UpdateTrigger(organizationId, titleId, parent, gameModeId, triggerId, NewTrigger("IntegerAttributeChangedEvent"));

    // THEN
    Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    var childTrigger = Assert.Single(testDao.QueryTriggers(child));
    Assert.False(childTrigger.IsDeleted);
    Assert.Equal("MatchInitializationEvent",
        JsonSerializer.Deserialize<TriggerDto>(childTrigger.DefinitionJson!)!.EventName);
  }

  [Fact]
  public async Task ParentTriggerDeletePreservesChildDefinition()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(parent, "Classic");
    await testDao.AddTriggers(parent, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);
    var triggerId = Assert.Single(testDao.QueryTriggers(parent)).RowKey;
    var child = await testDao.AddVersion(titleId, "Child", parent);

    // WHEN
    var response = await httpClient.DeleteAsync($"{TriggersPath(organizationId, titleId, parent, gameModeId)}/{triggerId}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    var childTrigger = Assert.Single(testDao.QueryTriggers(child));
    Assert.False(childTrigger.IsDeleted);
    Assert.Equal("MatchInitializationEvent",
        JsonSerializer.Deserialize<TriggerDto>(childTrigger.DefinitionJson!)!.EventName);
  }

  [Fact]
  public async Task FailsToCreateTriggerInReadOnlyVersion()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var versionId = await testDao.AddVersion(titleId, "ReadOnly", parent, isReadOnly: true);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");

    // WHEN
    var response = await CreateTrigger(organizationId, titleId, versionId, gameModeId, NewTrigger());

    // THEN
    Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    Assert.Empty(testDao.QueryTriggers(versionId));
  }

  [Fact]
  public async Task ChildTriggerDeleteHidesInheritedDefinition()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(parent, "Classic");
    await testDao.AddTriggers(parent, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);
    var child = await testDao.AddVersion(titleId, "Child", parent);
    var inherited = Assert.Single(testDao.QueryTriggers(parent));

    // WHEN
    var response = await httpClient.DeleteAsync($"{TriggersPath(organizationId, titleId, child, gameModeId)}/{inherited.RowKey}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.True(Assert.Single(testDao.QueryTriggers(child)).IsDeleted);
    Assert.False(Assert.Single(testDao.QueryTriggers(parent)).IsDeleted);
  }

  [Fact]
  public async Task DeletingGameModeDeletesItsTriggers()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic", [NewTrigger()]);

    // WHEN
    var response = await httpClient.DeleteAsync($"{GameModesPath(organizationId, titleId, versionId)}/{gameModeId}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryTriggers(versionId));
  }

  [Fact]
  public async Task DeletingTitleVersionDeletesItsTriggers()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var versionId = await testDao.AddVersion(titleId, "Child", parent);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggers(versionId, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);

    // WHEN
    var response = await httpClient.DeleteAsync($"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryTriggers(versionId));
  }

  [Fact]
  public async Task DeletingTitleDeletesItsTriggers()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggers(versionId, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);

    // WHEN
    var response = await httpClient.DeleteAsync($"/organizations/{organizationId}/titles/{titleId}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryTriggers(versionId));
  }

  [Fact]
  public async Task DeletingOrganizationDeletesItsTriggers()
  {
    // GIVEN
    var organization = await testDao.AddOrganization("Organization");
    await testDao.AddUserToOrganization(TestAuthHandler.TestUser, organization.RowKey, organization.Name);
    var titleId = await testDao.AddTitle(organization.RowKey, "Title");
    var versionId = testDao.GetInitialVersionId(titleId);
    var gameModeId = await testDao.AddGameMode(versionId, "Classic");
    await testDao.AddTriggers(versionId, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);

    // WHEN
    var response = await httpClient.DeleteAsync($"/organizations/{organization.RowKey}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryTriggers(versionId));
  }

  [Fact]
  public async Task PruningDeletedAncestorDeletesItsTriggers()
  {
    // GIVEN
    var (organizationId, titleId) = await testDao.AddTitleToOwnOrganization();
    var root = testDao.GetInitialVersionId(titleId);
    var deletedParent = await testDao.AddVersion(titleId, "Deleted", root, isDeleted: true);
    var child = await testDao.AddVersion(titleId, "Child", deletedParent);
    var gameModeId = await testDao.AddGameMode(deletedParent, "Classic");
    await testDao.AddTriggers(deletedParent, GameModeService.TriggerOwnerType, gameModeId, [NewTrigger()]);

    // WHEN
    var response = await httpClient.DeleteAsync($"/organizations/{organizationId}/titles/{titleId}/versions/{child}");

    // THEN
    Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    Assert.Empty(testDao.QueryTriggers(deletedParent));
  }

  private Task<HttpResponseMessage> CreateTrigger(
      string organizationId, string titleId, string versionId, string gameModeId, TriggerDto trigger) =>
      httpClient.PostAsJsonAsync(TriggersPath(organizationId, titleId, versionId, gameModeId), trigger);

  private Task<HttpResponseMessage> UpdateTrigger(
      string organizationId, string titleId, string versionId, string gameModeId, string triggerId, TriggerDto trigger) =>
      httpClient.PutAsJsonAsync($"{TriggersPath(organizationId, titleId, versionId, gameModeId)}/{triggerId}", trigger);

  private static TriggerDto NewTrigger(string eventName = "MatchInitializationEvent") =>
      new() { EventName = eventName, Conditions = new(), Actions = new() };

  private static string TriggersPath(string organizationId, string titleId, string versionId, string gameModeId) =>
      $"{GameModesPath(organizationId, titleId, versionId)}/{gameModeId}/triggers";

  private static string GameModesPath(string organizationId, string titleId, string versionId) =>
      $"/organizations/{organizationId}/titles/{titleId}/versions/{versionId}/game-modes";

  private List<TriggerDto> ReadStoredTriggers(string versionId) =>
      testDao.QueryTriggers(versionId)
          .Where(entity => !entity.IsDeleted)
          .Select(entity => JsonSerializer.Deserialize<TriggerDto>(entity.DefinitionJson!)!)
          .ToList();
}
