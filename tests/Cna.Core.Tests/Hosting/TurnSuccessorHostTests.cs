using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Hosting;
using Cna.Core.Observations;
using Cna.Core.Rules;
using Cna.Core.Tests.Exercises.Sequencing;
using Cna.Core.Visibility;

namespace Cna.Core.Tests.Hosting;

public sealed class TurnSuccessorHostTests
{
    [Fact]
    public void StageEntryReserveDraftsPreserveCandidateProjectionAcrossSlots()
    {
        var samples = SequencingScenarios.DriveTurnBoundary(1, 3UL).Samples;
        foreach (var (stage, second) in new[] { (1, false), (2, false), (2, true), (3, false), (3, true) })
        {
            var role = second ? "second-player" : "first-player";
            var position = $"land.position.operation-{stage}.{role}.reserve-designation";
            var session = stage == 1 ? samples[^1].Session
                : samples.Select(sample => sample.Session).First(value => CampaignExercises.QueryCheckpoint(value).PositionId == position);
            var declaration = session.CurrentHistory.OfType<CampaignNativeInitiativeDeclarationV49>().Last();
            var side = second ? declaration.SecondSide : declaration.FirstSide;
            var audience = side == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
            var (_, world) = (stage, second) switch
            {
                (1, false) => CampaignExercises.QueryTurnSuccessorSource(session),
                (2, false) => CampaignExercises.QueryStageEntryReserveSource(session),
                (2, true) => CampaignExercises.QueryStageEntrySecondReserveSource(session),
                (3, false) => CampaignExercises.QueryThirdStageReserveSource(session),
                (3, true) => CampaignExercises.QueryThirdStageSecondReserveSource(session),
                _ => throw new InvalidOperationException("Unknown stage-entry slot."),
            };
            // Frozen pre-sharing projection on the exact same admitted World and owner.
            var expected = CampaignOwnElementProjection.ProjectPlaced(session.Context.ArtifactV6!.Definition.LegacyDefinition, world, side)
                .Where(element => element.ReserveStatus == CampaignObservationReserveStatus.None && element.VehicleBreakdownRisk is null)
                .Select(element => new DesignateReserveAction(element.ElementId).ActionId)
                .Append(new CompleteReserveDesignationAction().ActionId).ToArray();
            Assert.Equal(expected, CampaignHostAdapter.QueryStageEntryReserveOwnerDraft(session, audience).PrivateActionIds);
        }
    }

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
        AssertUnsupportedExerciseQuery(session);
        var moved = false;
        // Keep the frozen seed-2 completion-only history; a separate test covers the newly admitted branch.
        foreach (var elementId in expectMove ? CampaignOpenSeatCatalog.OwnedElementIds(session, owner) : [])
        {
            CampaignHostCycleControlOwnerDraft movement;
            try { movement = CampaignHostAdapter.QueryStageEntryMovementOwnerDraft(session, owner, elementId); }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException) { continue; }
            foreach (var action in movement.PrivateActionIds)
            {
                var result = CampaignHostAdapter.SubmitStageEntryMovement(session, Command(session, owner, action), elementId);
                session = Accept(result);
                AssertUnsupportedExerciseQuery(session);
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
        TestContext.Current.TestOutputHelper?.WriteLine($"GT{initialTurn}, seed {seed}: accepted move={moved}");
        var draft = CampaignHostAdapter.QueryStageEntryMovementCompletionOwnerDraft(session, owner);
        Assert.Throws<InvalidOperationException>(() => CampaignHostAdapter.QueryStageEntryMovementCompletionOwnerDraft(session, other));
        session = Accept(CampaignHostAdapter.SubmitStageEntryMovementCompletion(session,
            Command(session, owner, Assert.Single(draft.PrivateActionIds))));
        Assert.IsType<CampaignNativeSecondMovementCompletedV45>(session.CurrentHistory[^1]);
        Assert.Equal(initialTurn + 1, CampaignHostObservation.Query(session, owner).Position!.GameTurn);
        Assert.True(CampaignHostObservation.Query(session, owner).WorldAvailable);
        Assert.Empty(CampaignOpenSeatCatalog.CandidatesFor(session).Stages);
        AssertUnsupportedExerciseQuery(session);
    }

