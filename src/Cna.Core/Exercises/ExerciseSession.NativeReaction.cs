using Cna.Core.Campaigns;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Visibility;

namespace Cna.Core.Exercises;

// The Reaction state at the last accepted event: V44 trigger, V44/V59/V60 head and resulting World.
// History selects the occurrence; the exact retained address supplies its payload.
internal sealed record NativeReactionCut(object Last, CampaignNativeSecondMoveV44 Trigger, CheckpointOccurrence Slot,
    CampaignWorldSnapshotV6 World, ExerciseSession? OpenPredecessor, CampaignReactionWindow? Window)
{
    internal bool IsOpen => Window is not null;
    internal CampaignReactionWindowId WindowId => Trigger.ReactionWindow!.WindowId;
    internal string PositionId => Trigger.PositionId;
    internal long StateVersion => Last switch
    {
        CampaignNativeSecondMoveV44 move => move.StateVersion,
        CampaignNativeReactionMoveV59 moved => moved.StateVersion,
        CampaignNativeReactionClosedV60 closed => closed.StateVersion,
        _ => throw new InvalidOperationException("Unsupported Reaction cut."),
    };

    internal ExerciseCheckpoint Checkpoint(CampaignSnapshotV11 initial) => Last switch
    {
        CampaignNativeSecondMoveV44 move => new ExerciseCheckpoint(move, initial),
        CampaignNativeReactionMoveV59 moved => new ExerciseCheckpoint(moved, PositionId, initial),
        CampaignNativeReactionClosedV60 closed => new ExerciseCheckpoint(closed, initial),
        _ => throw new InvalidOperationException("Unsupported Reaction cut."),
    };
}

public sealed partial class ExerciseSession
{
    internal NativeReactionCut? NativeReaction
    {
        get
        {
            if (CurrentHistory is not { Count: > 0 }) return null;
            var last = CurrentHistory[^1];
            CampaignReactionWindowId id;
            CampaignReactionWindow? window;
            bool direct;
            switch (last)
            {
                case CampaignNativeSecondMoveV44 { ReactionWindow: { } opened }:
                    (id, window, direct) = (opened.WindowId, opened, true);
                    break;
                case CampaignNativeReactionMoveV59 moved:
                    (id, window, direct) = (moved.WindowId, moved.WindowAfter, false);
                    break;
                case CampaignNativeReactionClosedV60 closed:
                    (id, window, direct) = (closed.WindowId, closed.WindowAfter, false);
                    break;
                default:
                    return null;
            }
            var occurrence = PendingFromCursor.DeriveKey(this).Occurrence;
            var triggerAddress = occurrence == CheckpointOccurrence.TurnSuccessor
                ? OccurrenceEventAddress.ForTurn(direct ? CheckpointKey.TurnSuccessor : CheckpointKey.TurnSuccessorReaction,
                    last, CampaignGameTurn.CurrentGameTurn(this)) with
                {
                    Family = CheckpointKey.TurnSuccessor
                }
                : new OccurrenceEventAddress(new CheckpointKey(occurrence, CheckpointMechanic.Move));
            var trigger = RetainedEvents.Find(triggerAddress);
            var retained = direct ? trigger : RetainedEvents.Find(triggerAddress with
            {
                Family = new CheckpointKey(occurrence, CheckpointMechanic.NativeReaction),
            });
            if (trigger?.Event is not CampaignNativeSecondMoveV44 { ReactionWindow: { } openedWindow } move
                || openedWindow.WindowId != id || retained?.World is not { } world || !Equals(retained.Event, last))
                return null;
            return new NativeReactionCut(retained.Event!, move, occurrence, world, retained.Predecessor, window);
        }
    }

    internal ExerciseSession WithNativeReactionEvent(object campaignEvent, CampaignContactJournal contacts,
        CampaignWorldSnapshotV6? world = null)
    {
        ArgumentNullException.ThrowIfNull(campaignEvent);
        ArgumentNullException.ThrowIfNull(contacts);
        if (NativeReaction is not { IsOpen: true } cut)
            throw new InvalidOperationException("Native Reaction requires an open retained window.");
        var (windowId, prior, version, resultHash, resultWorld) = campaignEvent switch
        {
            CampaignNativeReactionMoveV59 moved => (moved.WindowId, moved.PriorStateVersion, moved.StateVersion,
                moved.ResultWorldHash, world ?? throw new ArgumentNullException(nameof(world))),
            CampaignNativeReactionClosedV60 closed => (closed.WindowId, closed.PriorStateVersion, closed.StateVersion,
                closed.ResultWorldHash, cut.World),
            _ => throw new ArgumentException("Unsupported native Reaction event.", nameof(campaignEvent)),
        };
        if (cut.WindowId != windowId || prior != CurrentContacts.AuthorityVersion
            || contacts.AuthorityVersion != version || resultHash != CampaignNativeCombatPaidWorldV22.Hash(resultWorld))
            throw new InvalidOperationException("Native Reaction event must advance its retained World and contact cut.");
        return NativeReactionSuccessor(campaignEvent, cut.Slot, resultWorld, contacts);
    }

    private ExerciseSession NativeReactionSuccessor(object campaignEvent, CheckpointOccurrence slot,
        CampaignWorldSnapshotV6 world, CampaignContactJournal contacts)
    {
        if (slot == CheckpointOccurrence.TurnSuccessor)
            return WithRetainedEvent(OccurrenceEventAddress.ForTurn(CheckpointKey.TurnSuccessorReaction,
                campaignEvent, CampaignGameTurn.CurrentGameTurn(this)), campaignEvent, contacts, world);
        var successor = WithRetainedEvent(new CheckpointKey(slot, CheckpointMechanic.NativeReaction), campaignEvent, contacts, world);
        switch (slot)
        {
            case CheckpointOccurrence.Second: break;
            case CheckpointOccurrence.StageEntry: break;
            case CheckpointOccurrence.StageEntrySecond: break;
            case CheckpointOccurrence.ThirdStage: break;
            case CheckpointOccurrence.ThirdStageSecond: break;
            default: throw new InvalidOperationException("Unsupported Reaction slot.");
        }
        return successor;
    }
}
