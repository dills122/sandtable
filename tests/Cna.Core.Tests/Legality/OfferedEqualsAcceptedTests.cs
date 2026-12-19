using System.IO.Compression;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Legality;
using Cna.Core.Rules;
using Cna.Core.Setups;

namespace Cna.Core.Tests.Legality;

// Single-source legality, issue #726, slice L0: the generic "offered equals accepted" property.
//
// Each fixture is the complete accepted history of one campaign walked through the real Host (grain
// and durable journal): every owner decision and every System continuation, as canonical bytes. The
// test re-adjudicates that history step by step. At every head where the Host accepted an owner
// decision it derives what is advertised to BOTH seats, the same way the Host's open-for-seat
// discovery does, and then, on forks of that head (Core sessions are immutable values):
//
//   P1  submits EVERY option of EVERY advertised opening; each must be accepted            (I1, I3)
//   P2  submits a forged id, the other seat's id and a stale version; each must be refused  (I2)
//   P3  lets an open Combat Selection round time out and runs the slot-resolved no-attack
//       continuation the journal runs; the timeout sibling must complete                    (I4)
//   P5  reconstructs sampled successors from their history                                  (I7)
//
// and requires that the decision the Host actually accepted there was itself advertised (the
// "accepted implies offered" half). A recorded history cannot dead-end, so the no-dead-end property
// (I5) belongs to the live soak (tools/Cna.LoadHarness/soak.py), which walks the Host over HTTP.
//
// A finding is a real defect of the "advertised but refused" class. Do not weaken the property to
// pass: fix the defect, or record it in KnownGaps with its issue.
//
// New decision sites are covered by recording a fixture that reaches them:
//   dotnet build tools/Cna.LoadHarness/Cna.LoadHarness.csproj -c Release -m:1
//   dotnet artifacts/bin/Cna.LoadHarness/release/Cna.LoadHarness.dll --record-legality-fixture \
//     wells-v2 66 game-end advance 700 tests/Cna.Core.Tests/Legality/Fixtures/legality-walk-<key>.json.gz
// and adding <key> as an InlineData row below.
public sealed class OfferedEqualsAcceptedTests(ITestOutputHelper output)
{
    /// <summary>
    /// A known, tracked violation on one fixture. <paramref name="Issue"/> is required. The entry is an
    /// expectation in both directions: its finding is tolerated, and the test fails when the finding
    /// stops reproducing, so the entry is removed with the fix. It must never name a fixture of the
    /// Technical Preview setup (Race to the Wells v2): a finding there is a release blocker.
    /// </summary>
    private sealed record KnownGap(string Fixture, string Kind, string Stage, string PositionPrefix, string Issue, string Reason);

    // Fixture keys are short on purpose: xUnit truncates a string argument at 50 characters in the row
    // name, and the CI planner requires every row name to be unique.
    private const string StageTwoRepeatFixture = "combat-double-fresh-66-stage2-first-side-repeat";
    private const string StageThreeRepeatFixture = "combat-double-fresh-83-stage3-first-side-repeat";
    private const string ContactLabWalkFixture = "contact-lab-110-random";

    private static readonly KnownGap[] KnownGaps =
    [
        new(ContactLabWalkFixture, "selection-timeout-sibling-failed", "repeat-combat-selection",
            "land.position.operation-1.first-player.movement-and-combat.combat.position-determination", "#781",
            "A later-turn repeated Combat Selection has a round binding, but Core refuses its timeout."),
    ];

    private const string PreviewSetupId = "tp.race-to-the-wells.v2";

    private sealed record Finding(string Kind, int Row, string Position, string Audience, string Stage, string Element, string Detail)
    {
        public override string ToString() => $"[{Kind}] row {Row} at {Position}: {Audience} {Stage}/{Element}: {Detail}";
    }

    private sealed record Fixture(string SetupId, ulong Seed, string CampaignId, string? Status, string?[][] Rows);

    private sealed record Advertised(CampaignActionAudience Audience, OwnerDecisionRow Row, string Element, OwnerDecisionDraft Draft);

    private static readonly CampaignActionAudience[] Seats = [CampaignActionAudience.Axis, CampaignActionAudience.Commonwealth];

    private const int ReconstructEvery = 4;

