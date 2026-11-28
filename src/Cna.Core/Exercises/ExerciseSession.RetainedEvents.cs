using Cna.Core.Campaigns;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Visibility;

namespace Cna.Core.Exercises;

public sealed partial class ExerciseSession
{
    internal OccurrenceEventStore RetainedEvents { get; private set; }

    internal T? RetainedEvent<T>(CheckpointOccurrence occurrence, CheckpointMechanic mechanic) where T : class =>
        RetainedEvents.Find(new CheckpointKey(occurrence, mechanic))?.Event as T;

    internal ExerciseSession? RetainedPredecessor(CheckpointOccurrence occurrence, CheckpointMechanic mechanic) =>
        RetainedEvents.Find(new CheckpointKey(occurrence, mechanic))?.Predecessor;

    internal RetainedOccurrenceEvent? RetainedTurnEvent(CheckpointKey key) => CurrentHistory is { Count: > 0 }
        ? RetainedEvents.Find(OccurrenceEventAddress.ForTurn(key, CurrentHistory[^1], CampaignGameTurn.CurrentGameTurn(this)))
        : null;

    private ExerciseSession WithRetainedEvent(CheckpointKey key, object campaignEvent,
        CampaignContactJournal contacts, CampaignWorldSnapshotV6? world = null) =>
        WithRetainedEvent(new OccurrenceEventAddress(key), campaignEvent, contacts, world);

    private ExerciseSession WithRetainedEvent(OccurrenceEventAddress address, object campaignEvent,
        CampaignContactJournal contacts, CampaignWorldSnapshotV6? world)
    {
        var successor = (ExerciseSession)MemberwiseClone();
        successor.RetainedEvents = RetainedEvents.Set(address, new(campaignEvent, this, world));
        successor.CurrentContacts = contacts;
        successor.CurrentHistory = CurrentHistory.Add(campaignEvent);
        return successor;
    }
}
