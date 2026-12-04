using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Hosting;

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