    [Theory]
    // Recorded for this test by the load harness (see the header). The first is a complete game:
    // Race to the Wells v2 from creation to the terminal result at the end of Turn 3.
    [InlineData("wells-v2-66-advance")]
    [InlineData("wells-v2-100-random")]
    [InlineData(ContactLabWalkFixture)]
    // The two histories of issue #779, cut at the Cycle Control where Repeat used to be offered and,
    // once accepted, left nothing to decide. See RepeatIsNotOfferedWhereNoRepeatedCycleCanOpen.
    [InlineData(StageTwoRepeatFixture)]
    [InlineData(StageThreeRepeatFixture)]
    // Private canonical prefixes captured for #713 on the contact lab (see CampaignOfferAcceptanceTests).
    [InlineData("contact-lab-offer-cut-110")]
    [InlineData("contact-lab-offer-cut-130")]
    [InlineData("contact-lab-offer-cut-131")]
    [InlineData("contact-lab-offer-cut-132")]
    public void EveryAdvertisedOptionIsAcceptedAtEveryRecordedDecision(string fixtureKey)
    {
        var path = FixturePath(fixtureKey);
        var fixture = Load(path);
        var setup = CampaignSetupSnapshotV6.FromDefinition(
            Cna1979BreakdownSetupCatalog.Definitions.Single(value => value.SetupId == fixture.SetupId));
        var started = CampaignHostAdapter.Create(new CampaignCreationRequest(1, fixture.CampaignId, Cna1979Ruleset.Manifest.Hash,
            fixture.Seed, setup.SetupId, setup.SetupHash, setup.Content.Pack.PackId, setup.Content.Pack.Hash, setup.Content.ScenarioId));
        Assert.True(started.IsStarted);
        var timing = Timing(setup.Content.Pack.Hash);
        var session = started.Session!;
        var findings = new List<Finding>();
        var stages = new SortedDictionary<string, int>(StringComparer.Ordinal);
        int heads = 0, options = 0, reconstructed = 0, timeouts = 0;
        for (var index = 0; index < fixture.Rows.Length; index++)
        {
            var row = fixture.Rows[index];
            var step = new CampaignHostAcceptedStep(Convert.FromBase64String(row[2]!), [Convert.FromBase64String(row[3]!)],
                Convert.FromBase64String(row[4]!), Convert.FromBase64String(row[5]!), row[0]!, row[1]);
            // An accepted step with an acting element is an owner decision; the rest are System steps.
            if (row[1] is { } actingElement)
            {
                heads++;
                var counts = CheckHead(session, step, actingElement, index, heads % ReconstructEvery == 0, timing, findings, stages);
                options += counts.Options;
                reconstructed += counts.Reconstructed;
                timeouts += counts.Timeouts;
            }
            var next = CampaignHostAdapter.ImportResumed(session, [step], timing: timing);
            Assert.True(next.IsVerified, $"{path} row {index} ({step.Kind}): {next.RejectionReason}");
            session = next.Session!;
        }
        // P4 at the tail of a complete walk: the Host finished every continuation of the last accepted
        // step, so the final head must offer a decision to a seat, have a System step to run, or carry
        // the scenario's explicit terminal result.
        // (The #713 prefixes are cuts taken mid-continuation, so their tails are not decision heads.)
        var terminal = CampaignHostAdapter.QueryTerminal(session);
        if (fixture.Status is not null)
        {
            Assert.Equal(fixture.Status == "game-end", terminal is not null);
            var position = CampaignExercises.QueryCheckpoint(session).PositionId;
            var system = CampaignHostAdapter.QuerySystem(session);
            if (Discover(session, fixture.Rows.Length, position, findings).Count == 0
                && terminal is null
                && CampaignHostAdapter.TryCompleteStageEntrySystemStep(session) is null
                && !(system.IsSuccessful && system.ActionSet is { Candidates.Count: > 0 }))
                findings.Add(new("dead-end-after-accepted-decision", fixture.Rows.Length, position, "-",
                    fixture.Rows.Last(row => row[1] is not null)[0]!, "-",
                    $"no opening is advertised to either seat and no System step is pending; "
                    + $"catalog candidates: [{string.Join(", ", CampaignOpenSeatCatalog.CandidatesFor(session).Stages)}]"));
        }
        if (terminal is not null) output.WriteLine($"{path}: the walk ends at the scenario's terminal result.");
        output.WriteLine($"{path}: {fixture.Rows.Length} accepted steps, {heads} owner decisions, {options} options submitted, "
            + $"{reconstructed} successors reconstructed, {timeouts} Selection timeout siblings.");
        output.WriteLine("Advertised openings: " + string.Join(", ", stages.Select(pair => $"{pair.Key}={pair.Value}")));
        foreach (var finding in findings) output.WriteLine(finding.ToString());
        bool Tracks(KnownGap gap, Finding finding) => gap.Fixture == fixtureKey && gap.Kind == finding.Kind
            && gap.Stage == finding.Stage && finding.Position.StartsWith(gap.PositionPrefix, StringComparison.Ordinal);
        var untracked = findings.Where(finding => !KnownGaps.Any(gap => Tracks(gap, finding))).ToArray();
        Assert.True(untracked.Length == 0, $"{path}: {untracked.Length} untracked legality finding(s):\n"
            + string.Join('\n', untracked.Take(25).Select(finding => finding.ToString())));
        foreach (var gap in KnownGaps.Where(gap => gap.Fixture == fixtureKey))
            Assert.True(findings.Any(finding => Tracks(gap, finding)),
                $"{path}: known gap {gap.Issue} ({gap.Kind} at {gap.PositionPrefix}) no longer reproduces. Remove its KnownGaps entry.");
        Assert.True(heads > 0 && options > heads, $"{path}: vacuous run ({heads} decisions, {options} options).");
    }

