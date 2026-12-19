using System.IO.Compression;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Rules;
using Cna.Core.Setups;

namespace Cna.Core.Tests.Campaigns;

// Turn 3 A5b architecture follow-up A10 and issue #789: replay of retained accepted history.
//
// Before #784 the initial turn's Stage 2 and Stage 3 first acting side could be offered Repeat at
// Cycle Control, and the Host accepted it (issue #779). #784 narrowed
// CampaignNativeCycleControlV28.SupportsRepeatRole so that Repeat is no longer offered there. These
// two fixtures are complete accepted histories captured from a real Host on main at 452e84fe, each
// ending with that accepted Repeat (V28). They hold accepted canonical records only.
//
// The rule: a narrowed offer refuses NEW offers and submissions; history that was accepted still
// replays byte for byte. Import and replay therefore admit exactly what the pre-#784 predicate
// accepted (AcceptedRepeatRoleBeforeNarrowing), and nothing else does.
public sealed class RetainedInitialTurnRepeatReplayTests
{
    [Theory]
    [InlineData(2, 66ul)]
    [InlineData(3, 83ul)]
    public void RetainedAcceptedRepeatHistoryReplaysByteForByte(int stage, ulong seed)
    {
        var (started, steps, timing) = Capture(stage, seed);
        Assert.Equal(CampaignHostAcceptedStep.ContactCycleControlKind, steps[^1].Kind);
        using (var accepted = JsonDocument.Parse(steps[^1].EventRecords[0]))
            Assert.Equal("Repeat", accepted.RootElement.GetProperty("choice").GetString());

        // The whole capture, including the retained Repeat, re-adjudicates in one import ...
        var whole = CampaignHostAdapter.ImportResumed(started.Session!, steps, timing: timing);
        Assert.True(whole.IsVerified, $"The retained accepted Repeat does not replay: {whole.RejectionReason}");
        // ... and step by step, as a journal that grew one accepted step at a time loads it.
        var session = started.Session!;
        for (var index = 0; index < steps.Length; index++)
        {
            var next = CampaignHostAdapter.ImportResumed(session, [steps[index]], timing: timing);
            Assert.True(next.IsVerified, $"step {index} ({steps[index].Kind}): {next.RejectionReason}");
            session = next.Session!;
        }

        foreach (var replayed in new[] { whole.Session!, session })
        {
            // The replayed history is the capture, record for record.
            var expected = new[] { started.CreationEventBytes! }.Concat(steps.SelectMany(step => step.EventRecords)).ToArray();
            Assert.Equal(expected.Length, replayed.CurrentHistory.Count);
            for (var index = 0; index < expected.Length; index++)
                Assert.Equal(expected[index], CampaignCurrentEventSerializer.Serialize(replayed.CurrentHistory[index], replayed.Context));
            var receipt = CampaignActionAcceptanceReceiptSerializer.DeserializeCanonical(steps[^1].CanonicalReceipt);
            var checkpoint = CampaignExercises.QueryCheckpoint(replayed);
            Assert.Equal(receipt.CommittedStateVersion, checkpoint.StateVersion);
            Assert.Equal($"land.position.operation-{stage}.first-player.movement-and-combat.movement", checkpoint.PositionId);
            // Cold replay from genesis reproduces the same stream and snapshot.
            var cold = CampaignExercises.Reconstruct(replayed);
            Assert.True(cold.IsVerified, cold.FailureReason.ToString());
        }
        var first = CampaignExercises.Reconstruct(whole.Session!);
        var second = CampaignExercises.Reconstruct(session);
        Assert.Equal(first.EventStreamHash, second.EventStreamHash);
        Assert.Equal(first.ReconstructedSnapshotBytes, second.ReconstructedSnapshotBytes);
    }

