using Cna.Core.Actions;
using Cna.Core.Campaigns;

namespace Cna.Core.Tests.Campaigns;

// The V59/V60 factories take an admitted option of the Reaction decision cut (#726 L2). These helpers
// bind the cut and admit a recorded choice the way replay does, so a test can still name a raw
// participant, destination or close kind and observe the refusal.
internal static class NativeReactionTestEvents
{
    internal static (CampaignNativeReactionMoveV59 Event, CampaignWorldSnapshotV6 World) Move(object predecessor,
        CampaignWorldSnapshotV6 world, CampaignContentContext context, int gameTurn, string rulesetHash,
        CampaignOperationStageWeather weather, CampaignReactionWindowId windowId,
        CampaignReactionOpportunityId opportunityId, string destinationLocationId) =>
        CampaignNativeReactionMoveV59.Create(CampaignNativeReactionDecisionCut.RequireRecordedMove(
            CampaignNativeReactionCut.Bind(predecessor, world, context, gameTurn, rulesetHash, weather, windowId),
            opportunityId, destinationLocationId));

    internal static CampaignNativeReactionClosedV60 Close(object predecessor, CampaignWorldSnapshotV6 world,
        CampaignContentContext context, int gameTurn, string rulesetHash, CampaignOperationStageWeather weather,
        CampaignReactionWindowId windowId, CampaignNativeReactionCloseKind closeKind,
        CampaignReactionOpportunityId? opportunityId = null) =>
        CampaignNativeReactionClosedV60.Create(CampaignNativeReactionDecisionCut.RequireRecordedClose(
            CampaignNativeReactionCut.Bind(predecessor, world, context, gameTurn, rulesetHash, weather, windowId),
            closeKind, opportunityId));
}
