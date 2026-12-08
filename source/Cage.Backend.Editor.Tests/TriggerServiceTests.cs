using Cage.Backend.Editor.Trigger;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cage.Backend.Editor.Tests;

public class TriggerServiceTests : EndpointTest, IClassFixture<WebApplicationFactory<Program>>
{
  public TriggerServiceTests(WebApplicationFactory<Program> factory) : base(factory) { }

  [Fact]
  public async Task GenericOwnerCreatePreservesEmptyChild()
  {
    // GIVEN
    var (_, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var child = await testDao.AddVersion(titleId, "Child", parent);
    var service = new TriggerService(NullLogger.Instance);
    var trigger = new TriggerDto { EventName = "MatchInitializationEvent" };

    // WHEN
    await service.Create(titleId, parent, "Card", "card/1", trigger);

    // THEN
    Assert.Single(await service.Read(titleId, parent, "Card", "card/1"));
    Assert.Empty(await service.Read(titleId, child, "Card", "card/1"));
    Assert.Empty(await service.Read(titleId, parent, "GameLevel", "card/1"));
  }

  [Fact]
  public async Task ChildCreatePreservesGrandchildCollection()
  {
    // GIVEN
    var (_, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var service = new TriggerService(NullLogger.Instance);
    var original = new TriggerDto { EventName = "MatchInitializationEvent" };
    await service.Create(titleId, parent, "GameLevel", "level", original);
    var child = await testDao.AddVersion(titleId, "Child", parent);
    var grandchild = await testDao.AddVersion(titleId, "Grandchild", child);

    // WHEN
    await service.Create(titleId, child, "GameLevel", "level", new TriggerDto { EventName = "MatchInitializationEvent" });

    // THEN
    Assert.Equal("MatchInitializationEvent", Assert.Single(await service.Read(titleId, grandchild, "GameLevel", "level")).EventName);
  }

  [Fact]
  public async Task TombstoneManifestSuppressesInheritedTriggers()
  {
    // GIVEN
    var (_, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var child = await testDao.AddVersion(titleId, "Child", parent);
    await testDao.AddTriggerSnapshot(parent, "Card", "card", new() { new() { EventName = "Event" } });
    await testDao.AddTriggerSnapshot(child, "Card", "card", new());
    await testDao.TombstoneTriggerSnapshot(child);
    var service = new TriggerService(NullLogger.Instance);

    // WHEN
    var result = await service.Read(titleId, child, "Card", "card");

    // THEN
    Assert.Empty(result);
  }
}
