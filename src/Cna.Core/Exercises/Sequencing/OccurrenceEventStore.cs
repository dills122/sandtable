using System.Collections.Immutable;
using Cna.Core.Campaigns;
using Cna.Core.Visibility;

namespace Cna.Core.Exercises.Sequencing;

// In-memory only; never enumerated for canonical serialization. Each entry owns precisely
// one retained event, predecessor and (where needed) its associated World or runtime state.
internal sealed record RetainedOccurrenceEvent(object? Event, ExerciseSession? Predecessor,
    CampaignWorldSnapshotV6? World = null, object? State = null);

// Initial-turn families have one catalog occurrence per session. Shared turn dispatch families
// need the chronological turn and catalog position in their retained address as well.
internal readonly record struct OccurrenceEventAddress(CheckpointKey Family, int GameTurn = 0, string? PositionId = null)
{
    internal static OccurrenceEventAddress ForKey(ExerciseSession session, CheckpointKey family, object? head = null)
    {
        if (family.Occurrence is not (CheckpointOccurrence.TurnBoundary or CheckpointOccurrence.TurnSuccessor))
            return new(family);
        if (family == CheckpointKey.TurnBoundary)
        {
            var info = CampaignGameTurn.BoundaryInfo(head ?? session.CurrentHistory[^1]);
            return new(family, info.GameTurn, info.NextPositionId);
        }
        var turn = CampaignGameTurn.CurrentGameTurn(session);
        if (family != CheckpointKey.TurnSuccessor && family != CheckpointKey.TurnSuccessorReaction)
        {
            // Runtime families span several event types. The accepted Reserve position
            // identifies the role even when Cycle Control jumps back to Movement.
            var reserve = session.CurrentHistory.FindLast(value => value is CampaignNativeSecondReserveV43)
                as CampaignNativeSecondReserveV43;
            return new(family, turn, reserve?.PositionId);
        }

        // Trigger and overlay share the suspended movement position, but keep distinct families.
        // Thus the stage lookup still finds V44 after V59 or V60 becomes the accepted head.
        var position = (head ?? session.CurrentHistory[^1]) switch
        {
            CampaignNativeSecondReserveV43 reserve when family == CheckpointKey.TurnSuccessor => reserve.PositionId,
            CampaignNativeSecondMoveV44 move when family == CheckpointKey.TurnSuccessor => move.PositionId,
            CampaignNativeSecondMovementCompletedV45 completion when family == CheckpointKey.TurnSuccessor => completion.NextPositionId,
            CampaignNativeReactionMoveV59 moved => moved.WindowAfter.ReactingPosition.SuspendedMovementPosition.PositionId,
            CampaignNativeReactionClosedV60 closed => closed.ResumePositionId,
            _ => throw new ArgumentException("Unsupported successor-turn retained head.", nameof(head)),
        };
        return new(family, turn, position);
    }
}

internal readonly record struct OccurrenceEventStore
{
    private readonly ImmutableDictionary<OccurrenceEventAddress, RetainedOccurrenceEvent>? entries;

    private OccurrenceEventStore(ImmutableDictionary<OccurrenceEventAddress, RetainedOccurrenceEvent> entries) =>
        this.entries = entries;

    internal bool ContainsFamily(CheckpointKey family) => entries?.Keys.Any(address => address.Family == family) == true;

    internal RetainedOccurrenceEvent? Find(CheckpointKey key) => Find(new OccurrenceEventAddress(key));

    internal RetainedOccurrenceEvent? Find(OccurrenceEventAddress address) => entries?.GetValueOrDefault(address);

    internal OccurrenceEventStore Set(CheckpointKey key, RetainedOccurrenceEvent entry) => Set(new OccurrenceEventAddress(key), entry);

    internal OccurrenceEventStore Set(OccurrenceEventAddress address, RetainedOccurrenceEvent entry) =>
        new((entries ?? ImmutableDictionary<OccurrenceEventAddress, RetainedOccurrenceEvent>.Empty).SetItem(address, entry));
}
