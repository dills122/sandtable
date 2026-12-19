using System.Net;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Tests.Exercises.Sequencing;
using Cna.OrleansHost.Api;

namespace Cna.OrleansHost.Tests;

public sealed partial class CampaignDurableAuthorityJournalTests
{
    private static readonly string[] LaterSuccessorReserves =
    [
        "land.position.operation-2.first-player.reserve-designation",
        "land.position.operation-2.second-player.reserve-designation",
        "land.position.operation-3.first-player.reserve-designation",
        "land.position.operation-3.second-player.reserve-designation",
    ];

    [Fact]
    public Task SeedTwoCompletesLaterSuccessorStages() => DriveLaterSuccessorStages(1, 2);

    [Fact]
    public Task SeedThreeCompletesLaterSuccessorStages() => DriveLaterSuccessorStages(1, 3);

    [Fact]
    public Task TurnThirteenCompletesLaterSuccessorStages() => DriveLaterSuccessorStages(12, 12345);

    // Split long journeys at the Turn 3 declaration. Each row starts a fresh HTTP campaign.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task WellsV2CompletesLaterSuccessorStages(bool turnThreeStageOne) =>
        DriveLaterSuccessorStages(1, 106, wellsV2: true, holder: CampaignActionAudience.Axis,
            audit: turnThreeStageOne ? LaterAudit.FromEntry : LaterAudit.ThroughEntry);

    [Fact]
    public Task AlternateWellsV2HolderReachesTurnThreeEntry() =>
        DriveLaterSuccessorStages(1, 104, wellsV2: true, holder: CampaignActionAudience.Commonwealth);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task ContactLabReachesTurnThreeEntry(bool turnThreeStageOne) =>
        DriveLaterSuccessorStages(1, 100, contactLab: true, holder: CampaignActionAudience.Axis,
            audit: turnThreeStageOne ? LaterAudit.FromEntry : LaterAudit.ThroughEntry);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AlternateContactLabHolderReachesTurnThreeEntry(bool turnThreeStageOne) =>
        DriveLaterSuccessorStages(1, 104, contactLab: true, holder: CampaignActionAudience.Commonwealth,
            audit: turnThreeStageOne ? LaterAudit.FromEntry : LaterAudit.ThroughEntry);

    [Fact]
    public Task CombatFixtureRefusesRolloverAtScenarioEnd() =>
        DriveLaterSuccessorStages(1, 66, combatFixture: true);

    // Turn 3 Stages 2 and 3, End of Turn 3 and the final result. Each row is its own method and
    // a fresh HTTP campaign, so the planner can place them on different shards. One Wells v2
    // journey carries the full per-step audit, split by stage. The others reach the same
    // terminal assertions with the lighter walk. Runners are elements the shared setup
    // otherwise never moves, each four hexes from its well.
    [Fact]
    public Task WellsV2AxisHolderPlaysToAnAxisWin() =>
        DriveToTerminal(106, CampaignActionAudience.Axis, new("AxisWin", 1, 0, 3), TerminalAudit.Lean,
            runners: new() { ["north-rifle-02"] = "c06-r07" }, auditPrefixTail: true);

    [Fact]
    public Task WellsV2CommonwealthHolderPlaysTurnThreeStageTwo() =>
        DriveToTerminal(104, CampaignActionAudience.Commonwealth, new("Draw", 1, 1, 3), TerminalAudit.StageTwo,
            runners: new() { ["north-rifle-02"] = "c06-r07", ["south-rifle-03"] = "c10-r07" });

    [Fact]
    public Task WellsV2CommonwealthDrawThroughTurnThreeStageTwoDeclaration() => WellsCommonwealthDraw(TerminalLeg.Prefix);

    [Fact]
    public Task WellsV2CommonwealthHolderPlaysToADraw() => WellsCommonwealthDraw(TerminalLeg.Result);

    private static Task WellsCommonwealthDraw(TerminalLeg leg) =>
        DriveToTerminal(104, CampaignActionAudience.Commonwealth, new("Draw", 1, 1, 3), TerminalAudit.StageThree,
            runners: new() { ["north-rifle-02"] = "c06-r07", ["south-rifle-03"] = "c10-r07" }, leg: leg);

    // The contact lab is the slowest journey on hosted runners. Its two result rows walk to the
    // result with the shared setup loop, and one row carries the Turn 3 Combat block.
    [Fact]
    public Task ContactLabAxisHolderPlaysToTheFinalResult() =>
        DriveToTerminal(100, CampaignActionAudience.Axis, new("CommonwealthWin", 0, 1, 3), TerminalAudit.ResultOnly, contactLab: true);

    [Fact]
    public Task ContactLabCommonwealthResultThroughTurnThreeStageTwoDeclaration() => ContactLabCommonwealthResult(TerminalLeg.Prefix);

    [Fact]
    public Task ContactLabCommonwealthHolderPlaysToTheFinalResult() => ContactLabCommonwealthResult(TerminalLeg.Result);

    private static Task ContactLabCommonwealthResult(TerminalLeg leg) =>
        DriveToTerminal(104, CampaignActionAudience.Commonwealth, new("CommonwealthWin", 0, 1, 3), TerminalAudit.ResultOnly, contactLab: true, leg: leg);