    [Fact]
    public void SuccessorOpeningCanSuspendAndResumeThroughExistingNativeEvents()
    {
        var session = SequencingScenarios.DriveTurnBoundary(1, 2UL).Samples[^1].Session;
        var declaration = session.CurrentHistory.OfType<CampaignNativeInitiativeDeclarationV49>().Last();
        var owner = declaration.FirstSide == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
        var other = owner == CampaignActionAudience.Axis ? CampaignActionAudience.Commonwealth : CampaignActionAudience.Axis;
        session = Accept(CampaignHostAdapter.SubmitStageEntryReserve(session,
            Command(session, owner, new CompleteReserveDesignationAction().ActionId)));

        var offers = new List<(string Element, string Action)>();
        foreach (var element in CampaignOpenSeatCatalog.OwnedElementIds(session, owner))
        {
            CampaignHostCycleControlOwnerDraft draft;
            try { draft = CampaignHostAdapter.QueryStageEntryMovementOwnerDraft(session, owner, element); }
            catch (Exception error) when (error is InvalidOperationException or ArgumentException) { continue; }
            offers.AddRange(draft.PrivateActionIds.Select(action => (element, action)));
        }
        var offer = Assert.Single(offers);
        session = Accept(CampaignHostAdapter.SubmitStageEntryMovement(session, Command(session, owner, offer.Action), offer.Element));
        Assert.IsType<NativeReactionPending>(session.Pending);
        var address = new OccurrenceEventAddress(CheckpointKey.TurnSuccessor,
            CampaignGameTurn.CurrentGameTurn(session), CampaignExercises.QueryCheckpoint(session).PositionId);
        var retainedTrigger = session.RetainedEvents.Find(address);
        Assert.NotNull(retainedTrigger);
        Assert.Equal("reaction", Assert.Single(CampaignOpenSeatCatalog.CandidatesFor(session).Stages));
        Assert.Throws<InvalidOperationException>(() => CampaignHostAdapter.QueryReactionOwnerDraft(session, owner));
        Assert.Empty(CampaignExercises.QueryWithCombat(session, owner).ActionSet!.Candidates);
        var ownerQuery = CampaignExercises.QueryWithCombat(session, other).ActionSet!;
        var systemQuery = CampaignExercises.QueryWithCombat(session, CampaignActionAudience.System).ActionSet!;
        foreach (var candidate in ownerQuery.Candidates)
            _ = Accept(CampaignExercises.SubmitWithCombat(session, Command(session, other, candidate.ActionId)));
        foreach (var candidate in systemQuery.Candidates)
            _ = Accept(CampaignExercises.SubmitWithCombat(session, Command(session, CampaignActionAudience.System, candidate.ActionId)));
        var decline = ownerQuery.Candidates.OfType<DeclineReactionWindowAction>().SingleOrDefault();
        var closure = decline is not null
            ? Command(session, other, decline.ActionId)
            : Command(session, CampaignActionAudience.System, systemQuery.Candidates.OfType<CloseReactionWindowNoEligibleAction>().Single().ActionId);
        Assert.False(CampaignExercises.SubmitWithCombat(session, closure with { Audience = owner }).IsAccepted);
        Assert.False(CampaignExercises.SubmitWithCombat(session, closure with { ExpectedStateVersion = closure.ExpectedStateVersion - 1 }).IsAccepted);
        session = Accept(CampaignExercises.SubmitWithCombat(session, closure));
        Assert.IsType<TurnSuccessorPending>(session.Pending);
        Assert.IsType<CampaignNativeReactionClosedV60>(session.CurrentHistory[^1]);
        Assert.Same(retainedTrigger, session.RetainedEvents.Find(address));
        Assert.Equal(session.CurrentHistory[^1], session.RetainedEvents.Find(address with { Family = CheckpointKey.TurnSuccessorReaction })!.Event);
        var completion = CampaignHostAdapter.QueryStageEntryMovementCompletionOwnerDraft(session, owner);
        session = Accept(CampaignHostAdapter.SubmitStageEntryMovementCompletion(session,
            Command(session, owner, Assert.Single(completion.PrivateActionIds))));
        Assert.IsType<CampaignNativeSecondMovementCompletedV45>(session.CurrentHistory[^1]);
    }

