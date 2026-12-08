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
  public async Task ParentUpdatePreservesChildTriggerDefinition()
  {
    // GIVEN
    var (_, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var service = new TriggerService(NullLogger.Instance);
    var created = await service.Create(titleId, parent, "GameLevel", "level",
        new TriggerDto { EventName = "MatchInitializationEvent" });
    var child = await testDao.AddVersion(titleId, "Child", parent);
    var updated = new TriggerDto { EventName = "IntegerAttributeChangedEvent" };

    // WHEN
    await service.Update(titleId, parent, "GameLevel", "level", created.Id!, created.Revision!, updated);

    // THEN
    Assert.Equal("MatchInitializationEvent", Assert.Single(await service.Read(titleId, child, "GameLevel", "level")).EventName);
    Assert.Equal("IntegerAttributeChangedEvent", Assert.Single(await service.Read(titleId, parent, "GameLevel", "level")).EventName);
  }

  [Fact]
  public async Task ParentDeletePreservesChildTriggerDefinition()
  {
    // GIVEN
    var (_, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var service = new TriggerService(NullLogger.Instance);
    var created = await service.Create(titleId, parent, "GameLevel", "level",
        new TriggerDto { EventName = "MatchInitializationEvent" });
    var child = await testDao.AddVersion(titleId, "Child", parent);

    // WHEN
    await service.Delete(titleId, parent, "GameLevel", "level", created.Id!, created.Revision!);

    // THEN
    Assert.Empty(await service.Read(titleId, parent, "GameLevel", "level"));
    Assert.Equal("MatchInitializationEvent", Assert.Single(await service.Read(titleId, child, "GameLevel", "level")).EventName);
  }

  [Fact]
  public async Task PerTriggerTombstoneSuppressesInheritedTrigger()
  {
    // GIVEN
    var (_, titleId) = await testDao.AddTitleToOwnOrganization();
    var parent = testDao.GetInitialVersionId(titleId);
    var child = await testDao.AddVersion(titleId, "Child", parent);
    await testDao.AddTriggers(parent, "Card", "card", new() { new() { EventName = "MatchInitializationEvent" } });
    var service = new TriggerService(NullLogger.Instance);
    var inherited = Assert.Single(await service.Read(titleId, child, "Card", "card"));

    // WHEN
    await service.Delete(titleId, child, "Card", "card", inherited.Id!, inherited.Revision!);

    // THEN
    Assert.Empty(await service.Read(titleId, child, "Card", "card"));
    Assert.Single(await service.Read(titleId, parent, "Card", "card"));
  }
}
