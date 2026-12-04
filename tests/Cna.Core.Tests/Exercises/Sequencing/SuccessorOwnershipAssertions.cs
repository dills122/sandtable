using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Hosting;
using Cna.Core.Rules;

namespace Cna.Core.Tests.Exercises.Sequencing;

public static class SuccessorOwnershipAssertions
{
    public static Dictionary<int, ExerciseSession> BuildPreambleAfterRepeat(ExerciseSession head, CampaignActionAudience owner, int option)
    {
        Assert.NotNull(head.SuccessorRepeat);
        var prefixes = new Dictionary<int, ExerciseSession>();
        var checkpoint = CampaignExercises.QueryCheckpoint(head);
        var draft = CampaignHostAdapter.QueryStageEntryInitiativeDeclarationOwnerDraft(head, owner);
        var submission = new CampaignActionSubmission(1, checkpoint.CampaignId, checkpoint.StateVersion,
            checkpoint.PositionId, owner, draft.PrivateActionIds[option]);
        var next = CampaignHostAdapter.SubmitStageEntryInitiativeDeclaration(head, submission);
        for (var version = 49; version <= 54; version++)
        {
            Assert.True(next.IsAccepted, next.RejectionReason.ToString());
            head = next.SuccessorSession!;
            Assert.Equal(version, CampaignExercises.QueryCheckpoint(head).ContractVersion);
            AssertPrefix(head);
            prefixes.Add(head.CurrentHistory.Count, head);
            if (version < 54) next = CampaignHostAdapter.TryCompleteStageEntrySystemStep(head)!.Value.Result;
        }
        return prefixes;
    }

    public static void AssertNextTurnEntry(ExerciseSession session)
    {
        var checkpoint = CampaignExercises.QueryCheckpoint(session);
        var initiative = session.CurrentHistory.OfType<CampaignNativeTurnInitiativeV56>().Last();
        var holder = initiative.Holder == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
        var waiting = holder == CampaignActionAudience.Axis ? CampaignActionAudience.Commonwealth : CampaignActionAudience.Axis;
        Assert.Throws<InvalidOperationException>(() => CampaignHostAdapter.QueryStageEntryInitiativeDeclarationOwnerDraft(session, waiting));
        var draft = CampaignHostAdapter.QueryStageEntryInitiativeDeclarationOwnerDraft(session, holder);
        Assert.Equal(2, draft.PrivateActionIds.Count);
        foreach (var action in draft.PrivateActionIds)
        {
            var command = new CampaignActionSubmission(1, checkpoint.CampaignId, checkpoint.StateVersion, checkpoint.PositionId, holder, action);
            var declaration = CampaignHostAdapter.SubmitStageEntryInitiativeDeclaration(session, command);
            Assert.True(declaration.IsAccepted);
            var fork = declaration.SuccessorSession!;
            for (var version = 50; version <= 54; version++)
            {
                var step = CampaignHostAdapter.TryCompleteStageEntrySystemStep(fork);
                Assert.NotNull(step);
                Assert.True(step.Value.Result.IsAccepted);
                fork = step.Value.Result.SuccessorSession!;
                Assert.Equal(version, CampaignExercises.QueryCheckpoint(fork).ContractVersion);
            }
            Assert.Equal("land.position.operation-1.first-player.reserve-designation", CampaignExercises.QueryCheckpoint(fork).PositionId);
            Assert.True(CampaignExercises.Reconstruct(fork).IsVerified);
            Assert.Throws<InvalidOperationException>(() => CampaignHostAdapter.QueryStageEntryReserveOwnerDraft(fork, holder));
            Assert.Throws<InvalidOperationException>(() => CampaignHostAdapter.QueryStageEntryReserveOwnerDraft(fork, waiting));
        }
    }