    [Fact]
    public Task ContactLabAxisHolderFightsInTurnThreeStageTwo() =>
        DriveToTerminal(100, CampaignActionAudience.Axis, new("CommonwealthWin", 0, 1, 3), TerminalAudit.LeanStageTwo, contactLab: true,
            combat: new("land.position.operation-2.first-player.", LaterSuccessorReserves[1]));

    private static Task DriveToTerminal(ulong seed, CampaignActionAudience holder, CampaignHostTerminal expected,
        TerminalAudit audit, bool contactLab = false, Dictionary<string, string>? runners = null,
        LaterContactBlock? combat = null, bool auditPrefixTail = false, TerminalLeg leg = TerminalLeg.Whole) =>
        RunSuccessorFirstMovementHttp(1, seed, !contactLab, false, !contactLab, completeFirstSide: true,
            completeStageTwoPreamble: true, laterStages: new(contactLab, holder, Audit: LaterAudit.FromStageTwo,
                Terminal: new(expected, audit, runners ?? [], combat, auditPrefixTail)), leg: leg);

    // FromEntry audits Turn 3 Stage 1 and FromStageTwo audits the rest of Turn 3. Both first
    // repeat the earlier HTTP prefix, which the ThroughEntry and FromEntry rows already audit.
    private enum LaterAudit { Full, ThroughEntry, FromEntry, FromStageTwo }

    private sealed record LaterContactBlock(string RolePrefix, string NextReserve);
    // StageTwo stops at the Stage 3 declaration. StageThree starts there. Both check every step
    // in full. Lean plays both stages, checking both seats at each Reserve and in Combat.
    // LeanStageTwo is Lean stopping at the Stage 3 declaration. ResultOnly lets the shared
    // setup loop walk to the result and then makes every terminal assertion.
    private enum TerminalAudit { StageTwo, StageThree, Lean, LeanStageTwo, ResultOnly }

    private sealed record TerminalJourney(CampaignHostTerminal Expected, TerminalAudit Audit,
        Dictionary<string, string> Runners, LaterContactBlock? Combat, bool AuditPrefixTail);
    private sealed record LaterSuccessorJourney(bool ContactLab = false,
        CampaignActionAudience? TurnThreeHolder = null, LaterContactBlock? CombatBlock = null,
        LaterAudit Audit = LaterAudit.Full, TerminalJourney? Terminal = null);

    [Fact]
    public Task SecondSideCombatAndRepeatCrossSuccessorStageTwo() =>
        RunSuccessorFirstMovementHttp(1, 100, false, false, completeFirstSide: true, completeStageTwoPreamble: true,
            laterStages: new(ContactLab: true, CombatBlock: new("land.position.operation-2.second-player.", LaterSuccessorReserves[2])));

    [Fact]
    public Task FirstSideCombatAndRepeatCrossSuccessorStageThree() =>
        RunSuccessorFirstMovementHttp(1, 100, false, false, completeFirstSide: true, completeStageTwoPreamble: true,
            laterStages: new(ContactLab: true, CombatBlock: new("land.position.operation-3.first-player.", LaterSuccessorReserves[3])));

    private static Task DriveLaterSuccessorStages(int initialTurn, ulong seed, bool wellsV2 = false,
        bool contactLab = false, bool combatFixture = false, CampaignActionAudience? holder = null,
        LaterAudit audit = LaterAudit.Full) =>
        RunSuccessorFirstMovementHttp(initialTurn, seed, wellsV2, false, wellsV2, completeFirstSide: true,
            completeStageTwoPreamble: true, combatFixture: combatFixture, laterStages: new(contactLab, holder, Audit: audit));

