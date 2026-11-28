using Cna.Core.Campaigns;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Visibility;

namespace Cna.Core.Exercises;

public sealed partial class ExerciseSession
{
    internal OccurrenceEventStore RetainedEvents { get; private set; }

    internal T? RetainedEvent<T>(CheckpointOccurrence occurrence, CheckpointMechanic mechanic) where T : class =>
        RetainedEvents.Find(new CheckpointKey(occurrence, mechanic))?.Event as T;

    internal T? RetainedState<T>(CheckpointOccurrence occurrence, CheckpointMechanic mechanic) where T : class =>
        RetainedEvents.Find(new CheckpointKey(occurrence, mechanic))?.State as T;

    internal CampaignWorldSnapshotV6? RetainedWorld(CheckpointOccurrence occurrence, CheckpointMechanic mechanic)
    {
        var retained = RetainedEvents.Find(new CheckpointKey(occurrence, mechanic));
        if (mechanic == CheckpointMechanic.Move && retained?.Predecessor is { } movePredecessor)
        {
            var reaction = RetainedEvents.Find(new CheckpointKey(occurrence, CheckpointMechanic.NativeReaction));
            // Preserve the opening entry's own World. A later accepted update of this
            // occurrence owns the current World until another Move replaces the opening.
            if (reaction?.Predecessor is { } reactionPredecessor
                && reactionPredecessor.CurrentHistory.Count > movePredecessor.CurrentHistory.Count)
                return reaction.World;
        }
        return retained?.World;
    }

    internal ExerciseSession? RetainedPredecessor(CheckpointOccurrence occurrence, CheckpointMechanic mechanic) =>
        RetainedEvents.Find(new CheckpointKey(occurrence, mechanic))?.Predecessor;

    internal RetainedOccurrenceEvent? RetainedTurnEvent(CheckpointKey key) => CurrentHistory is { Count: > 0 }
        ? RetainedEvents.Find(OccurrenceEventAddress.ForTurn(key, CurrentHistory[^1], CampaignGameTurn.CurrentGameTurn(this)))
        : null;

    private ExerciseSession WithRetainedEvent(CheckpointKey key, object campaignEvent,
        CampaignContactJournal contacts, CampaignWorldSnapshotV6? world = null, object? state = null) =>
        WithRetainedEvent(new OccurrenceEventAddress(key), campaignEvent, contacts, world, state);

    private ExerciseSession WithRetainedEvent(OccurrenceEventAddress address, object campaignEvent,
        CampaignContactJournal contacts, CampaignWorldSnapshotV6? world, object? state = null)
    {
        var successor = (ExerciseSession)MemberwiseClone();
        successor.RetainedEvents = RetainedEvents.Set(address, new(campaignEvent, this, world, state));
        successor.CurrentContacts = contacts;
        successor.CurrentHistory = CurrentHistory.Add(campaignEvent);
        return successor;
    }
}
