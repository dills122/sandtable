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
    internal static OccurrenceEventAddress ForTurn(CheckpointKey family, object campaignEvent, int gameTurn)
    {
        if (family == CheckpointKey.TurnBoundary)
        {
            var info = CampaignGameTurn.BoundaryInfo(campaignEvent);
            return new(family, info.GameTurn, info.NextPositionId);
        }
        if (family == CheckpointKey.TurnSuccessorBreakdown && campaignEvent is CampaignNativeSecondBreakdownV46)
            return new(family, gameTurn);
        if (family == CheckpointKey.TurnSuccessorReaction)
        {
            var reactionPosition = campaignEvent switch
            {
                CampaignNativeReactionMoveV59 moved => moved.WindowAfter.ReactingPosition.SuspendedMovementPosition.PositionId,
                CampaignNativeReactionClosedV60 closed => closed.ResumePositionId,
                _ => throw new ArgumentException("Unsupported successor-turn Reaction event.", nameof(campaignEvent)),
            };
            return new(family, gameTurn, reactionPosition);
        }
        if (family != CheckpointKey.TurnSuccessor)
            throw new ArgumentException("Unsupported turn occurrence.", nameof(family));
        var position = campaignEvent switch
        {
            CampaignNativeSecondReserveV43 reserve => reserve.PositionId,
            CampaignNativeSecondMoveV44 move => move.PositionId,
            CampaignNativeSecondMovementCompletedV45 completion => completion.NextPositionId,
            _ => throw new ArgumentException("Unsupported successor-turn event.", nameof(campaignEvent)),
        };
        // V44 and V45 can share a catalog position, but represent different retained mechanics.
        return new(family, gameTurn, position);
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
