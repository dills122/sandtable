using System.IO.Compression;
using System.Text.Json;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Rules;
using Cna.Core.Setups;

namespace Cna.Core.Tests.Campaigns;

// Turn 3 A5b architecture follow-up A10: replay of retained accepted history.
//
// Before #784 the initial turn's Stage 2 and Stage 3 first acting side could be offered Repeat at
// Cycle Control, and the Host accepted it (issue #779). #784 narrowed
// CampaignNativeCycleControlV28.SupportsRepeatRole so that Repeat is no longer OFFERED there. These
// two fixtures are complete accepted histories captured from a real Host on main at 452e84fe, each
// ending with that accepted Repeat (V28). They hold accepted canonical records only.
//
// A10 asks that such retained accepted history still replays: a narrowed offer may refuse NEW
// submissions, not history that was accepted. On main that does not hold today (issue #789): the
// replay path reads the same narrowed predicate through V28.Create, so the retained Repeat is refused.
// This test pins exactly that, as a tracked expectation, and proves the rest of each history replays.
// When #789 is decided, change the last two assertions to the owner's ruling.
public sealed class RetainedInitialTurnRepeatReplayTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(2, 66ul)]
    [InlineData(3, 83ul)]
    public void RetainedHistoryReplaysToTheAcceptedRepeatWhichIssue789Refuses(int stage, ulong seed)
    {
        var steps = Load(stage, seed);
        var setup = CampaignSetupSnapshotV6.FromDefinition(Cna1979BreakdownSetupCatalog.Definitions.Single(
            value => value.SetupId == "rules-lab.breakdown.reaction.combat-double-fresh.v1"));
        var started = CampaignHostAdapter.Create(new CampaignCreationRequest(1, "campaign-s3-nonlegacy-repeat",
            Cna1979Ruleset.Manifest.Hash, seed, setup.SetupId, setup.SetupHash, setup.Content.Pack.PackId,
            setup.Content.Pack.Hash, setup.Content.ScenarioId));
        Assert.True(started.IsStarted);
        var timing = Timing(setup.Content.Pack.Hash);

        // Everything up to the Cycle Control head replays.
        var prefix = CampaignHostAdapter.ImportResumed(started.Session!, steps[..^1], timing: timing);
        Assert.True(prefix.IsVerified, $"prefix: {prefix.RejectionReason}");
        Assert.StartsWith($"land.position.operation-{stage}.first-player.",
            CampaignExercises.QueryCheckpoint(prefix.Session!).PositionId);
        Assert.Equal(CampaignHostAcceptedStep.ContactCycleControlKind, steps[^1].Kind);
        using (var accepted = JsonDocument.Parse(steps[^1].EventRecords[0]))
            Assert.Equal("Repeat", accepted.RootElement.GetProperty("choice").GetString());

        Assert.True(CampaignExercises.Reconstruct(prefix.Session!).IsVerified);

        var whole = CampaignHostAdapter.ImportResumed(started.Session!, steps, timing: timing);
        output.WriteLine($"stage {stage} seed {seed}: {steps.Length} steps; whole history verified={whole.IsVerified} reason={whole.RejectionReason}");
        // Tracked expectation, issue #789: the retained accepted Repeat is refused on replay. When this
        // fails, the history replays again; replace these two lines by
        //   Assert.True(whole.IsVerified); Assert.True(CampaignExercises.Reconstruct(whole.Session!).IsVerified);
        // or keep them and record the owner's pin-only ruling in the header.
        Assert.False(whole.IsVerified, "Issue #789 no longer reproduces: the retained accepted Repeat replays. Update this test.");
        Assert.Equal(CampaignHostImportRejectionReason.InvalidStep, whole.RejectionReason);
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