    [Theory]
    [InlineData(2, 66ul)]
    [InlineData(3, 83ul)]
    public void NewRepeatSubmissionAtTheSameHeadIsStillRefused(int stage, ulong seed)
    {
        var (started, steps, timing) = Capture(stage, seed);
        var prefix = CampaignHostAdapter.ImportResumed(started.Session!, steps[..^1], timing: timing);
        Assert.True(prefix.IsVerified, prefix.RejectionReason.ToString());
        var head = prefix.Session!;
        var checkpoint = CampaignExercises.QueryCheckpoint(head);
        Assert.StartsWith($"land.position.operation-{stage}.first-player.", checkpoint.PositionId);

        // Not offered: the opening advertises Finish only.
        var retained = CampaignActionSubmissionSerializer.DeserializeCanonical(steps[^1].CanonicalCommand);
        var draft = CampaignHostAdapter.QueryNativeCycleControlOwnerDraft(head, retained.Audience);
        using (var visible = JsonDocument.Parse(draft.VisibleBytes))
            Assert.Equal(["Finish"], visible.RootElement.GetProperty("choices").EnumerateArray().Select(choice => choice.GetString()));
        Assert.DoesNotContain(retained.ActionId, draft.PrivateActionIds);

        // Not accepted: the very command the capture recorded, submitted anew, is refused with no event.
        var anew = CampaignHostAdapter.SubmitNativeCycleControl(head, new CampaignActionSubmission(1, checkpoint.CampaignId,
            checkpoint.StateVersion, checkpoint.PositionId, retained.Audience, retained.ActionId));
        Assert.False(anew.IsAccepted);
        Assert.Equal(CampaignActionSubmissionRejectionReason.ActionNotLegal, anew.RejectionReason);
        Assert.Null(anew.SuccessorSession);
        // Nor through the Core entry point that takes the choice directly.
        var direct = CampaignExercises.SubmitNativeCycleControl(head, retained.Audience,
            CampaignNativeCycleControlChoiceV28.Repeat, retained.ActionId);
        Assert.False(direct.IsAccepted);
        Assert.Equal(CampaignActionSubmissionRejectionReason.RuleNotImplemented, direct.RejectionReason);
        // The event factory refuses a new Repeat and admits it only as retained history.
        var release = CampaignExercises.QueryPendingNativeCycleControl(head);
        Assert.False(CampaignNativeCycleControlV28.SupportsRepeatRole(release, head.CurrentHistory));
        Assert.True(CampaignNativeCycleControlV28.AcceptedRepeatRoleBeforeNarrowing(release, head.CurrentHistory));
        Assert.Throws<CampaignRuleNotImplementedException>(() => CampaignNativeCycleControlV28.Create(release, head.Context,
            head.CurrentContacts, CampaignNativeCycleControlChoiceV28.Repeat, head.CurrentHistory));
        // Finish, the option that is offered, is accepted.
        var finish = CampaignHostAdapter.SubmitNativeCycleControl(head, new CampaignActionSubmission(1, checkpoint.CampaignId,
            checkpoint.StateVersion, checkpoint.PositionId, retained.Audience, Assert.Single(draft.PrivateActionIds)));
        Assert.True(finish.IsAccepted, finish.RejectionReason.ToString());
    }

    [Fact]
    public void RetainedAdmissionCoversOnlyWhatWasOnceAccepted()
    {
        // The initial turn's second acting side was never accepted for Repeat (#719), so replay
        // does not admit it either. Checked on the Stage 2 capture's own second-side Cycle Control.
        var (started, steps, timing) = Capture(2, 66);
        var session = started.Session!;
        var checkedHeads = 0;
        foreach (var step in steps[..^1])
        {
            if (step.Kind == CampaignHostAcceptedStep.ContactCycleControlKind)
            {
                var release = CampaignExercises.QueryPendingNativeCycleControl(session);
                if (release.Position.ActorRole == LandActorRole.SecondActingSide)
                {
                    Assert.False(CampaignNativeCycleControlV28.AcceptedRepeatRoleBeforeNarrowing(release, session.CurrentHistory));
                    Assert.False(CampaignNativeCycleControlV28.SupportsRepeatRole(release, session.CurrentHistory));
                    checkedHeads++;
                }
            }
            var next = CampaignHostAdapter.ImportResumed(session, [step], timing: timing);
            Assert.True(next.IsVerified, next.RejectionReason.ToString());
            session = next.Session!;
        }
        Assert.True(checkedHeads > 0, "The capture has no initial-turn second-side Cycle Control.");
    }

    private static (ExerciseStartResult Started, CampaignHostAcceptedStep[] Steps, CampaignDecisionTimingConfigurationV1 Timing)
        Capture(int stage, ulong seed)
    {
        var setup = CampaignSetupSnapshotV6.FromDefinition(Cna1979BreakdownSetupCatalog.Definitions.Single(
            value => value.SetupId == "rules-lab.breakdown.reaction.combat-double-fresh.v1"));
        var started = CampaignHostAdapter.Create(new CampaignCreationRequest(1, "campaign-s3-nonlegacy-repeat",
            Cna1979Ruleset.Manifest.Hash, seed, setup.SetupId, setup.SetupHash, setup.Content.Pack.PackId,
            setup.Content.Pack.Hash, setup.Content.ScenarioId));
        Assert.True(started.IsStarted);
        return (started, Load(stage, seed), Timing(setup.Content.Pack.Hash));
    }

    private static CampaignHostAcceptedStep[] Load(int stage, ulong seed)
    {
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, "Campaigns", "Fixtures",
            $"retained-initial-turn-repeat-stage{stage}-seed{seed}.json.gz"));
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var json = JsonDocument.Parse(gzip);
        return json.RootElement.GetProperty("rows").Deserialize<string?[][]>()!.Select(row => new CampaignHostAcceptedStep(
            Convert.FromBase64String(row[2]!), [Convert.FromBase64String(row[3]!)], Convert.FromBase64String(row[4]!),
            Convert.FromBase64String(row[5]!), row[0]!, row[1])).ToArray();
    }

    // The timing the capturing Host pinned (30 s budgets, as in the Host test fixture).
    private static CampaignDecisionTimingConfigurationV1 Timing(string contentHash) =>
        new("rules-lab.campaign-timing.1", Cna1979Ruleset.Manifest.Hash, contentHash,
            [new("custody", 30_000, "leave-unguarded"), new("cycle-control", 30_000, "finish-phase"),
                new("force-assignment", 30_000, "cancel-incomplete-voluntary-round"),
                new("rba", 30_000, "cancel-without-decline"), new("reserve-release", 30_000, "convert-unresolved-i-retain-ii"),
                new("retreat", 30_000, "refuse-retreat"), new("selection", 30_000, "no-selection")]);
}
