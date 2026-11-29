using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Rules;
using Cna.Core.Tests.Exercises.Sequencing;

namespace Cna.Core.Tests.Hosting;

public sealed class TurnSuccessorHostTests
{
    [Theory]
    [InlineData(1, 2UL, false)]
    [InlineData(1, 3UL, true)]
    [InlineData(12, 12345UL, true)]
    public void SuccessorReserveAndCompletionUseExistingOwnerRoutes(int initialTurn, ulong seed, bool expectMove)
    {
        var session = SequencingScenarios.DriveTurnBoundary(initialTurn, seed).Samples[^1].Session;
        var declaration = session.CurrentHistory.OfType<CampaignNativeInitiativeDeclarationV49>().Last();
        var owner = declaration.FirstSide == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
        var other = owner == CampaignActionAudience.Axis ? CampaignActionAudience.Commonwealth : CampaignActionAudience.Axis;
        var complete = new CompleteReserveDesignationAction().ActionId;
        var ownerActions = CampaignExercises.QueryWithCombat(session, owner).ActionSet!;
        Assert.Contains(ownerActions.Candidates,
            candidate => candidate.ActionId == complete);
        Assert.Empty(CampaignExercises.QueryWithCombat(session, other).ActionSet!.Candidates);
        Assert.Empty(CampaignExercises.QueryWithCombat(session, CampaignActionAudience.System).ActionSet!.Candidates);
        Assert.Throws<InvalidOperationException>(() => CampaignHostAdapter.QueryStageEntryReserveOwnerDraft(session, other));
        Assert.Contains(complete, CampaignHostAdapter.QueryStageEntryReserveOwnerDraft(session, owner).PrivateActionIds);
        session = Accept(CampaignHostAdapter.SubmitStageEntryReserve(session, Command(session, owner, complete)));
        Assert.Contains("stage-entry-movement-completion", CampaignOpenSeatCatalog.CandidatesFor(session).Stages);
        var moved = false;
        var refused = 0;
        foreach (var elementId in CampaignOpenSeatCatalog.OwnedElementIds(session, owner))
        {
            CampaignHostCycleControlOwnerDraft movement;
            try { movement = CampaignHostAdapter.QueryStageEntryMovementOwnerDraft(session, owner, elementId); }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException) { continue; }
            foreach (var action in movement.PrivateActionIds)
            {
                var result = CampaignHostAdapter.SubmitStageEntryMovement(session, Command(session, owner, action), elementId);
                if (!result.IsAccepted)
                {
                    Assert.Equal(CampaignActionSubmissionRejectionReason.RuleNotImplemented, result.RejectionReason);
                    refused++;
                    continue;
                }
                session = Accept(result);
                var move = Assert.IsType<CampaignNativeSecondMoveV44>(session.CurrentHistory[^1]);
                Assert.Equal(move.DestinationLocationId, CampaignHostObservation.Query(session, owner).OwnElements
                    .Single(element => element.ElementId == move.ElementId).CurrentLocationId);
                Assert.DoesNotContain(CampaignHostObservation.Query(session, other).OwnElements,
                    element => element.ElementId == move.ElementId);
                moved = true;
                break;
            }
            if (moved) break;
        }
        Assert.Equal(expectMove, moved);
        TestContext.Current.TestOutputHelper?.WriteLine($"GT{initialTurn}, seed {seed}: accepted move={moved}, unsupported offers={refused}");
        var draft = CampaignHostAdapter.QueryStageEntryMovementCompletionOwnerDraft(session, owner);
        Assert.Throws<InvalidOperationException>(() => CampaignHostAdapter.QueryStageEntryMovementCompletionOwnerDraft(session, other));
        session = Accept(CampaignHostAdapter.SubmitStageEntryMovementCompletion(session,
            Command(session, owner, Assert.Single(draft.PrivateActionIds))));
        Assert.IsType<CampaignNativeSecondMovementCompletedV45>(session.CurrentHistory[^1]);
        Assert.Equal(initialTurn + 1, CampaignHostObservation.Query(session, owner).Position!.GameTurn);
        Assert.True(CampaignHostObservation.Query(session, owner).WorldAvailable);
        Assert.Empty(CampaignOpenSeatCatalog.CandidatesFor(session).Stages);
    }

    [Fact]
    public void SuccessorDesignationCanBeFollowedByCompletionAtSameCursor()
    {
        var session = SequencingScenarios.DriveTurnBoundary(1, 3UL).Samples[^1].Session;
        var declaration = session.CurrentHistory.OfType<CampaignNativeInitiativeDeclarationV49>().Last();
        var owner = declaration.FirstSide == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
        var actions = CampaignExercises.QueryWithCombat(session, owner).ActionSet!.Candidates;
        var designate = actions.OfType<DesignateReserveAction>().First();
        var before = CampaignExercises.QueryCheckpoint(session);
        session = Accept(CampaignHostAdapter.SubmitStageEntryReserve(session, Command(session, owner, designate.ActionId)));
        Assert.Equal(before.PositionId, CampaignExercises.QueryCheckpoint(session).PositionId);
        Assert.DoesNotContain(designate.ActionId, CampaignHostAdapter.QueryStageEntryReserveOwnerDraft(session, owner).PrivateActionIds);
        var complete = new CompleteReserveDesignationAction().ActionId;
        session = Accept(CampaignHostAdapter.SubmitStageEntryReserve(session, Command(session, owner, complete)));
        Assert.IsType<CampaignNativeSecondReserveV43>(session.CurrentHistory[^1]);
        Assert.Equal("land.position.operation-1.first-player.movement-and-combat.movement", CampaignExercises.QueryCheckpoint(session).PositionId);
    }

    private static CampaignActionSubmission Command(ExerciseSession session, CampaignActionAudience owner, string action)
    {
        var cut = CampaignExercises.QueryCheckpoint(session);
        return new CampaignActionSubmission(1, cut.CampaignId, cut.StateVersion, cut.PositionId, owner, action);
    }

    private static ExerciseSession Accept(ExerciseStepResult result)
    {
        Assert.True(result.IsAccepted, result.RejectionReason.ToString());
        var session = result.SuccessorSession!;
        Assert.True(CampaignExercises.Reconstruct(session).IsVerified);
        return session;
    }
}
