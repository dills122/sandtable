using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Rules;

namespace Cna.Core.Tests.Exercises.Sequencing;

internal static class ReleaseControlEquivalenceAssertions
{
    private static readonly string ActionId = "sha256:" + new string('0', 64);

    internal static void AssertEquivalent(ExerciseSession session, string detail)
    {
        var release = Query("QueryNativeReserveReleaseState",
            () => LegacyReleaseControlOracle.QueryNativeReserveReleaseState(session),
            () => CampaignExercises.QueryNativeReserveReleaseState(session));
        Query("QueryPendingNativeCycleControl",
            () => LegacyReleaseControlOracle.QueryPendingNativeCycleControl(session),
            () => CampaignExercises.QueryPendingNativeCycleControl(session));
        var audience = release?.ActingSide == LandSide.Axis ? CampaignActionAudience.Axis : CampaignActionAudience.Commonwealth;
        var wrongAudience = audience == CampaignActionAudience.Axis ? CampaignActionAudience.Commonwealth : CampaignActionAudience.Axis;
        var pending = release is { Completed: false } && release.StateVersion == session.CurrentContacts.AuthorityVersion
            ? release.Pending(session.Context) : [];
        foreach (var member in pending)
            foreach (var choice in member.Choices)
                Choice(audience, member.ElementId, choice);
        Choice(audience, "unknown-element", CampaignReserveReleaseChoice.ReleaseI);
        if (pending.Count != 0)
            Choice(wrongAudience, pending[0].ElementId, pending[0].Choices[0]);

        Step("CompleteNativeReserveRelease",
            () => LegacyReleaseControlOracle.CompleteNativeReserveRelease(session),
            () => CampaignExercises.CompleteNativeReserveRelease(session));
        Step("TimeoutNativeReserveRelease",
            () => LegacyReleaseControlOracle.TimeoutNativeReserveRelease(session, null, -1, -1, -1, null, "reserve-release-unavailable"),
            () => CampaignExercises.TimeoutNativeReserveRelease(session, null, -1, -1, -1, null, "reserve-release-unavailable"));
        Step("TimeoutNativeCycleControl",
            () => LegacyReleaseControlOracle.TimeoutNativeCycleControl(session, null, -1, -1, -1, null, "cycle-control-unavailable"),
            () => CampaignExercises.TimeoutNativeCycleControl(session, null, -1, -1, -1, null, "cycle-control-unavailable"));
        foreach (var choice in Enum.GetValues<CampaignNativeCycleControlChoiceV28>())
            foreach (var owner in new[] { audience, wrongAudience })
                Step($"SubmitNativeCycleControl/{owner}/{choice}",
                    () => LegacyReleaseControlOracle.SubmitNativeCycleControl(session, owner, choice, ActionId),
                    () => CampaignExercises.SubmitNativeCycleControl(session, owner, choice, ActionId));

        void Choice(CampaignActionAudience owner, string element, CampaignReserveReleaseChoice choice) =>
            Step($"SubmitNativeReserveReleaseChoice/{owner}/{element}/{choice}",
                () => LegacyReleaseControlOracle.SubmitNativeReserveReleaseChoice(session, owner, element, choice, ActionId),
                () => CampaignExercises.SubmitNativeReserveReleaseChoice(session, owner, element, choice, ActionId));

        CampaignNativeReserveReleaseStateV27? Query(string method,
            Func<CampaignNativeReserveReleaseStateV27> old, Func<CampaignNativeReserveReleaseStateV27> current)
        {
            CampaignNativeReserveReleaseStateV27? expected = null, actual = null;
            var oldError = Record.Exception(() => expected = old());
            var newError = Record.Exception(() => actual = current());
            Assert.True(oldError?.GetType() == newError?.GetType() && oldError?.Message == newError?.Message,
                $"{detail}/{method}: old={oldError}, new={newError}");
            if (expected is not null)
            {
                Assert.NotNull(actual);
                AssertBytes(method, "release", expected.SerializeCanonical(), actual.SerializeCanonical());
                Assert.Equal(expected.ReleaseEventHash, actual.ReleaseEventHash);
            }
            return expected;
        }

        void Step(string method, Func<ExerciseStepResult> old, Func<ExerciseStepResult> current)
        {
            var expected = old();
            var actual = current();
            Assert.True(expected.RejectionReason == actual.RejectionReason && expected.IsAccepted == actual.IsAccepted,
                $"{detail}/{method}: old={expected.RejectionReason}, new={actual.RejectionReason}");
            if (!expected.IsAccepted) return;
            var left = expected.Evidence!;
            var right = actual.Evidence!;
            AssertBytes(method, "receipt", CampaignActionAcceptanceReceiptSerializer.Serialize(left.Receipt), CampaignActionAcceptanceReceiptSerializer.Serialize(right.Receipt));
            AssertBytes(method, "event", Assert.Single(left.EventRecords), Assert.Single(right.EventRecords));
            AssertBytes(method, "evidence snapshot", left.SnapshotCheckpoint, right.SnapshotCheckpoint);
            AssertBytes(method, "successor snapshot", CampaignCurrentSnapshotSerializer.Serialize(expected.SuccessorSession!.CurrentSnapshot, session.Context),
                CampaignCurrentSnapshotSerializer.Serialize(actual.SuccessorSession!.CurrentSnapshot, session.Context));
        }

        void AssertBytes(string method, string field, byte[] old, byte[] current)
        {
            if (!old.AsSpan().SequenceEqual(current))
                Assert.Fail($"{detail}/{method}/{field}: old={Convert.ToHexString(old)} new={Convert.ToHexString(current)}");
        }
    }
}
