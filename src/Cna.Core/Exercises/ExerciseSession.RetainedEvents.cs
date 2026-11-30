using Cna.Core.Campaigns;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Visibility;

namespace Cna.Core.Exercises;

public sealed partial class ExerciseSession
{
    internal OccurrenceEventStore RetainedEvents { get; private set; }

    // The accepted cursor selects the key; retained entries supply only its predecessor.
    // Legacy has no compatibility pending value. A missing entry is not a legacy fallback.
    internal CheckpointBinding? PendingCheckpoint => BindPendingCheckpoint(includeReaction: true);
    internal CheckpointBinding? StageCheckpoint => BindPendingCheckpoint(includeReaction: false);

    private CheckpointBinding? BindPendingCheckpoint(bool includeReaction)
    {
        var key = PendingFromCursor.DeriveKey(this, includeReaction);
        return key == CheckpointKey.Legacy ? null : new(key, PredecessorFor(key));
    }

    // The visible key remains the current cursor key. The replay predecessor belongs to
    // the actual accepted head, which differs at the opening and final closure of Reaction.
    internal CheckpointBinding? ReconstructionCheckpoint
    {
        get
        {
            var key = PendingFromCursor.DeriveKey(this);
            return key == CheckpointKey.Legacy ? null : new(key, PredecessorFor(CheckpointDispatch.PayloadKey(this, key)));
        }
    }

    private ExerciseSession? PredecessorFor(CheckpointKey key) => key.Mechanic switch
    {
        CheckpointMechanic.TurnBoundary or CheckpointMechanic.TurnSuccessor => RetainedTurnEvent(key)?.Predecessor,
        CheckpointMechanic.NativeReaction => NativeReaction?.OpenPredecessor,
        _ => RetainedPredecessor(key.Occurrence, key.Mechanic),
    };

    private OccurrenceEventAddress RetainedRoleAddress(CheckpointKey key) => key.Occurrence == CheckpointOccurrence.TurnSuccessor
        ? new(key, CampaignGameTurn.CurrentGameTurn(this)) : new(key);

    internal RetainedOccurrenceEvent? RetainedRoleEntry(CheckpointKey key) => RetainedEvents.Find(RetainedRoleAddress(key));

    internal T? RetainedEvent<T>(CheckpointOccurrence occurrence, CheckpointMechanic mechanic) where T : class =>
        RetainedEvents.Find(RetainedRoleAddress(new CheckpointKey(occurrence, mechanic)))?.Event as T;

    internal T? RetainedState<T>(CheckpointOccurrence occurrence, CheckpointMechanic mechanic) where T : class =>
        RetainedEvents.Find(RetainedRoleAddress(new CheckpointKey(occurrence, mechanic)))?.State as T;

    internal CampaignWorldSnapshotV6? RetainedWorld(CheckpointOccurrence occurrence, CheckpointMechanic mechanic)
    {
        var retained = RetainedEvents.Find(RetainedRoleAddress(new CheckpointKey(occurrence, mechanic)));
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
        RetainedEvents.Find(RetainedRoleAddress(new CheckpointKey(occurrence, mechanic)))?.Predecessor;

    internal RetainedOccurrenceEvent? RetainedTurnEvent(CheckpointKey key)
    {
        if (CurrentHistory is not { Count: > 0 }) return null;
        var head = CurrentHistory[^1];
        var turn = CampaignGameTurn.CurrentGameTurn(this);
        // The stage binding remains the triggering event while the overlay advances.
        if (key == CheckpointKey.TurnSuccessor && head is CampaignNativeReactionMoveV59 or CampaignNativeReactionClosedV60)
            return RetainedEvents.Find(OccurrenceEventAddress.ForTurn(CheckpointKey.TurnSuccessorReaction, head, turn)
                with
            {
                Family = CheckpointKey.TurnSuccessor
            });
        return RetainedEvents.Find(OccurrenceEventAddress.ForTurn(key, head, turn));
    }

    private ExerciseSession WithRetainedEvent(CheckpointKey key, object campaignEvent,
        CampaignContactJournal contacts, CampaignWorldSnapshotV6? world = null, object? state = null) =>
        WithRetainedEvent(RetainedRoleAddress(key), campaignEvent, contacts, world, state);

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
