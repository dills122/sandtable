using Cna.Core.Actions;
using Cna.Core.Legality;

namespace Cna.Core.Campaigns;

internal sealed partial record CampaignNativeReactionClosedV60
{
    // #726 L2: the close kind and participant come from the admitted option of the Reaction decision
    // cut, which applies the close-reason rule once for the offer, the submission and replay.
    internal static CampaignNativeReactionClosedV60 Create(
        AdmittedOption<CampaignNativeReactionDecisionCut, CampaignNativeReactionChoice> admitted)
    {
        ArgumentNullException.ThrowIfNull(admitted);
        if (admitted.Choice is not CampaignNativeReactionChoice.Close(var closeKind, var opportunityId))
            throw new InvalidOperationException("Native Reaction closure requires an admitted close option.");
        var cut = admitted.Cut.Bound;
        var window = cut.Window;
        CampaignReactionWindow? after = null;
        if (closeKind == CampaignNativeReactionCloseKind.ParticipantCompleted)
        {
            var completed = CampaignBreakdownLifecycleFactory.CompleteParticipant(window, opportunityId!);
            if (completed.ResolvedOpportunityIds.Count != completed.FrozenOpportunities.Count) after = completed;
        }
        return new(CurrentContractVersion, cut.CampaignId, cut.Version, cut.PriorEventHash,
            window.ReactingPosition.SuspendedMovementPosition.GameTurn, window.WindowId, window.ReactingSide,
            cut.WorldHash, cut.WorldHash, closeKind, opportunityId,
            window.ReactingPosition.SuspendedMovementPosition.PositionId, after);
    }

    internal CampaignWorldSnapshotV6 Replay(object predecessor, CampaignWorldSnapshotV6 world, CampaignContentContext context,
        int gameTurn, string rulesetHash, CampaignOperationStageWeather weather)
    {
        var cut = CampaignNativeReactionCut.Bind(predecessor, world, context, gameTurn, rulesetHash, weather, WindowId);
        var expected = Create(CampaignNativeReactionDecisionCut.RequireRecordedClose(cut, CloseKind, OpportunityId));
        if (this != expected) throw new InvalidOperationException("Native Reaction closure does not match replayed authority.");
        return world;
    }
}
