using Cna.Core.Actions;
using Cna.Core.Legality;

namespace Cna.Core.Campaigns;

internal sealed partial record CampaignNativeReactionMoveV59
{
    // #726 L2: the factory takes the admitted option of the Reaction decision cut. It has no
    // parameter through which a destination outside the offered options can arrive.
    internal static (CampaignNativeReactionMoveV59 Event, CampaignWorldSnapshotV6 World) Create(
        AdmittedOption<CampaignNativeReactionDecisionCut, CampaignNativeReactionChoice> admitted)
    {
        ArgumentNullException.ThrowIfNull(admitted);
        if (admitted.Choice is not CampaignNativeReactionChoice.Move(var opportunity, var option))
            throw new InvalidOperationException("Native Reaction move requires an admitted move option.");
        var cut = admitted.Cut.Bound;
        var window = cut.Window;
        var opportunityId = opportunity.OpportunityId;
        var elementId = opportunity.ReactingRepresentation.BoundElementIds.Single();
        var (projected, cost, _) = cut.ProjectMove(opportunity, option);
        // State integrity, not legality: a source-legal move from a valid World must leave a valid World.
        if (!CampaignWorldV6Validator.IsValid(projected, cut.Artifact, cut.Scenario))
            throw new InvalidOperationException("Native Reaction move would leave invalid World authority.");
        var after = CampaignReactingElementMovedV2Factory.ActivateParticipant(window, opportunityId);
        return (new(CurrentContractVersion, cut.CampaignId, cut.Version, cut.PriorEventHash,
            window.ReactingPosition.SuspendedMovementPosition.GameTurn, window.WindowId, window.ReactingSide,
            cut.WorldHash, CampaignNativeCombatPaidWorldV22.Hash(projected), opportunityId, elementId,
            option.OriginLocationId, option.DestinationLocationId, cost, after), projected);
    }

    internal CampaignWorldSnapshotV6 Replay(object predecessor, CampaignWorldSnapshotV6 world, CampaignContentContext context,
        int gameTurn, string rulesetHash, CampaignOperationStageWeather weather)
    {
        var cut = CampaignNativeReactionCut.Bind(predecessor, world, context, gameTurn, rulesetHash, weather, WindowId);
        var (expected, result) = Create(
            CampaignNativeReactionDecisionCut.RequireRecordedMove(cut, OpportunityId, DestinationLocationId));
        if (this != expected) throw new InvalidOperationException("Native Reaction move does not match replayed authority.");
        return result;
    }
}