    // Issue #779, fixed on main: at the initial turn's Stage 2 and Stage 3 first acting side, Cycle
    // Control offered Repeat, accepted it, and then advertised nothing to either seat. These fixtures
    // end at that Cycle Control. Repeat must not be offered there for as long as no repeated cycle can
    // open; the theory above separately requires every option that is offered to be accepted.
    [Theory]
    [InlineData(StageTwoRepeatFixture, "land.position.operation-2.first-player.")]
    [InlineData(StageThreeRepeatFixture, "land.position.operation-3.first-player.")]
    public void RepeatIsNotOfferedWhereNoRepeatedCycleCanOpen(string fixtureKey, string positionPrefix)
    {
        var fixture = Load(FixturePath(fixtureKey));
        var setup = CampaignSetupSnapshotV6.FromDefinition(
            Cna1979BreakdownSetupCatalog.Definitions.Single(value => value.SetupId == fixture.SetupId));
        var started = CampaignHostAdapter.Create(new CampaignCreationRequest(1, fixture.CampaignId, Cna1979Ruleset.Manifest.Hash,
            fixture.Seed, setup.SetupId, setup.SetupHash, setup.Content.Pack.PackId, setup.Content.Pack.Hash, setup.Content.ScenarioId));
        var steps = fixture.Rows.Select(row => new CampaignHostAcceptedStep(Convert.FromBase64String(row[2]!),
            [Convert.FromBase64String(row[3]!)], Convert.FromBase64String(row[4]!), Convert.FromBase64String(row[5]!), row[0]!, row[1])).ToArray();
        var imported = CampaignHostAdapter.ImportResumed(started.Session!, steps, timing: Timing(setup.Content.Pack.Hash));
        Assert.True(imported.IsVerified, imported.RejectionReason.ToString());
        var head = imported.Session!;
        Assert.StartsWith(positionPrefix, CampaignExercises.QueryCheckpoint(head).PositionId);
        var control = Assert.Single(Discover(head, steps.Length, positionPrefix, []), entry => entry.Row.Kind == DecisionKind.CycleControl);
        using var visible = JsonDocument.Parse(control.Draft.VisibleBytes);
        var choices = visible.RootElement.GetProperty("choices").EnumerateArray().Select(choice => choice.GetString()).ToArray();
        Assert.Equal(["Finish"], choices);
        Assert.Single(control.Draft.ActionIds);
    }

    [Fact]
    public void KnownGapsNameAnIssueAndStayOffThePreviewPath()
    {
        foreach (var gap in KnownGaps)
        {
            Assert.Matches(@"^#\d+$", gap.Issue);
            Assert.False(string.IsNullOrWhiteSpace(gap.Reason));
            Assert.True(Load(FixturePath(gap.Fixture)).SetupId != PreviewSetupId,
                $"{gap.Issue}: a finding on the Technical Preview path is a blocker, not a known gap.");
        }
    }

