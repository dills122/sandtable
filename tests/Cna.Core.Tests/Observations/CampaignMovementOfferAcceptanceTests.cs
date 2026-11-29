using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Rules;
using Cna.Core.Setups;
using Cna.Core.Tests.Exercises.Sequencing;

namespace Cna.Core.Tests.Observations;

public sealed class CampaignMovementOfferAcceptanceTests
{
    [Theory]
    [InlineData(101, "north-rifle-10", "c01-r01", false)]
    [InlineData(102, "south-rifle-13", "c09-r15", true)]
    public void RaceToTheWellsAdvertisedDestinationsAreAccepted(int seed, string elementId,
        string occupiedDestination, bool second)
    {
        var samples = SequencingScenarios.DriveMovementInvariantSamples(
            Cna1979BreakdownSetupCatalog.RaceToTheWellsSetupId, (ulong)seed).Samples;
        var session = second
            ? samples.Single(sample => sample.Label == "op1.second.reserve").Session
            : samples.First(sample => sample.Session.CurrentSnapshot.CurrentPosition.SequenceContext.SegmentId
                == LandSegmentIds.Movement).Session;
        var side = second ? LandSide.Commonwealth : LandSide.Axis;
        var audience = second ? CampaignActionAudience.Commonwealth : CampaignActionAudience.Axis;
        var cut = second
            ? CampaignExercises.QuerySecondMovementCut(session, side, elementId)
            : CampaignExercises.QueryContactOwnerMovementCut(session, side, elementId);
        Assert.NotEmpty(cut.MovementOffers);
        foreach (var offer in cut.MovementOffers)
        {
            var actionId = second ? CampaignNativeSecondMoveV44.ActionIdFor(offer) : offer.ActionId;
            var checkpoint = CampaignExercises.QueryCheckpoint(session);
            var submission = new CampaignActionSubmission(1, checkpoint.CampaignId, checkpoint.StateVersion,
                checkpoint.PositionId, audience, actionId);
            var result = second
                ? CampaignHostAdapter.SubmitSecondMovement(session, submission, elementId)
                : CampaignHostAdapter.SubmitContactOwnerMovement(session, submission, elementId);
            Assert.True(result.IsAccepted, $"Seed {seed}, {elementId} -> {offer.DestinationLocationId}: {result.RejectionReason}");
        }
        Assert.DoesNotContain(cut.MovementOffers, offer => offer.DestinationLocationId == occupiedDestination);
    }

    [Theory]
    [InlineData(Cna1979BreakdownSetupCatalog.RaceToTheWellsSetupId, 101)]
    [InlineData(Cna1979BreakdownSetupCatalog.RaceToTheWellsSetupId, 102)]
    [InlineData(Cna1979BreakdownSetupCatalog.ReactionSetupId, 12345)]
    [InlineData(Cna1979BreakdownSetupCatalog.TruckSetupId, 12345)]
    public void PublishedMovementAndSelectionIdsAreAcceptedAtSampledOwnerCuts(string setupId, int seed)
    {
        var samples = SequencingScenarios.DriveMovementInvariantSamples(setupId, (ulong)seed).Samples;
        var firstMovement = samples.First(sample => sample.Session.CurrentSnapshot.CurrentPosition.SequenceContext.SegmentId
            == LandSegmentIds.Movement);
        var firstCombat = samples.First(sample => sample.Session.CurrentSnapshot.CurrentPosition.SequenceContext is
            { SegmentId: LandSegmentIds.Combat, StepId: LandStepIds.PositionDetermination });
        AssertOffers(firstMovement.Session, LandSide.Axis, false, false, false);
        AssertOffers(firstCombat.Session, LandSide.Axis, false, false, true);
        string[] nativeCuts = ["op1.second", "op2.first", "op2.second", "op3.first", "op3.second"];
        foreach (var label in nativeCuts)
        {
            var movement = samples.Single(sample => sample.Label == label + ".reserve").Session;
            var side = Assert.IsType<CampaignNativeSecondReserveV43>(movement.CurrentHistory[^1]).Side;
            var stageEntry = label != "op1.second";
            AssertOffers(movement, side, true, stageEntry, false);
            var selection = samples.Single(sample => sample.Label == label + ".breakdown").Session;
            AssertOffers(selection, side, true, stageEntry, true);
        }
    }

    private static void AssertOffers(ExerciseSession session, LandSide side, bool native, bool stageEntry, bool selection)
    {
        var audience = side == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
        var checkpoint = CampaignExercises.QueryCheckpoint(session);
        var own = session.Context.ArtifactV6!.Definition.LegacyDefinition.Elements.Where(element =>
            element.SideId == CampaignSnapshotSerializer.FormatSide(side)
            && (!(native || selection) || element.BreakdownVehicleCohort is null));
        var offers = 0;
        foreach (var element in own)
        {
            var id = element.ElementId;
            var actions = selection
                ? CampaignHostAdapter.QueryContactCombatOwnerDraft(session, audience, id).PrivateCombatActionIds
                : stageEntry
                    ? CampaignHostAdapter.QueryStageEntryMovementOwnerDraft(session, audience, id).PrivateActionIds
                    : native
                        ? CampaignHostAdapter.QuerySecondMovementOwnerDraft(session, audience, id).PrivateActionIds
                        : CampaignHostAdapter.QueryContactOwnerDraft(session, audience, id).PrivateMovementActions
                            .Select(action => action.ActionId).ToArray();
            foreach (var action in actions)
            {
                offers++;
                var command = new CampaignActionSubmission(1, checkpoint.CampaignId, checkpoint.StateVersion,
                    checkpoint.PositionId, audience, action);
                var result = selection
                    ? CampaignHostAdapter.SubmitContactOwnerCombatSelection(session, command, id)
                    : stageEntry
                        ? CampaignHostAdapter.SubmitStageEntryMovement(session, command, id)
                        : native
                            ? CampaignHostAdapter.SubmitSecondMovement(session, command, id)
                            : CampaignHostAdapter.SubmitContactOwnerMovement(session, command, id);
                Assert.True(result.IsAccepted, $"{checkpoint.PositionId}, {id}, {action}: {result.RejectionReason}");
            }
        }
        Assert.True(offers > 0, $"No offers at {checkpoint.PositionId}.");
    }

}
