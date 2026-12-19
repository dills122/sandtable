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

    [Fact]
    public void RepeatMovementOffersAreAcceptedAtSupportedFirstSideCuts()
    {
        var samples = SequencingScenarios.DriveMovementInvariantSamples(
            Cna1979BreakdownSetupCatalog.RaceToTheWellsSetupId, 114).Samples;
        foreach (var label in new[] { "op1.first", "op2.first", "op3.first" })
        {
            var session = samples.Single(sample => sample.Label == label + ".reserve-release").Session;
            var supported = label == "op1.first";
            var completed = CampaignExercises.QueryNativeReserveReleaseState(session);
            var elementId = completed.ActingSide == LandSide.Axis ? "north-rifle-10" : "south-rifle-13";
            var occupiedDestination = completed.ActingSide == LandSide.Axis ? "c01-r01" : "c09-r15";
            var element = session.Context.ArtifactV6!.Definition.LegacyDefinition.Elements
                .Single(value => value.ElementId == elementId);
            // Supply the completed release allowance and retained cursor to exercise the
            // Repeat-capable cut independently of whether the preceding combat was selected.
            var release = completed with
            {
                NextMovement = [new(elementId, completed.CycleOrdinal + 1, element.BaseCapabilityPointAllowance)],
                HasRetainedCombatRandomCursor = true,
            };
            if (!supported)
            {
                // #779: the initial turn has no repeated cycle for the first side of Stages 2 and 3.
                Assert.Throws<CampaignRuleNotImplementedException>(() => CampaignNativeCycleControlV28.Create(release,
                    session.Context, session.CurrentContacts, CampaignNativeCycleControlChoiceV28.Repeat, session.CurrentHistory));
                Assert.Equal([CampaignNativeCycleControlChoiceV28.Finish], CampaignCycleControlOwnerCutV28.Project(release,
                    session.Context, session.CurrentContacts, release.ActingSide, session.CurrentHistory).Choices);
                AssertRetainedRepeatStillReplays(session, release);
                continue;
            }
            var control = CampaignNativeCycleControlV28.Create(release, session.Context,
                session.CurrentContacts, CampaignNativeCycleControlChoiceV28.Repeat);
            var contacts = session.CurrentContacts.AdvanceNativeCycleControl(control);
            var cut = CampaignRepeatMovementOwnerCutV29.Project(release, control,
                session.Context, contacts, release.ActingSide);
            Assert.NotEmpty(cut.Offers);
            foreach (var offer in cut.Offers)
            {
                var error = Record.Exception(() => CampaignNativeRepeatMovementV29.Create(
                    release, control, session.Context, contacts, offer.ActionId));
                Assert.True(error is null, $"{label}, {elementId} -> {offer.DestinationLocationId}: {error}");
            }
            Assert.DoesNotContain(cut.Offers, offer => offer.DestinationLocationId == occupiedDestination);
        }
    }

    // A journal written before #779 can hold an accepted first-side Repeat at these cuts. Its exact
    // event bytes still replay, while the same choice stays refused as a new offer or submission.
    private static void AssertRetainedRepeatStillReplays(ExerciseSession session, CampaignNativeReserveReleaseStateV27 release)
    {
        var finish = CampaignNativeCycleControlV28.Create(release, session.Context, session.CurrentContacts,
            CampaignNativeCycleControlChoiceV28.Finish, session.CurrentHistory);
        // Repeat differs from Finish only in its choice, its same-slot Movement position and its witness.
        var witness = Assert.IsType<MoveElementAction>(CampaignNativeCycleControlV28.RepeatWitness(release,
            session.Context, session.CurrentContacts));
        var movement = Cna1979LandSequenceV4.CreateTurn(release.Position.GameTurn).Single(value =>
            value.OperationStage == release.Position.OperationStage && value.ActorRole == release.Position.ActorRole
            && value.SegmentId == LandSegmentIds.Movement);
        var retained = finish with
        {
            Choice = CampaignNativeCycleControlChoiceV28.Repeat,
            NextPositionId = movement.PositionId,
            MovementWitnessActionId = witness.ActionId,
        };
        var bytes = retained.SerializeCanonical();
        foreach (var history in new[] { session.CurrentHistory, null })
        {
            var replayed = CampaignNativeCycleControlV28.Replay(release, session.Context, session.CurrentContacts, bytes, history);
            Assert.Equal(CampaignNativeCycleControlChoiceV28.Repeat, replayed.Choice);
            Assert.Equal(bytes, replayed.SerializeCanonical());
        }
        var tampered = bytes.ToArray();
        var marker = System.Text.Encoding.UTF8.GetBytes(movement.PositionId);
        tampered[tampered.AsSpan().IndexOf(marker) + marker.Length - 1] ^= 1;
        Assert.ThrowsAny<Exception>(() => CampaignNativeCycleControlV28.Replay(release, session.Context,
            session.CurrentContacts, tampered, session.CurrentHistory));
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