    [Theory]
    [InlineData(1, 2UL)]
    [InlineData(1, 3UL)]
    [InlineData(12, 12345UL)]
    public void EveryAdvertisedSuccessorMovementAcceptsFromItsUnchangedOpening(int initialTurn, ulong seed)
    {
        var session = SequencingScenarios.DriveTurnBoundary(initialTurn, seed).Samples[^1].Session;
        var declaration = session.CurrentHistory.OfType<CampaignNativeInitiativeDeclarationV49>().Last();
        var owner = declaration.FirstSide == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
        var other = owner == CampaignActionAudience.Axis ? CampaignActionAudience.Commonwealth : CampaignActionAudience.Axis;
        session = Accept(CampaignHostAdapter.SubmitStageEntryReserve(session,
            Command(session, owner, new CompleteReserveDesignationAction().ActionId)));
        var offers = 0;
        foreach (var element in CampaignOpenSeatCatalog.OwnedElementIds(session, owner))
        {
            Assert.ThrowsAny<InvalidOperationException>(() => CampaignHostAdapter.QueryStageEntryMovementOwnerDraft(session, other, element));
            CampaignHostCycleControlOwnerDraft draft;
            try { draft = CampaignHostAdapter.QueryStageEntryMovementOwnerDraft(session, owner, element); }
            catch (Exception error) when (error is InvalidOperationException or ArgumentException) { continue; }
            foreach (var action in draft.PrivateActionIds)
            {
                _ = Accept(CampaignHostAdapter.SubmitStageEntryMovement(session, Command(session, owner, action), element));
                offers++;
            }
        }
        Assert.True(offers > 0);
    }