    public static void AssertStageReserveRequiresRetainedWorld(ExerciseSession session, CampaignActionAudience owner)
    {
        var earlyRollover = CampaignExercises.CompleteEndOfTurn(session);
        Assert.Equal(CampaignActionSubmissionRejectionReason.UnexpectedPosition, earlyRollover.RejectionReason);
        Assert.Null(earlyRollover.SuccessorSession);
        Assert.Null(earlyRollover.Evidence);
        Assert.Throws<InvalidOperationException>(() => CampaignExercises.QuerySuccessorStageDeclarationSource(session));
        var key = CheckpointKey.TurnBoundary;
        var entry = Assert.IsType<RetainedOccurrenceEvent>(session.RetainedTurnEvent(key));
        var repair = Assert.IsType<CampaignNativeNoObligationFleetRepairV54>(entry.Event);
        Assert.InRange(repair.OperationStage, 2, 3);
        var address = OccurrenceEventAddress.ForKey(session, key);
        var missing = SessionTamper.Clone(session);
        SessionTamper.Set(missing, nameof(ExerciseSession.RetainedEvents), session.RetainedEvents.Set(address, entry with { World = null }));
        Assert.Throws<InvalidOperationException>(() => CampaignHostAdapter.QueryStageEntryReserveOwnerDraft(missing, owner));
        var checkpoint = CampaignExercises.QueryCheckpoint(missing);
        var command = new CampaignActionSubmission(1, checkpoint.CampaignId, checkpoint.StateVersion,
            checkpoint.PositionId, owner, new CompleteReserveDesignationAction().ActionId);
        var attempt = CampaignHostAdapter.SubmitStageEntryReserve(missing, command);
        Assert.Equal(CampaignActionSubmissionRejectionReason.InvalidAuthority, attempt.RejectionReason);
        Assert.Null(attempt.SuccessorSession);
        Assert.Null(attempt.Evidence);
    }

    public static void AssertCycleOffersMatchSubmission(ExerciseSession head, CampaignActionAudience owner,
        string[] choices)
    {
        var history = head.CurrentHistory;
        var draft = CampaignHostAdapter.QueryNativeCycleControlOwnerDraft(head, owner);
        Assert.Equal(choices.Length, draft.PrivateActionIds.Count);
        foreach (var choice in Enum.GetValues<CampaignNativeCycleControlChoiceV28>())
        {
            var index = Array.IndexOf(choices, choice.ToString());
            var id = index < 0 ? "sha256:" + new string('0', 64) : draft.PrivateActionIds[index];
            var result = CampaignExercises.SubmitNativeCycleControl(head, owner, choice, id);
            Assert.Equal(index >= 0, result.IsAccepted);
            Assert.Same(history, head.CurrentHistory);
            if (result.IsAccepted)
                Assert.Equal(choice, Assert.IsType<CampaignNativeCycleControlV28>(result.SuccessorSession!.CurrentHistory[^1]).Choice);
            else
            {
                Assert.Null(result.SuccessorSession);
                Assert.Null(result.Evidence);
            }
        }
    }

    public static void AssertCompletedStageAddresses(ExerciseSession session, int turn)
    {
        foreach (var stage in new[] { 1, 2, 3 })
        {
            foreach (var role in new[] { "first-player", "second-player" })
            {
                var prefix = $"land.position.operation-{stage}.{role}.";
                var reserve = prefix + "reserve-designation";
                var breakdown = new OccurrenceEventAddress(CheckpointKey.TurnSuccessorBreakdown, turn, reserve);
                var selection = new OccurrenceEventAddress(CheckpointKey.TurnSuccessorSelection, turn, reserve);
                var completed = Assert.IsType<CampaignNativeSecondBreakdownV46>(session.RetainedEvents.Find(breakdown)?.Event);
                var selected = Assert.IsType<CampaignNativeSecondCombatDecisionV47>(session.RetainedEvents.Find(selection)?.Event);
                Assert.Equal(prefix + "movement-and-combat.breakdown-determination", completed.PositionId);
                Assert.Equal(completed.NextPositionId, selected.PositionId);
                Assert.Equal(completed.StateVersion, selected.PriorStateVersion);
                Assert.Same(completed, session.RetainedEvents.Find(selection)?.Predecessor?.CurrentHistory[^1]);
                Assert.Null(session.RetainedEvents.Find(breakdown with { GameTurn = turn + 1 }));
            }
        }
    }