    private static async Task AssertLaterSuccessorStages(OwnerHttpHarness http, CampaignSeatCredential[] seats,
        CampaignDurableAuthorityJournal journal, JournalFixture fixture, ManualClock clock,
        CampaignCreationRequest request, int initialTurn, LaterSuccessorJourney journey, WellsScenarioAudit? wells = null)
    {
        var terminal = journey.Terminal;
        var laterStageContact = terminal is null ? journey.CombatBlock : terminal.Combat;
        var turnThree = terminal is not null;
        const string stageTwoDeclaration = "land.position.operation-2.initiative-declaration";
        const string stageThreeDeclaration = "land.position.operation-3.initiative-declaration";
        const string endOfTurn = "land.position.end-of-turn";
        var lean = terminal?.Audit is TerminalAudit.Lean or TerminalAudit.LeanStageTwo;
        CampaignSeatCredential? leanOwner = null;
        var firstStage = terminal?.Audit == TerminalAudit.StageThree ? 3 : 2;
        var handoffPrefix = PendingOracleAssertions.HistoryCount(journal.ReadVerified(request.CampaignId)) - 1;
        (CampaignSeatCredential Seat, string Element, string Action, long Revision, string Reference)? lastAccepted = null;
        var rollsOver = journey.TurnThreeHolder.HasValue;
        var reserves = new List<string>();
        var combatStages = new HashSet<string>();
        var designated = false;
        var released = false;
        var repeated = false;
        string? unusedDeclarationRef = null;
        var stop = terminal is not null ? "" : rollsOver ? "land.position.operation-1.initiative-declaration" : endOfTurn;
        for (var step = 0; step < 120; step++)
        {
            var live = journal.ReadVerified(request.CampaignId);
            var checkpoint = CampaignExercises.QueryCheckpoint(live);
            var position = checkpoint.PositionId;
            if (terminal?.Audit is TerminalAudit.StageTwo or TerminalAudit.LeanStageTwo && position == stageThreeDeclaration)
            {
                Assert.Equal(LaterSuccessorReserves[..2], reserves);
                var restored = fixture.Open(clock).ReadVerified(request.CampaignId);
                var cold = CampaignExercises.Reconstruct(restored);
                var forward = CampaignExercises.Reconstruct(live);
                Assert.True(forward.IsVerified && cold.IsVerified);
                Assert.Equal(forward.EventStreamHash, cold.EventStreamHash);
                Assert.Equal(forward.ReconstructedSnapshotBytes, cold.ReconstructedSnapshotBytes);
                Assert.Null(CampaignHostAdapter.QueryTerminal(live));
                AssertCheckpointTamper(live, (await fixture.ReadCanonicalCheckpointEvents(request.CampaignId))[^1]);
                return;
            }
            if (turnThree && (position == stageTwoDeclaration || terminal is not null && position == stageThreeDeclaration))
            {
                if (terminal is null)
                    Assert.Collection(reserves,
                        first => Assert.Equal("land.position.operation-1.first-player.reserve-designation", first),
                        second => Assert.Equal("land.position.operation-1.second-player.reserve-designation", second));
                Assert.Equal(journey.TurnThreeHolder, await AssertTurnThreeDiscovery(http, seats));
            }
            if (terminal is not null && position == endOfTurn)
            {
                Assert.Equal(3, CampaignHostObservation.Query(live, seats[0].Audience).Position?.GameTurn);
                Assert.Equal(LaterSuccessorReserves[(firstStage == 3 ? 2 : 0)..], reserves);
                Assert.NotNull(unusedDeclarationRef);
                Assert.NotNull(lastAccepted);
                await AssertTerminal(http, seats, fixture, clock, request, live, terminal.Expected, lastAccepted.Value, unusedDeclarationRef, wells);
                if (terminal.AuditPrefixTail)
                {
                    // Every persisted prefix from the Turn 3 Stage 2 declaration to the result.
                    // The earlier Wells v2 prefixes are audited by the Turn 3 entry rows.
                    var prefixes = await fixture.AssertEveryPersistedPendingPrefix(request, live, "a5b-terminal",
                        allowNewSuccessorTail: true, firstPrefix: handoffPrefix);
                    Assert.Equal(PendingOracleAssertions.HistoryCount(live), prefixes);
                    Assert.InRange(prefixes - handoffPrefix, 40, prefixes);
                    TestContext.Current.TestOutputHelper?.WriteLine($"Audited persisted prefixes {handoffPrefix}..{prefixes - 1} of {prefixes}.");
                }
                return;
            }
            if (terminal is null && turnThree && position == LaterSuccessorReserves[0])
            {
                Assert.Equal(3, CampaignHostObservation.Query(live, seats[0].Audience).Position?.GameTurn);
                Assert.Equal(54, checkpoint.ContractVersion);
                var restored = fixture.Open(clock).ReadVerified(request.CampaignId);
                foreach (var head in new[] { live, restored })
                    SuccessorOwnershipAssertions.AssertTurnThreeStageOne(head);
                var cold = CampaignExercises.Reconstruct(restored);
                var forward = CampaignExercises.Reconstruct(live);
                Assert.True(forward.IsVerified && cold.IsVerified);
                Assert.Equal(forward.EventStreamHash, cold.EventStreamHash);
                Assert.Equal(forward.ReconstructedSnapshotBytes, cold.ReconstructedSnapshotBytes);
                var before = await fixture.ReadCanonicalCheckpointEvents(request.CampaignId);
                AssertCheckpointTamper(live, before[^1]);
                Assert.NotNull(unusedDeclarationRef);
                // Stage 2 Reserve is offered to its owner alone. The paired FromStageTwo rows play it.
                var owners = new List<CampaignSeatCredential>();
                foreach (var seat in seats)
                {
                    var (status, discovery) = await http.OpenForSeatResponse(seat);
                    Assert.Equal(HttpStatusCode.OK, status);
                    var offers = ParseOpen(discovery);
                    if (offers.Count == 0)
                    {
                        Assert.Equal(HttpStatusCode.Conflict, (await http.OpeningResponse(seat, "land.stage-entry-reserve", "stage-entry-reserve")).Status);
                        continue;
                    }
                    var offer = Assert.Single(offers);
                    Assert.Equal("stage-entry-reserve", offer.OpeningStage);
                    Assert.False(offer.RuleNotImplemented);
                    owners.Add(seat);
                }
                Assert.Single(owners);
                Assert.Equal(before, await fixture.ReadCanonicalCheckpointEvents(request.CampaignId));
                if (!journey.ContactLab && request.Seed == 106)
                {
                    var prefixes = await fixture.AssertEveryPersistedPendingPrefix(request, live, "a5a-stage-one",
                        allowNewSuccessorTail: true);
                    Assert.Equal(PendingOracleAssertions.HistoryCount(live), prefixes);
                }
                return;
            }
            if (position == laterStageContact?.NextReserve)
            {
                Assert.Contains("retreat-before-assault", combatStages);
                Assert.Contains("force-assignment", combatStages);
                Assert.Contains("reserve-release", combatStages);
                Assert.Contains("repeat-movement", combatStages);
                Assert.Contains("repeat-combat-selection", combatStages);
                Assert.True(repeated);
                var replay = CampaignExercises.Reconstruct(fixture.Open(clock).ReadVerified(request.CampaignId));
                var forward = CampaignExercises.Reconstruct(live);
                Assert.True(replay.IsVerified && forward.IsVerified);
                Assert.Equal(forward.EventStreamHash, replay.EventStreamHash);
                Assert.Equal(forward.ReconstructedSnapshotBytes, replay.ReconstructedSnapshotBytes);
                if (!turnThree) return;
                // The directed block is over. Later positions have one owner again.
                if (terminal is not null && position != endOfTurn) laterStageContact = null;
            }
            if (position == stop)
            {
                if (journey.Audit == LaterAudit.FromEntry)
                    Assert.Empty(reserves);
                else
                    Assert.Equal(LaterSuccessorReserves, reserves);
                Assert.Equal(initialTurn + (rollsOver ? 2 : 1), CampaignHostObservation.Query(live, seats[0].Audience).Position?.GameTurn);
                if (rollsOver)
                {
                    SuccessorOwnershipAssertions.AssertNextTurnEntry(live);
                    var holder = await AssertTurnThreeDiscovery(http, seats);
                    Assert.Equal(journey.TurnThreeHolder, holder);
                }
                else
                {
                    Assert.NotNull(unusedDeclarationRef);
                    await AssertScenarioEndRefusesRollover(http, seats, fixture, request.CampaignId, live, unusedDeclarationRef);
                }
                var restored = fixture.Open(clock).ReadVerified(request.CampaignId);
                SuccessorOwnershipAssertions.AssertCompletedStageAddresses(live, initialTurn + 1);
                SuccessorOwnershipAssertions.AssertCompletedStageAddresses(restored, initialTurn + 1);
                var cold = CampaignExercises.Reconstruct(restored);
                var forward = CampaignExercises.Reconstruct(live);
                Assert.True(forward.IsVerified && cold.IsVerified);
                Assert.Equal(forward.EventStreamHash, cold.EventStreamHash);
                Assert.Equal(forward.ReconstructedSnapshotBytes, cold.ReconstructedSnapshotBytes);
                AssertCheckpointTamper(live, (await fixture.ReadCanonicalCheckpointEvents(request.CampaignId))[^1]);
                if (!rollsOver || journey.Audit == LaterAudit.ThroughEntry) return;
                turnThree = true;
                reserves.Clear();
                stop = LaterSuccessorReserves[0];
                if (journey.ContactLab)
                {
                    var role = journey.TurnThreeHolder == CampaignActionAudience.Axis ? "first-player" : "second-player";
                    laterStageContact = new($"land.position.operation-1.{role}.", stageTwoDeclaration);
                }
            }

            var candidates = new List<(CampaignSeatCredential Seat, string Stage, string Action, string Element)>();
            var scenarioCuts = new List<string>();
            // The lighter walk asks both seats, and reads both observations, at every Reserve and
            // throughout its Combat block. Elsewhere it asks the last owner first.
            var bothSeats = !lean || position.EndsWith("reserve-designation", StringComparison.Ordinal)
                || laterStageContact is { } block && position.StartsWith(block.RolePrefix, StringComparison.Ordinal);
            foreach (var seat in seats.OrderBy(value => !bothSeats && value == leanOwner ? 0 : 1))
            {
                if (!bothSeats && candidates.Count > 0) break;
                var (status, discovery) = await http.OpenForSeatResponse(seat);
                Assert.Equal(HttpStatusCode.OK, status);
                var observation = bothSeats ? await ReadObservation(http, seat) : (Status: HttpStatusCode.OK, Body: "");
                Assert.Equal(HttpStatusCode.OK, observation.Status);
                if (bothSeats) scenarioCuts.Add(observation.Body);
                var other = seats.Single(value => value.Audience != seat.Audience);
                foreach (var enemy in CampaignOpenSeatCatalog.OwnedElementIds(live, other.Audience))
                {
                    var identifier = JsonSerializer.Serialize(enemy);
                    Assert.DoesNotContain(identifier, discovery, StringComparison.Ordinal);
                    Assert.DoesNotContain(identifier, observation.Body, StringComparison.Ordinal);
                }
                // The game-over marker never appears while a decision exists.
                Assert.DoesNotContain("\"terminal\"", discovery, StringComparison.Ordinal);
                Assert.DoesNotContain("\"terminal\"", observation.Body, StringComparison.Ordinal);
                foreach (var entry in ParseOpen(discovery))
                {
                    Assert.False(entry.RuleNotImplemented);
                    foreach (var element in entry.Elements)
                        candidates.Add((seat, entry.OpeningStage, entry.ActionStage, element));
                }
            }
            Assert.True(candidates.Count > 0, $"Empty discovery at {position}.");
            if (scenarioCuts.Count == seats.Length)
            {
                if (wells is not null) wells.Check(scenarioCuts);
                else foreach (var body in scenarioCuts) AssertNoScenarioCut(body);
            }
            if (turnThree && checkpoint.ContractVersion == 49)
            {
                // Discovery previews the five System steps. Opening the owner's
                // Reserve actually commits them, so compare the draft at V54.
                Assert.Equal(49, CampaignExercises.QueryCheckpoint(journal.ReadVerified(request.CampaignId)).ContractVersion);
                var preview = Assert.Single(candidates);
                Assert.Equal("stage-entry-reserve", preview.Stage);
                var opening = await QueryOpeningForOpenSeatTest(http, preview.Seat, preview.Element, preview.Stage);
                Assert.NotEmpty(opening.Refs);
                live = journal.ReadVerified(request.CampaignId);
                checkpoint = CampaignExercises.QueryCheckpoint(live);
                Assert.Equal(54, checkpoint.ContractVersion);
                var declared = Assert.IsType<int>(CampaignHostObservation.Query(live, seats[0].Audience).Position?.OperationStage);
                position = checkpoint.PositionId;
                Assert.Equal($"land.position.operation-{declared}.first-player.reserve-designation", position);
                Assert.Equal(terminal is null ? 1 : reserves.Count == 0 ? firstStage : 3, declared);
            }
            var combatBlock = laterStageContact is { } target && position.StartsWith(target.RolePrefix, StringComparison.Ordinal);
            if (!combatBlock)
                Assert.Single(candidates.Select(option => option.Seat.Audience).Distinct());
            foreach (var offer in candidates.Where(candidate => !lean && candidate.Stage is "stage-entry-movement" or "stage-entry-reserve"))
            {
                var draft = offer.Stage == "stage-entry-reserve"
                    ? CampaignHostAdapter.QueryStageEntryReserveOwnerDraft(live, offer.Seat.Audience)
                    : CampaignHostAdapter.QueryStageEntryMovementOwnerDraft(live, offer.Seat.Audience, offer.Element);
                var opening = await QueryOpeningForOpenSeatTest(http, offer.Seat, offer.Element, offer.Stage);
                Assert.Equal(opening.Refs.Length, draft.PrivateActionIds.Count);
                Assert.NotEmpty(opening.Refs);
                foreach (var actionId in draft.PrivateActionIds)
                {
                    var command = new CampaignActionSubmission(1, checkpoint.CampaignId, checkpoint.StateVersion,
                        position, offer.Seat.Audience, actionId);
                    if (!turnThree && offer.Stage == "stage-entry-reserve" && checkpoint.ContractVersion == 54)
                    {
                        Assert.Equal(CampaignLegalActionQueryRejectionReason.InvalidState,
                            CampaignExercises.QueryWithCombat(live, offer.Seat.Audience).RejectionReason);
                        Assert.Equal(CampaignActionSubmissionRejectionReason.RuleNotImplemented,
                            CampaignExercises.SubmitWithCombat(live, command).RejectionReason);
                    }
                    var accepted = offer.Stage == "stage-entry-reserve"
                        ? CampaignHostAdapter.SubmitStageEntryReserve(live, command)
                        : CampaignHostAdapter.SubmitStageEntryMovement(live, command, offer.Element);
                    Assert.True(accepted.IsAccepted, $"{position}/{offer.Stage}/{offer.Element}: {accepted.RejectionReason}");
                    Assert.Single(accepted.Evidence!.EventRecords);
                }
            }
            if (terminal is not null && await AdvanceRunner(http, candidates, terminal.Runners))
                continue;
            var selected = candidates.Where(value => value.Stage != "stage-entry-movement")
                .OrderBy(value => value.Element, StringComparer.Ordinal).Last();
            var cut = await QueryOpeningForOpenSeatTest(http, selected.Seat, selected.Element, selected.Stage);
            Assert.NotEmpty(cut.Refs);
            if (selected.Stage == "cycle-control")
                SuccessorOwnershipAssertions.AssertCycleOffersMatchSubmission(journal.ReadVerified(request.CampaignId),
                    selected.Seat.Audience, cut.Visible.GetProperty("choices").EnumerateArray().Select(choice => choice.GetString()!).ToArray());
            var action = cut.Refs[^1];
            if (combatBlock)
            {
                combatStages.Add(selected.Stage);
                if (selected.Stage == "combat-selection")
                {
                    foreach (var candidate in candidates.Where(value => value.Stage == selected.Stage))
                    {
                        var attack = await QueryOpeningForOpenSeatTest(http, candidate.Seat, candidate.Element, candidate.Stage);
                        if (attack.Refs.Length < 2) continue;
                        selected = candidate;
                        cut = attack;
                        action = cut.Refs[0];
                        break;
                    }
                }
                if (selected.Stage is "force-assignment" or "post-assault-retreat" or "custody")
                    action = cut.Refs[0];
                if (selected.Stage == "reserve-release" && !released)
                {
                    foreach (var candidate in candidates.Where(value => value.Stage == selected.Stage))
                    {
                        var release = await QueryOpeningForOpenSeatTest(http, candidate.Seat, candidate.Element, candidate.Stage);
                        var choices = release.Visible.GetProperty("choices").EnumerateArray().Select(value => value.GetString()).ToArray();
                        var index = Array.FindIndex(choices, value => value is "ReleaseI" or "ReleaseII");
                        if (index < 0) continue;
                        selected = candidate;
                        cut = release;
                        action = cut.Refs[index];
                        released = true;
                        break;
                    }
                }
                if (selected.Stage == "cycle-control" && !repeated)
                {
                    var choices = cut.Visible.GetProperty("choices").EnumerateArray().Select(value => value.GetString()).ToArray();
                    Assert.True(released, $"{position}: no designated element offered Release.");
                    var index = Array.IndexOf(choices, "Repeat");
                    Assert.True(index >= 0, $"{position}: no Repeat after release; {string.Join(", ", combatStages)}");
                    action = cut.Refs[index];
                    repeated = true;
                }
            }
            if (selected.Stage == "stage-entry-reserve")
            {
                if (reserves.Count == 0 || reserves[^1] != position)
                {
                    reserves.Add(position);
                    if ((!turnThree || terminal is not null) && reserves.Count is 1 or 3)
                        SuccessorOwnershipAssertions.AssertStageReserveRequiresRetainedWorld(live, selected.Seat.Audience);
                }
                var other = seats.Single(seat => seat.Audience != selected.Seat.Audience);
                Assert.Equal(HttpStatusCode.Conflict, (await http.OpeningResponse(other, selected.Element, selected.Stage)).Status);
                Assert.Equal(HttpStatusCode.Conflict, (await http.SubmitResponse(other, selected.Element, selected.Action,
                    cut.Revision, action)).Status);
                Assert.Equal(HttpStatusCode.Conflict, (await http.SubmitResponse(selected.Seat, selected.Element,
                    selected.Action, cut.Revision + 1, action)).Status);
                Assert.Equal(checkpoint.StateVersion, CampaignExercises.QueryCheckpoint(journal.ReadVerified(request.CampaignId)).StateVersion);
                var choices = cut.Visible.GetProperty("choices").EnumerateArray().ToArray();
                var kind = combatBlock && !designated ? "designate" : "complete";
                var index = Array.FindLastIndex(choices, choice => choice.GetProperty("kind").GetString() == kind);
                Assert.True(index >= 0, $"{position}: missing {kind}.");
                action = cut.Refs[index];
                if (kind == "designate") designated = true;
            }
            if (selected.Stage == "stage-entry-initiative-declaration")
            {
                if (turnThree && journey.ContactLab)
                {
                    var choices = cut.Visible.GetProperty("choices").EnumerateArray().ToArray();
                    action = cut.Refs[Array.FindIndex(choices, value => value.GetProperty("kind").GetString() == "act-first")];
                }
                unusedDeclarationRef = Assert.Single(cut.Refs, reference => reference != action);
            }
            var submitted = await http.SubmitResponse(selected.Seat, selected.Element, selected.Action, cut.Revision, action);
            Assert.True(submitted.Status == HttpStatusCode.OK, $"{position}/{selected.Stage}: {submitted}");
            lastAccepted = (selected.Seat, selected.Element, selected.Action, cut.Revision, action);
            leanOwner = selected.Seat;
        }
        Assert.Fail($"Did not reach {(terminal is null ? stop : endOfTurn)}.");
    }