    [Theory]
    [InlineData(1, 2UL)]
    [InlineData(1, 3UL)]
    [InlineData(12, 12345UL)]
    public void SuccessorMovementCompletionDrainsBreakdownAndOpensNextOwnerCut(int initialTurn, ulong seed)
    {
        var session = SequencingScenarios.DriveTurnBoundary(initialTurn, seed).Samples[^1].Session;
        var declaration = session.CurrentHistory.OfType<CampaignNativeInitiativeDeclarationV49>().Last();
        var owner = declaration.FirstSide == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
        session = Accept(CampaignHostAdapter.SubmitStageEntryReserve(session,
            Command(session, owner, new CompleteReserveDesignationAction().ActionId)));
        var completion = CampaignHostAdapter.QueryStageEntryMovementCompletionOwnerDraft(session, owner);
        session = Accept(CampaignHostAdapter.SubmitStageEntryMovementCompletion(session,
            Command(session, owner, Assert.Single(completion.PrivateActionIds))));
        var breakdown = CampaignHostAdapter.TryCompleteStageEntrySystemStep(session);
        Assert.NotNull(breakdown);
        Assert.Equal(CampaignHostAcceptedStep.NativeStageEntryBreakdownKind, breakdown.Value.Kind);
        session = Accept(breakdown.Value.Result);
        var firstBreakdown = Assert.IsType<CampaignNativeSecondBreakdownV46>(session.CurrentHistory[^1]);
        AssertUnsupportedExerciseQuery(session);
        Assert.Equal(initialTurn + 1, CampaignGameTurn.CurrentGameTurn(session));
        Assert.Equal("combat-selection", Assert.Single(CampaignOpenSeatCatalog.CandidatesFor(session).Stages));
        Assert.NotNull(CampaignHostAdapter.QueryCombatSelectionSlot(session));
        var choices = CampaignOpenSeatCatalog.OwnedElementIds(session, owner)
            .Select(element => (Element: element, Cut: TryQuery(element))).Where(value => value.Cut?.FinishOffer is not null).ToArray();
        Assert.NotEmpty(choices);
        var selected = choices[0];
        session = Accept(CampaignHostAdapter.SubmitContactOwnerCombatSelection(session,
            Command(session, owner, selected.Cut!.FinishOffer!.ActionId), selected.Element));
        Assert.IsType<CampaignNativeSecondCombatDecisionV47>(session.CurrentHistory[^1]);
        AssertUnsupportedExerciseQuery(session);
        Assert.True(CampaignHostAdapter.IsNativeCombatVoluntaryFinish(session));
        session = Accept(CampaignHostAdapter.CompleteNativeCombatNoAttack(session));
        Assert.IsType<CampaignNativeCombatNoAttackCompletionV13>(session.CurrentHistory[^1]);
        AssertUnsupportedExerciseQuery(session);
        Assert.Contains("reserve-release", CampaignOpenSeatCatalog.CandidatesFor(session).Stages);
        session = Accept(CampaignHostAdapter.CompleteNativeReserveRelease(session));
        AssertUnsupportedExerciseQuery(session);
        var control = CampaignHostAdapter.QueryNativeCycleControlOwnerDraft(session, owner);
        using var controlJson = System.Text.Json.JsonDocument.Parse(control.VisibleBytes);
        var controlChoices = controlJson.RootElement.GetProperty("choices").EnumerateArray()
            .Select(choice => choice.ValueKind == System.Text.Json.JsonValueKind.String ? choice.GetString() : choice.GetProperty("kind").GetString()).ToArray();
        var finishIndex = Array.FindIndex(controlChoices, choice => choice == "Finish");
        Assert.True(finishIndex >= 0);
        session = Accept(CampaignHostAdapter.SubmitNativeCycleControl(session, Command(session, owner, control.PrivateActionIds[finishIndex])));
        AssertUnsupportedExerciseQuery(session);
        Assert.Contains("truck-convoy-pass", CampaignOpenSeatCatalog.CandidatesFor(session).Stages);
        var convoy = CampaignHostAdapter.QueryTruckConvoyPassOwnerDraft(session, owner);
        session = Accept(CampaignHostAdapter.SubmitTruckConvoyPass(session, Command(session, owner, Assert.Single(convoy.PrivateActionIds))));
        AssertUnsupportedExerciseQuery(session);
        for (var index = 0; index < 4; index++)
        {
            Assert.Contains("post-combat-pass", CampaignOpenSeatCatalog.CandidatesFor(session).Stages);
            var pass = CampaignHostAdapter.QueryPostCombatPassOwnerDraft(session, owner);
            session = Accept(CampaignHostAdapter.SubmitPostCombatPass(session, Command(session, owner, Assert.Single(pass.PrivateActionIds))));
            AssertUnsupportedExerciseQuery(session);
        }
        Assert.Equal("land.position.operation-1.second-player.reserve-designation", CampaignExercises.QueryCheckpoint(session).PositionId);

        var second = declaration.SecondSide == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
        var reserve = CampaignHostAdapter.QueryStageEntryReserveOwnerDraft(session, second);
        Assert.Contains(new CompleteReserveDesignationAction().ActionId, reserve.PrivateActionIds);
        Assert.Throws<InvalidOperationException>(() => CampaignHostAdapter.QueryStageEntryReserveOwnerDraft(session, owner));
        session = Accept(CampaignHostAdapter.SubmitStageEntryReserve(session,
            Command(session, second, new CompleteReserveDesignationAction().ActionId)));
        completion = CampaignHostAdapter.QueryStageEntryMovementCompletionOwnerDraft(session, second);
        session = Accept(CampaignHostAdapter.SubmitStageEntryMovementCompletion(session,
            Command(session, second, Assert.Single(completion.PrivateActionIds))));
        session = Accept(CampaignHostAdapter.TryCompleteStageEntrySystemStep(session)!.Value.Result);
        var secondBreakdown = Assert.IsType<CampaignNativeSecondBreakdownV46>(session.CurrentHistory[^1]);
        Assert.Equal(declaration.SecondSide, secondBreakdown.Side);
        Assert.Equal(CampaignCombatSelectionSlot.SuccessorStageOneSecond, CampaignHostAdapter.QueryCombatSelectionSlot(session));
        Assert.Same(firstBreakdown, session.RetainedEvents.Find(new OccurrenceEventAddress(CheckpointKey.TurnSuccessorBreakdown,
            initialTurn + 1, "land.position.operation-1.first-player.reserve-designation"))?.Event);
        Assert.Same(secondBreakdown, session.RetainedEvents.Find(new OccurrenceEventAddress(CheckpointKey.TurnSuccessorBreakdown,
            initialTurn + 1, "land.position.operation-1.second-player.reserve-designation"))?.Event);
        Assert.True(CampaignExercises.Reconstruct(session).IsVerified);

        CampaignContactCombatSelectionCut? TryQuery(string element)
        {
            try { return CampaignExercises.QueryContactOwnerCombatCut(session, declaration.FirstSide, element); }
            catch (Exception error) when (error is InvalidOperationException or ArgumentException) { return null; }
        }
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

    private static void AssertUnsupportedExerciseQuery(ExerciseSession session)
    {
        foreach (var audience in Enum.GetValues<CampaignActionAudience>())
        {
            var query = CampaignExercises.QueryWithCombat(session, audience);
            Assert.False(query.IsSuccessful);
            Assert.Null(query.ActionSet);
            Assert.Equal(CampaignLegalActionQueryRejectionReason.UnsupportedOpening, query.RejectionReason);
        }
    }

    private static ExerciseSession Accept(ExerciseStepResult result)
    {
        Assert.True(result.IsAccepted, result.RejectionReason.ToString());
        var session = result.SuccessorSession!;
        Assert.True(CampaignExercises.Reconstruct(session).IsVerified);
        return session;
    }
}