    private static (int Options, int Reconstructed, int Timeouts) CheckHead(ExerciseSession session, CampaignHostAcceptedStep recorded,
        string actingElement, int index, bool reconstruct, CampaignDecisionTimingConfigurationV1 timing, List<Finding> findings,
        SortedDictionary<string, int> stages)
    {
        var checkpoint = CampaignExercises.QueryCheckpoint(session);
        var position = checkpoint.PositionId;
        var advertised = Discover(session, index, position, findings);
        foreach (var entry in advertised)
            stages[entry.Row.OpeningStage] = stages.GetValueOrDefault(entry.Row.OpeningStage) + 1;

        // The decision the Host accepted here must itself have been advertised.
        var command = CampaignActionSubmissionSerializer.DeserializeCanonical(recorded.CanonicalCommand);
        var taken = advertised.Where(entry => entry.Audience == command.Audience && entry.Element == actingElement
            && (entry.Row.AcceptedStepKind == recorded.Kind
                || entry.Row.OpeningStage == "reaction" && recorded.Kind == OwnerDecisionTable.NativeReactionAcceptedStepKind)).ToArray();
        if (taken.Length != 1 || !taken[0].Draft.ActionIds.Contains(command.ActionId))
            findings.Add(new("accepted-decision-was-not-advertised", index, position, command.Audience.ToString(), recorded.Kind, actingElement,
                $"advertised: [{string.Join(", ", advertised.Select(entry => $"{entry.Audience} {entry.Row.OpeningStage}/{entry.Element}"))}]"));

        int options = 0, reconstructed = 0, timeouts = 0;
        var replayed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in advertised)
        {
            var count = entry.Draft.ActionIds.Count;
            for (var option = 0; option < count; option++)
            {
                options++;
                var submission = new CampaignActionSubmission(1, checkpoint.CampaignId, checkpoint.StateVersion, position,
                    entry.Audience, entry.Draft.ActionIds[option]);
                ExerciseStepResult outcome;
                try { outcome = entry.Row.Submit(session, submission, entry.Element); }
                catch (Exception error) when (error is ArgumentException or InvalidOperationException)
                {
                    // P1: an advertised option must not throw.
                    findings.Add(new("offered-option-threw", index, position, entry.Audience.ToString(), entry.Row.OpeningStage, entry.Element,
                        $"option {option + 1}/{count} {Describe(entry.Draft.VisibleBytes, option, count)}: {error.GetType().Name}: {error.Message}"));
                    continue;
                }
                if (!outcome.IsAccepted || outcome.SuccessorSession is not { } successor)
                {
                    // P1: advertised, submitted from the unchanged opening, refused.
                    findings.Add(new("offered-option-refused", index, position, entry.Audience.ToString(), entry.Row.OpeningStage, entry.Element,
                        $"option {option + 1}/{count} {Describe(entry.Draft.VisibleBytes, option, count)}: {outcome.RejectionReason}"));
                    continue;
                }
                // P5, sampled: the first accepted option of each advertised stage, at every fourth decision.
                // Reconstruction replays the whole history, so its cost grows with the walk.
                if (!reconstruct || !replayed.Add(entry.Row.OpeningStage)) continue;
                reconstructed++;
                var replay = CampaignExercises.Reconstruct(successor);
                if (!replay.IsVerified)
                    findings.Add(new("successor-not-reconstructable", index, position, entry.Audience.ToString(), entry.Row.OpeningStage,
                        entry.Element, $"option {option + 1}/{count}: {replay.FailureReason}"));
            }

            // P2: an id that was never offered, an offered id from the other seat, and a stale version.
            var offered = entry.Draft.ActionIds[0];
            var forged = offered[..^1] + (offered[^1] == '0' ? '1' : '0');
            var other = entry.Audience == CampaignActionAudience.Axis ? CampaignActionAudience.Commonwealth : CampaignActionAudience.Axis;
            (string Label, CampaignActionSubmission Submission)[] wrong =
            [
                ("forged id", new(1, checkpoint.CampaignId, checkpoint.StateVersion, position, entry.Audience, forged)),
                ("other seat", new(1, checkpoint.CampaignId, checkpoint.StateVersion, position, other, offered)),
                ("stale version", new(1, checkpoint.CampaignId, checkpoint.StateVersion - 1, position, entry.Audience, offered)),
            ];
            foreach (var (label, submission) in wrong)
            {
                if (label == "forged id" && entry.Draft.ActionIds.Contains(forged)) continue;
                try
                {
                    if (entry.Row.Submit(session, submission, entry.Element).IsAccepted)
                        findings.Add(new("unoffered-submission-accepted", index, position, entry.Audience.ToString(),
                            entry.Row.OpeningStage, entry.Element, label));
                }
                catch (Exception error) when (error is ArgumentException or InvalidOperationException)
                {
                    // Refused by exception: no event was produced.
                }
            }
        }

