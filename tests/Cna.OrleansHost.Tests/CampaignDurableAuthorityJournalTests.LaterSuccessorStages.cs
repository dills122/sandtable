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

    [Fact]
    public Task ContactLabReachesTurnThreeEntry() =>
        DriveLaterSuccessorStages(1, 100, contactLab: true, holder: CampaignActionAudience.Axis);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public Task AlternateContactLabHolderReachesTurnThreeEntry(bool turnThreeStageOne) =>
        DriveLaterSuccessorStages(1, 104, contactLab: true, holder: CampaignActionAudience.Commonwealth,
            audit: turnThreeStageOne ? LaterAudit.FromEntry : LaterAudit.ThroughEntry);

    [Fact]
    public Task CombatFixtureRefusesRolloverAtScenarioEnd() =>
        DriveLaterSuccessorStages(1, 66, combatFixture: true);

    private enum LaterAudit { Full, ThroughEntry, FromEntry }

    private sealed record LaterContactBlock(string RolePrefix, string NextReserve);
    private sealed record LaterSuccessorJourney(bool ContactLab = false,
        CampaignActionAudience? TurnThreeHolder = null, LaterContactBlock? CombatBlock = null,
        LaterAudit Audit = LaterAudit.Full);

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
        CampaignCreationRequest request, int initialTurn, LaterSuccessorJourney journey)
    {
        var laterStageContact = journey.CombatBlock;
        var turnThree = false;
        const string stageTwoDeclaration = "land.position.operation-2.initiative-declaration";
        var rollsOver = journey.TurnThreeHolder.HasValue;
        var reserves = new List<string>();
        var combatStages = new HashSet<string>();
        var designated = false;
        var released = false;
        var repeated = false;
        string? unusedDeclarationRef = null;
        var stop = rollsOver ? "land.position.operation-1.initiative-declaration" : "land.position.end-of-turn";
        for (var step = 0; step < 120; step++)
        {
            var live = journal.ReadVerified(request.CampaignId);
            var checkpoint = CampaignExercises.QueryCheckpoint(live);
            var position = checkpoint.PositionId;
            if (turnThree && position == stageTwoDeclaration)
            {
                Assert.Collection(reserves,
                    first => Assert.Equal("land.position.operation-1.first-player.reserve-designation", first),
                    second => Assert.Equal("land.position.operation-1.second-player.reserve-designation", second));
                Assert.Equal(journey.TurnThreeHolder, await AssertTurnThreeDiscovery(http, seats));
            }
            if (turnThree && position == LaterSuccessorReserves[0])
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
                foreach (var seat in seats)
                {
                    AssertRuleNotImplemented(await http.OpenForSeatResponse(seat));
                    AssertRuleNotImplemented(await http.OpeningResponse(seat, "land.stage-entry-reserve", "stage-entry-reserve"));
                    AssertRuleNotImplemented(await http.SubmitResponse(seat, "land.stage-entry-reserve", "stage-entry-reserve",
                        checkpoint.StateVersion, unusedDeclarationRef));
                }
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
            foreach (var seat in seats)
            {
                var (status, discovery) = await http.OpenForSeatResponse(seat);
                Assert.Equal(HttpStatusCode.OK, status);
                var observation = await ReadObservation(http, seat);
                Assert.Equal(HttpStatusCode.OK, observation.Status);
                var other = seats.Single(value => value.Audience != seat.Audience);
                foreach (var enemy in CampaignOpenSeatCatalog.OwnedElementIds(live, other.Audience))
                {
                    var identifier = JsonSerializer.Serialize(enemy);
                    Assert.DoesNotContain(identifier, discovery, StringComparison.Ordinal);
                    Assert.DoesNotContain(identifier, observation.Body, StringComparison.Ordinal);
                }
                foreach (var entry in ParseOpen(discovery))
                {
                    Assert.False(entry.RuleNotImplemented);
                    foreach (var element in entry.Elements)
                        candidates.Add((seat, entry.OpeningStage, entry.ActionStage, element));
                }
            }
            Assert.True(candidates.Count > 0, $"Empty discovery at {position}.");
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
                position = checkpoint.PositionId;
                Assert.Equal("land.position.operation-1.first-player.reserve-designation", position);
            }
            var combatBlock = laterStageContact is { } target && position.StartsWith(target.RolePrefix, StringComparison.Ordinal);
            if (!combatBlock)
                Assert.Single(candidates.Select(option => option.Seat.Audience).Distinct());
            foreach (var offer in candidates.Where(candidate => candidate.Stage is "stage-entry-movement" or "stage-entry-reserve"))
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
                    if (!turnThree && reserves.Count is 1 or 3)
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
        }
        Assert.Fail($"Did not reach {stop}.");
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
