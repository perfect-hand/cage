using System.Text.Json;

namespace Cage.Backend.Editor.Trigger;

public class TriggerMapper
{
  public TriggerEntity ToEntity(TriggerDto trigger, string versionId, string ownerType, string ownerId, string triggerId) =>
      new()
      {
        PartitionKey = versionId,
        RowKey = TriggerDao.TriggerRowKey(ownerType, ownerId, triggerId),
        Name = trigger.EventName,
        OwnerType = ownerType,
        OwnerId = ownerId,
        TriggerId = triggerId,
        DefinitionJson = JsonSerializer.Serialize(new TriggerDto
        {
          EventName = trigger.EventName,
          Conditions = trigger.Conditions,
          Actions = trigger.Actions
        })
      };

  public TriggerDto ToDto(TriggerEntity entity)
  {
    var trigger = JsonSerializer.Deserialize<TriggerDto>(entity.DefinitionJson!)!;
    trigger.Id = entity.TriggerId;
    trigger.Revision = entity.ETag.ToString();
    return trigger;
  }
}