        // P3: while a seat is offered a Combat Selection its round is collecting; the round's timeout
        // sibling must complete from this same head.
        if (advertised.Any(entry => entry.Row.Kind is DecisionKind.CombatSelection or DecisionKind.RepeatCombatSelection))
        {
            timeouts++;
            if (SelectionTimeoutSibling(session, timing) is { } problem)
                findings.Add(new("selection-timeout-sibling-failed", index, position, "System",
                    advertised.First(entry => entry.Row.Kind is DecisionKind.CombatSelection or DecisionKind.RepeatCombatSelection).Row.OpeningStage,
                    "-", problem));
        }
        return (options, reconstructed, timeouts);
    }

    // The Host's open-for-seat discovery, on the decision table: the catalog's candidate stages (every
    // stage on the pre-#394 chain), probed per fixed key or per owned element; a stage whose draft
    // has at least one option is advertised.
    private static List<Advertised> Discover(ExerciseSession session, int index, string position, List<Finding> findings)
    {
        var candidates = CampaignOpenSeatCatalog.CandidatesFor(session);
        var rows = candidates.IsLegacyChain ? OwnerDecisionTable.Rows : candidates.Stages.Select(stage =>
            OwnerDecisionTable.FindByOpeningStage(stage) ?? throw new InvalidOperationException($"Stage '{stage}' has no decision table row.")).ToArray();
        var advertised = new List<Advertised>();
        foreach (var seat in Seats)
        {
            var owned = CampaignOpenSeatCatalog.OwnedElementIds(session, seat);
            foreach (var row in rows)
            {
                foreach (var element in row.ElementKey is { } key ? [key] : owned)
                {
                    try
                    {
                        var draft = row.QueryDraft(session, seat, element);
                        if (draft.ActionIds.Count > 0) advertised.Add(new(seat, row, element, draft));
                    }
                    catch (CampaignHostAdapter.CampaignReactionWindowRuleNotImplementedException error)
                    {
                        // I3: an open decision the engine cannot play is advertised with an explicit marker.
                        // None is expected on a history the Host completed.
                        findings.Add(new("opening-marked-rule-not-implemented", index, position, seat.ToString(), row.OpeningStage, element, error.Message));
                    }
                    catch (Exception error) when (error is ArgumentException or InvalidOperationException)
                    {
                        // Not open at this head for this seat and element.
                    }
                }
            }
        }
        return advertised;
    }

    // What the journal does when a Selection round's deadline passes: the Core timeout event, then the
    // no-attack continuation chosen by the current slot. The slot's two facts come from the slot table,
    // which the architecture parity tests hold equal to the journal's own membership lists.
    private static string? SelectionTimeoutSibling(ExerciseSession session, CampaignDecisionTimingConfigurationV1 timing)
    {
        try
        {
            const long opened = 1_000;
            var deadline = opened + timing.Budget("selection");
            var timeout = CampaignHostAdapter.TimeoutNativeCombatSelection(session, timing, opened, deadline, opened, deadline, "deadline");
            if (!timeout.IsAccepted || timeout.SuccessorSession is not { } timedOut)
                return $"Core refused the Selection timeout: {timeout.RejectionReason}";
            if (CampaignHostAdapter.QueryCombatSelectionSlot(timedOut) is not { } slot)
                return "no Combat Selection slot is current after the timeout, so the journal cannot choose a continuation";
            var row = CombatSelectionSlotTable.Find(slot);
            var repeatPending = CampaignHostAdapter.IsNativeRepeatCombatNoAttackPending(timedOut);
            if (repeatPending && !row.SupportsRepeat)
                return $"a repeated no-attack is pending at slot {slot}, which the journal's repeated list does not name";
            ExerciseStepResult continuation;
            if (row.NoAttackContinuation == NoAttackContinuation.SecondSide)
            {
                if (!CampaignHostAdapter.IsNativeSecondCombatVoluntaryFinish(timedOut))
                    return $"slot {slot}: the timed-out second-side Selection is not a voluntary finish";
                continuation = CampaignHostAdapter.CompleteSecondCombatNoAttack(timedOut);
            }
            else
                continuation = repeatPending
                    ? CampaignHostAdapter.CompleteNativeRepeatCombatNoAttack(timedOut)
                    : CampaignHostAdapter.CompleteNativeCombatNoAttack(timedOut);
            if (!continuation.IsAccepted || continuation.SuccessorSession is not { } completed)
                return $"slot {slot} (repeat pending: {repeatPending}): the no-attack continuation was refused: {continuation.RejectionReason}";
            return CampaignExercises.Reconstruct(completed).IsVerified ? null : $"slot {slot}: the timed-out history does not reconstruct";
        }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            return $"{error.GetType().Name}: {error.Message}";
        }
    }

    // The owner-visible description of an option: the element at its index of the visible array whose
    // length equals the option count. Diagnostic text only.
    private static string Describe(byte[] visibleBytes, int option, int count)
    {
        try
        {
            using var visible = JsonDocument.Parse(visibleBytes);
            foreach (var property in visible.RootElement.EnumerateObject())
                if (property.Value.ValueKind == JsonValueKind.Array && property.Value.GetArrayLength() == count)
                {
                    var text = property.Value[option].GetRawText();
                    return $"{property.Name}[{option}]={(text.Length > 240 ? text[..240] + "..." : text)}";
                }
        }
        catch (JsonException) { }
        return "(no visible description)";
    }

    // The timing the load harness and the embedded preview pin (EmbeddedDemoFixture.Timing).
    private static CampaignDecisionTimingConfigurationV1 Timing(string contentHash)
    {
        const int budgetMs = 3_600_000;
        return new("rules-lab.campaign-timing.1", Cna1979Ruleset.Manifest.Hash, contentHash,
            [new("custody", budgetMs, "leave-unguarded"), new("cycle-control", budgetMs, "finish-phase"),
                new("force-assignment", budgetMs, "cancel-incomplete-voluntary-round"),
                new("rba", budgetMs, "cancel-without-decline"), new("reserve-release", budgetMs, "convert-unresolved-i-retain-ii"),
                new("retreat", budgetMs, "refuse-retreat"), new("selection", budgetMs, "no-selection")]);
    }

    // The #713 contact-lab prefixes live with the test that introduced them; walks recorded for this
    // test live beside it.
    private static string FixturePath(string key) => key.StartsWith("contact-lab-offer-cut-", StringComparison.Ordinal)
        ? $"Observations/Fixtures/{key}.json.gz" : $"Legality/Fixtures/legality-walk-{key}.json.gz";

    private static Fixture Load(string path)
    {
        using var file = File.OpenRead(Path.Combine(AppContext.BaseDirectory, path));
        using var gzip = new GZipStream(file, CompressionMode.Decompress);
        using var json = JsonDocument.Parse(gzip);
        if (json.RootElement.ValueKind == JsonValueKind.Object)
            return new(json.RootElement.GetProperty("setupId").GetString()!, json.RootElement.GetProperty("seed").GetUInt64(),
                json.RootElement.GetProperty("campaignId").GetString()!,
                json.RootElement.GetProperty("status").GetString() ?? throw new InvalidDataException($"Missing status in {path}."),
                json.RootElement.GetProperty("rows").Deserialize<string?[][]>()!);
        // The #713 contact-lab prefixes are a bare row array; their seed is in the file name and the
        // campaign id is the load harness ordinal each was captured under.
        var seed = ulong.Parse(Path.GetFileNameWithoutExtension(path).Split('-')[^1].Split('.')[0], System.Globalization.CultureInfo.InvariantCulture);
        var ordinal = seed switch { 110 => 0, 130 => 0, 131 => 1, 132 => 2, _ => throw new InvalidOperationException($"Unknown contact-lab fixture seed {seed}.") };
        return new(Cna1979BreakdownSetupCatalog.RaceToTheWellsContactLabSetupId, seed, $"load-campaign-{ordinal}", null,
            json.RootElement.Deserialize<string?[][]>()!);
    }
}