    private static async Task AssertResultAfterSetup(OwnerHttpHarness http, CampaignSeatCredential[] seats,
        CampaignDurableAuthorityJournal journal, JournalFixture fixture, ManualClock clock, CampaignCreationRequest request,
        TerminalJourney terminal, (CampaignSeatCredential Seat, string Element, string Action, long Revision, string Reference) last,
        string unusedDeclarationRef)
    {
        var live = journal.ReadVerified(request.CampaignId);
        Assert.Equal("land.position.end-of-turn", CampaignExercises.QueryCheckpoint(live).PositionId);
        Assert.Equal(3, CampaignHostObservation.Query(live, seats[0].Audience).Position?.GameTurn);
        await AssertTerminal(http, seats, fixture, clock, request, live, terminal.Expected, last, unusedDeclarationRef);
    }

    // Moves one designated element one hex along its column toward its well, over HTTP.
    // A later turn allows one hex per stage, so the shared setup starts the walk in Turn 1.
    private static async Task<bool> AdvanceRunner(OwnerHttpHarness http,
        List<(CampaignSeatCredential Seat, string Stage, string Action, string Element)> candidates,
        Dictionary<string, string> runners)
    {
        foreach (var move in candidates.Where(value => value.Stage is "movement" or "second-movement" or "stage-entry-movement"
            && runners.ContainsKey(value.Element)))
        {
            var opening = await QueryOpeningForOpenSeatTest(http, move.Seat, move.Element, move.Stage);
            var offers = opening.Visible.GetProperty("movementOffers").EnumerateArray().ToArray();
            if (offers.Length == 0) continue;
            var origin = offers[0].GetProperty("originLocationId").GetString()!;
            var well = runners[move.Element];
            Assert.Equal(well[..3], origin[..3]);
            int Row(string location) => int.Parse(location[5..], System.Globalization.CultureInfo.InvariantCulture);
            if (Row(origin) == Row(well)) continue;
            var next = Row(origin) + Math.Sign(Row(well) - Row(origin));
            var destination = $"{well[..5]}{next.ToString("D2", System.Globalization.CultureInfo.InvariantCulture)}";
            var index = Array.FindIndex(offers, value => value.GetProperty("destinationLocationId").GetString() == destination);
            if (index < 0) continue;
            var moved = await http.SubmitResponse(move.Seat, move.Element, move.Action, opening.Revision, opening.Refs[index]);
            Assert.True(moved.Status == HttpStatusCode.OK, $"{move.Element} to {destination}: {moved}");
            return true;
        }
        return false;
    }

