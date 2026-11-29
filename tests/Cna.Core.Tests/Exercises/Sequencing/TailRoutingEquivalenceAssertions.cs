using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Exercises.Sequencing;
using Cna.Core.Hosting;
using Cna.Core.Visibility;

namespace Cna.Core.Tests.Exercises.Sequencing;

internal static class TailRoutingEquivalenceAssertions
{
    private static readonly string ActionId = "sha256:" + new string('0', 64);

    internal static void AssertEquivalent(ExerciseSession session, string detail)
    {
        Assert.Same(LegacyTailRoutingOracle.CurrentRepeatAssault(session), session.CurrentRepeatAssault);
        Assert.Same(LegacyTailRoutingOracle.ActiveThirdStageAssault(session), session.ActiveThirdStageAssault);
        Assert.Same(LegacyTailRoutingOracle.FirstSideRepeatAssault(session), OccurrenceAssaultOwnership.LegacyRepeat(session));
        Query("post-combat", () => LegacyTailRoutingOracle.QueryPostCombatPassSource(session),
            () => CampaignExercises.QueryPostCombatPassSource(session), value => CampaignCurrentEventSerializer.Serialize(value, session.Context));
        Query("truck-convoy", () => LegacyTailRoutingOracle.QueryTruckConvoyPassSource(session),
            () => CampaignExercises.QueryTruckConvoyPassSource(session), value =>
                [.. value.Release.SerializeCanonical(), .. value.Control.SerializeCanonical()]);
        foreach (var audience in Enum.GetValues<CampaignActionAudience>())
        {
            Step($"post-combat/{audience}", () => LegacyTailRoutingOracle.SubmitPostCombatPass(session, audience, ActionId),
                () => CampaignExercises.SubmitPostCombatPass(session, audience, ActionId));
            Step($"truck-convoy/{audience}", () => LegacyTailRoutingOracle.SubmitTruckConvoyPass(session, audience, ActionId),
                () => CampaignExercises.SubmitTruckConvoyPass(session, audience, ActionId));
        }

        // Probe the shared writer at every prefix, including before opening and after
        // finishing. Also replay the actual head where a predecessor was retained.
        Writer(session, new object(), session.CurrentContacts, "invalid-event");
        if (session.ReconstructionCheckpoint?.Predecessor is { } predecessor && session.CurrentHistory.Count != 0)
            Writer(predecessor, session.CurrentHistory[^1], session.CurrentContacts, "head-event");

        void Query<T>(string name, Func<T> old, Func<T> current, Func<T, byte[]> serialize)
        {
            T expected = default!, actual = default!;
            var oldError = Record.Exception(() => expected = old());
            var newError = Record.Exception(() => actual = current());
            AssertErrors(name, oldError, newError);
            if (oldError is null)
                AssertBytes(name, serialize(expected), serialize(actual));
        }

        void Step(string name, Func<ExerciseStepResult> old, Func<ExerciseStepResult> current)
        {
            var expected = old();
            var actual = current();
            Assert.True(expected.IsAccepted == actual.IsAccepted && expected.RejectionReason == actual.RejectionReason,
                $"{detail}/{name}: old={expected.RejectionReason}, new={actual.RejectionReason}");
            if (!expected.IsAccepted) return;
            var left = expected.Evidence!;
            var right = actual.Evidence!;
            AssertBytes(name + "/receipt", CampaignActionAcceptanceReceiptSerializer.Serialize(left.Receipt), CampaignActionAcceptanceReceiptSerializer.Serialize(right.Receipt));
            AssertBytes(name + "/event", Assert.Single(left.EventRecords), Assert.Single(right.EventRecords));
            AssertBytes(name + "/evidence", left.SnapshotCheckpoint, right.SnapshotCheckpoint);
            Successor(name, expected.SuccessorSession!, actual.SuccessorSession!);
        }

        void Writer(ExerciseSession source, object campaignEvent, CampaignContactJournal contacts, string name)
        {
            ExerciseSession? expected = null, actual = null;
            var oldError = Record.Exception(() => expected = LegacyTailRoutingOracle.WithRepeatAssaultEvent(source, campaignEvent, contacts));
            var newError = Record.Exception(() => actual = source.WithRepeatAssaultEvent(campaignEvent, contacts));
            AssertErrors(name, oldError, newError);
            if (expected is not null)
                Successor(name, expected, Assert.IsType<ExerciseSession>(actual));
        }

        void Successor(string name, ExerciseSession expected, ExerciseSession actual)
        {
            AssertBytes(name + "/snapshot", CampaignCurrentSnapshotSerializer.Serialize(expected.CurrentSnapshot, expected.Context),
                CampaignCurrentSnapshotSerializer.Serialize(actual.CurrentSnapshot, actual.Context));
            Assert.Equal(expected.CurrentHistory.Count, actual.CurrentHistory.Count);
            Assert.Equal(expected.CurrentContacts.AuthorityVersion, actual.CurrentContacts.AuthorityVersion);
            Assert.Equal(expected.CurrentContacts.Records.Count, actual.CurrentContacts.Records.Count);
            foreach (var pair in expected.CurrentContacts.Records.Zip(actual.CurrentContacts.Records))
                AssertBytes(name + "/contacts", pair.First, pair.Second);
            foreach (var occurrence in Enum.GetValues<CheckpointOccurrence>())
            {
                var key = new CheckpointKey(occurrence, CheckpointMechanic.Assault);
                var left = expected.RetainedEvents.Find(key);
                var right = actual.RetainedEvents.Find(key);
                Assert.Equal(left is null, right is null);
                if (left is null) continue;
                Assert.Same(left.Predecessor, right!.Predecessor);
                Assert.Equal(left.Event is null, right.Event is null);
                if (left.Event is not null && !ReferenceEquals(left.Event, right.Event))
                    AssertBytes(name + "/retained event", CampaignCurrentEventSerializer.Serialize(left.Event, expected.Context),
                        CampaignCurrentEventSerializer.Serialize(right.Event!, actual.Context));
            }
        }

        void AssertErrors(string name, Exception? old, Exception? current) =>
            Assert.True(old?.GetType() == current?.GetType() && old?.Message == current?.Message,
                $"{detail}/{name}: old={old}, new={current}");

        void AssertBytes(string name, byte[] old, byte[] current) =>
            Assert.True(old.AsSpan().SequenceEqual(current), $"{detail}/{name}: canonical bytes differ");
    }
}