    public static void AssertPrefix(ExerciseSession session)
    {
        foreach (var key in CampaignOpenSeatCatalog.Rows.Keys.Where(key =>
            key.Occurrence is not (CheckpointOccurrence.TurnBoundary or CheckpointOccurrence.TurnSuccessor)))
        {
            Assert.Equal(new OccurrenceEventAddress(key), OccurrenceEventAddress.ForKey(session, key));
            Assert.Same(session.RetainedEvents.Find(key), session.RetainedRoleEntry(key));
        }

        var history = session.CurrentHistory;
        var boundary = history.FindLastIndex(value => value is CampaignNativeEndOfTurnV55);
        if (boundary < 0)
        {
            Assert.Null(session.SuccessorRepeat);
            return;
        }

        var turn = ((CampaignNativeEndOfTurnV55)history[boundary]).NextGameTurn;
        var roles = history.Skip(boundary + 1).OfType<CampaignNativeSecondReserveV43>()
            .Select(reserve => reserve.PositionId).Distinct().ToArray();
        if (roles.Length == 0)
        {
            Assert.Null(session.SuccessorRepeat);
            return;
        }
        const string first = "land.position.operation-1.first-player.reserve-designation";
        const string second = "land.position.operation-1.second-player.reserve-designation";
        Assert.Equal(roles.Length == 1 ? new[] { first } : new[] { first, second }, roles);
        foreach (var role in roles)
        {
            var start = history.FindLastIndex(value => value is CampaignNativeSecondReserveV43 reserve && reserve.PositionId == role);
            var block = history.Skip(start + 1).TakeWhile(value => value is not CampaignNativeSecondReserveV43).ToArray();
            AssertSlot(CheckpointKey.TurnSuccessorSelection, block.OfType<CampaignNativeSecondCombatDecisionV47>().SingleOrDefault());
            AssertSlot(CheckpointKey.TurnSuccessorBreakdown, block.OfType<CampaignNativeSecondBreakdownV46>().SingleOrDefault());

            void AssertSlot(CheckpointKey key, object? expected)
            {
                var address = new OccurrenceEventAddress(key, turn, role);
                var entry = session.RetainedEvents.Find(address);
                Assert.Same(expected, entry?.Event);
                if (role != roles[^1]) return;
                Assert.Equal(address, OccurrenceEventAddress.ForKey(session, key));
                Assert.Same(entry, session.RetainedRoleEntry(key));
            }
        }

        var lastReserve = history.FindLastIndex(value => value is CampaignNativeSecondReserveV43);
        var tail = history.Skip(lastReserve + 1).ToArray();
        var anchor = Array.FindIndex(tail, value => value is CampaignNativeCycleControlV28 { Choice: CampaignNativeCycleControlChoiceV28.Repeat });
        var active = anchor >= 0 && !tail.Any(value => value is CampaignNativeInitiativeDeclarationV49);
        var retained = session.RetainedEvents.Find(new OccurrenceEventAddress(CheckpointKey.TurnSuccessorRepeat, turn, roles[^1]));
        if (anchor >= 0)
        {
            var state = Assert.IsType<SuccessorRepeatState>(retained?.State);
            Assert.Same(tail[anchor], state.AnchorControl);
            var events = tail.Skip(anchor + 1).TakeWhile(value => value is not CampaignNativeInitiativeDeclarationV49);
            Assert.Equal(events, state.Runtime.Events);
        }
        Assert.Same(active ? retained!.State : null, session.SuccessorRepeat);
        OccurrenceAssaultOwnership.Select(session, OccurrenceAssaultSelection.PostCombatRead, out var selected);
        Assert.Same(active ? ((SuccessorRepeatState)retained!.State!).Runtime : null, selected);
    }
}