    // After the final End of Turn both seats see one identical result, nothing is offered,
    // every new request is refused, and the journal keeps its bytes.
    private static async Task AssertTerminal(OwnerHttpHarness http, CampaignSeatCredential[] seats, JournalFixture fixture,
        ManualClock clock, CampaignCreationRequest request, ExerciseSession live, CampaignHostTerminal expected,
        (CampaignSeatCredential Seat, string Element, string Action, long Revision, string Reference) last, string unusedDeclarationRef,
        WellsScenarioAudit? wells = null)
    {
        var checkpoint = CampaignExercises.QueryCheckpoint(live);
        Assert.Equal(42, checkpoint.ContractVersion);
        Assert.Equal(expected, CampaignHostAdapter.QueryTerminal(live));
        var marker = $"{{\"result\":\"{expected.Result}\",\"axisWells\":{expected.AxisWells},\"commonwealthWells\":{expected.CommonwealthWells},\"turn\":3}}";
        SuccessorOwnershipAssertions.AssertCompletedStageAddresses(live, 3);
        var rollover = CampaignHostAdapter.TryCompleteStageEntrySystemStep(live);
        Assert.NotNull(rollover);
        Assert.Equal(CampaignActionSubmissionRejectionReason.RuleNotImplemented, rollover.Value.Result.RejectionReason);
        Assert.Null(rollover.Value.Result.SuccessorSession);
        Assert.False(CampaignHostAdapter.CanRollOverSuccessorTurn(live));

        var before = await fixture.ReadCanonicalCheckpointEvents(request.CampaignId);
        var revisions = new List<string>();
        var finalCuts = new List<string>();
        foreach (var seat in seats)
        {
            var (status, discovery) = await http.OpenForSeatResponse(seat);
            Assert.Equal(HttpStatusCode.OK, status);
            using (var found = JsonDocument.Parse(discovery))
            {
                Assert.Equal(0, found.RootElement.GetProperty("open").GetArrayLength());
                Assert.Equal(marker, found.RootElement.GetProperty("terminal").GetRawText());
            }
            var observation = await ReadObservation(http, seat);
            Assert.Equal(HttpStatusCode.OK, observation.Status);
            finalCuts.Add(observation.Body);
            using (var view = JsonDocument.Parse(observation.Body))
            {
                Assert.Equal(marker, view.RootElement.GetProperty("terminal").GetRawText());
                Assert.True(view.RootElement.GetProperty("worldAvailable").GetBoolean());
                Assert.Equal("land.position.end-of-turn", view.RootElement.GetProperty("position").GetProperty("positionId").GetString());
                Assert.Equal(3, view.RootElement.GetProperty("position").GetProperty("gameTurn").GetInt32());
                revisions.Add(view.RootElement.GetProperty("observationRevision").GetString()!);
            }
            Assert.Equal(observation.Body, (await ReadObservation(http, seat)).Body);
            var other = seats.Single(value => value.Audience != seat.Audience);
            foreach (var enemy in CampaignOpenSeatCatalog.OwnedElementIds(live, other.Audience))
            {
                var identifier = JsonSerializer.Serialize(enemy);
                Assert.DoesNotContain(identifier, discovery, StringComparison.Ordinal);
                Assert.DoesNotContain(identifier, observation.Body, StringComparison.Ordinal);
            }
            foreach (var stage in new[] { "stage-entry-initiative-declaration", "stage-entry-reserve", "post-combat-pass", "cycle-control" })
                AssertGameOver(await http.OpeningResponse(seat, "land." + stage, stage));
            AssertGameOver(await http.SubmitResponse(seat, "land.stage-entry-initiative-declaration",
                "stage-entry-initiative-declaration", checkpoint.StateVersion, unusedDeclarationRef));
            AssertGameOver(await http.SubmitResponse(seat, last.Element, last.Action, last.Revision + 1, last.Reference));
        }
        Assert.Equal(2, revisions.Distinct(StringComparer.Ordinal).Count());
        // Wells v2 shows both seats the final tally, every holder and one summary. The other
        // Wells packs reach the same result with no scenario cut at all.
        if (wells is not null)
        {
            wells.Check(finalCuts, expected);
            Assert.Equal(3, wells.CompletedTurns);
            foreach (var seat in seats)
                Assert.Equal(JsonSerializer.Serialize(CampaignHostObservation.Query(live, seat.Audience).Scenario),
                    JsonSerializer.Serialize(CampaignHostObservation.Query(fixture.Open(clock).ReadVerified(request.CampaignId), seat.Audience).Scenario));
        }
        else foreach (var cut in finalCuts) AssertNoScenarioCut(cut);
        // The exact final submission still returns its receipt. Nothing new is appended.
        Assert.Equal(HttpStatusCode.OK, (await http.SubmitResponse(last.Seat, last.Element, last.Action, last.Revision, last.Reference)).Status);
        Assert.Equal(before, await fixture.ReadCanonicalCheckpointEvents(request.CampaignId));

        var restored = fixture.Open(clock).ReadVerified(request.CampaignId);
        Assert.Equal(expected, CampaignHostAdapter.QueryTerminal(restored));
        var cold = CampaignExercises.Reconstruct(restored);
        var forward = CampaignExercises.Reconstruct(live);
        Assert.True(forward.IsVerified && cold.IsVerified);
        Assert.Equal(forward.EventStreamHash, cold.EventStreamHash);
        Assert.Equal(forward.ReconstructedSnapshotBytes, cold.ReconstructedSnapshotBytes);
        AssertCheckpointTamper(live, before[^1]);
    }

