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

    [Fact]
    public Task WellsV2CompletesLaterSuccessorStages() => DriveLaterSuccessorStages(1, 106, wellsV2: true);

    private sealed record LaterContactBlock(string RolePrefix, string NextReserve);

    [Fact]
    public Task SecondSideCombatAndRepeatCrossSuccessorStageTwo() =>
        RunSuccessorFirstMovementHttp(1, 100, false, false, completeFirstSide: true, completeStageTwoPreamble: true,
            completeSuccessorTurn: true, laterStageContact: new("land.position.operation-2.second-player.", LaterSuccessorReserves[2]));

    [Fact]
    public Task FirstSideCombatAndRepeatCrossSuccessorStageThree() =>
        RunSuccessorFirstMovementHttp(1, 100, false, false, completeFirstSide: true, completeStageTwoPreamble: true,
            completeSuccessorTurn: true, laterStageContact: new("land.position.operation-3.first-player.", LaterSuccessorReserves[3]));

    private static Task DriveLaterSuccessorStages(int initialTurn, ulong seed, bool wellsV2 = false) =>
        RunSuccessorFirstMovementHttp(initialTurn, seed, wellsV2, false, wellsV2, completeFirstSide: true,
            completeStageTwoPreamble: true, completeSuccessorTurn: true);

    private static async Task AssertLaterSuccessorStages(OwnerHttpHarness http, CampaignSeatCredential[] seats,
        CampaignDurableAuthorityJournal journal, JournalFixture fixture, ManualClock clock,
        CampaignCreationRequest request, int initialTurn, bool rollsOver, LaterContactBlock? laterStageContact)
    {
        var reserves = new List<string>();
        var combatStages = new HashSet<string>();
        var designated = false;
        var released = false;
        var repeated = false;
        var stop = rollsOver ? "land.position.operation-1.initiative-declaration" : "land.position.end-of-turn";
        for (var step = 0; step < 120; step++)
        {
            var live = journal.ReadVerified(request.CampaignId);
            var checkpoint = CampaignExercises.QueryCheckpoint(live);
            var position = checkpoint.PositionId;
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
                return;
            }
            if (position == stop)
            {
                Assert.Equal(LaterSuccessorReserves, reserves);
                Assert.Equal(initialTurn + (rollsOver ? 2 : 1), CampaignHostObservation.Query(live, seats[0].Audience).Position?.GameTurn);
                if (rollsOver)
                    SuccessorOwnershipAssertions.AssertNextTurnEntry(live);
                else
                {
                    var terminal = CampaignHostAdapter.TryCompleteStageEntrySystemStep(live);
                    Assert.NotNull(terminal);
                    Assert.Equal(CampaignActionSubmissionRejectionReason.RuleNotImplemented, terminal.Value.Result.RejectionReason);
                    Assert.Null(terminal.Value.Result.SuccessorSession);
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
                return;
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
                    if (offer.Stage == "stage-entry-reserve" && checkpoint.ContractVersion == 54)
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
                    if (reserves.Count is 1 or 3)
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
            var submitted = await http.SubmitResponse(selected.Seat, selected.Element, selected.Action, cut.Revision, action);
            Assert.True(submitted.Status == HttpStatusCode.OK, $"{position}/{selected.Stage}: {submitted}");
        }
        Assert.Fail($"Did not reach {stop}.");
    }
}