    private static void AssertGameOver((HttpStatusCode Status, string Body) response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.Status);
        using var json = JsonDocument.Parse(response.Body);
        Assert.Equal(CampaignOwnerSubmissionResult.GameOverCode, json.RootElement.GetProperty("code").GetString());
    }

    private static async Task<CampaignActionAudience> AssertTurnThreeDiscovery(OwnerHttpHarness http, CampaignSeatCredential[] seats)
    {
        var holders = new List<CampaignActionAudience>();
        foreach (var seat in seats)
        {
            var response = await http.OpenForSeatResponse(seat);
            Assert.Equal(HttpStatusCode.OK, response.Status);
            var offers = ParseOpen(response.Body);
            if (offers.Count == 0) continue;
            var offer = Assert.Single(offers);
            Assert.False(offer.RuleNotImplemented);
            Assert.Equal("stage-entry-initiative-declaration", offer.OpeningStage);
            Assert.Equal(offer.OpeningStage, offer.ActionStage);
            var opening = await QueryOpeningForOpenSeatTest(http, seat, Assert.Single(offer.Elements), offer.OpeningStage);
            var kinds = opening.Visible.GetProperty("choices").EnumerateArray().Select(choice => choice.GetProperty("kind").GetString());
            Assert.Collection(kinds.Order(StringComparer.Ordinal), kind => Assert.Equal("act-first", kind),
                kind => Assert.Equal("act-last", kind));
            Assert.Equal(2, opening.Refs.Length);
            Assert.Equal(2, opening.Refs.Distinct(StringComparer.Ordinal).Count());
            holders.Add(seat.Audience);
        }
        return Assert.Single(holders);
    }

    private static async Task AssertScenarioEndRefusesRollover(OwnerHttpHarness http, CampaignSeatCredential[] seats,
        JournalFixture fixture, string campaignId, ExerciseSession session, string unusedDeclarationRef)
    {
        var before = await fixture.ReadCanonicalCheckpointEvents(campaignId);
        // Only the Wells packs define a result. Here the scenario end stays an explicit refusal.
        Assert.Null(CampaignHostAdapter.QueryTerminal(session));
        foreach (var seat in seats)
            Assert.Null(CampaignHostObservation.Query(session, seat.Audience).Terminal);
        var terminal = CampaignHostAdapter.TryCompleteStageEntrySystemStep(session);
        Assert.NotNull(terminal);
        Assert.Equal(CampaignActionSubmissionRejectionReason.RuleNotImplemented, terminal.Value.Result.RejectionReason);
        Assert.Null(terminal.Value.Result.SuccessorSession);
        Assert.Null(terminal.Value.Result.Evidence);
        var revision = CampaignExercises.QueryCheckpoint(session).StateVersion;
        foreach (var seat in seats)
        {
            AssertRuleNotImplemented(await http.OpenForSeatResponse(seat));
            AssertRuleNotImplemented(await http.SubmitResponse(seat, "land.stage-entry-initiative-declaration",
                "stage-entry-initiative-declaration", revision, unusedDeclarationRef));
        }
        Assert.Equal(before, await fixture.ReadCanonicalCheckpointEvents(campaignId));
    }

    private static void AssertRuleNotImplemented((HttpStatusCode Status, string Body) response)
    {
        Assert.Equal(HttpStatusCode.Conflict, response.Status);
        using var json = JsonDocument.Parse(response.Body);
        Assert.Equal(CampaignOwnerSubmissionResult.RuleNotImplementedCode, json.RootElement.GetProperty("code").GetString());
        Assert.False(json.RootElement.TryGetProperty("open", out _));
    }
}
