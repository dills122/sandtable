using System.Net;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.OrleansHost.Api;

namespace Cna.OrleansHost.Tests;

public sealed partial class CampaignDurableAuthorityJournalTests
{
    [Theory]
    [InlineData(1, 2UL, false)]
    [InlineData(1, 3UL, false)]
    [InlineData(12, 12345UL, false)]
    [InlineData(1, 106UL, true)]
    public async Task FreshHttpCampaignCompletesSuccessorFirstMovement(int initialTurn, ulong seed, bool raceToTheWells)
    {
        using var fixture = new JournalFixture();
        var clock = new ManualClock();
        var journal = fixture.Create(clock);
        var template = raceToTheWells ? new CampaignCreationRequest(1, "campaign-turn-successor-wells",
            Cna.Core.Rules.Cna1979Ruleset.Manifest.Hash, seed, "tp.race-to-the-wells.v1",
            "sha256:d61102e6537885077a8a6a6914a2f08af13cec4b2b0b5ef69e5f68149834f518",
            "rules-lab.content.race-to-the-wells.v1",
            "sha256:c302d76fe7c024e9fe3c8b8bbf3c42fbf415a941af4df929b6f75cc392c3800e",
            "race-to-the-wells") : TurnBoundaryRequest(initialTurn);
        var request = new CampaignCreationRequest(template.ContractVersion, template.CampaignId, template.RulesetHash,
            seed, template.SetupId, template.SetupHash, template.ContentPackId, template.ContentHash, template.ScenarioId);
        await using var outward = await OwnerHttpHarness.Start(journal, request.CampaignId);
        await outward.CreateCampaign(request, Timing(request), OperatorSecret);
        CampaignSeatCredential[] seats =
        [
            await outward.IssueAndRedeemSeat(CampaignActionAudience.Axis, OperatorSecret),
            await outward.IssueAndRedeemSeat(CampaignActionAudience.Commonwealth, OperatorSecret),
        ];
        var declarations = 0;
        var moved = false;
        for (var step = 0; step < 120; step++)
        {
            var candidates = new List<(CampaignSeatCredential Seat, string Stage, string ActionStage, string Key)>();
            foreach (var seat in seats)
            {
                var (status, body) = await outward.OpenForSeatResponse(seat);
                Assert.Equal(HttpStatusCode.OK, status);
                foreach (var entry in ParseOpen(body))
                {
                    Assert.False(entry.RuleNotImplemented);
                    if (entry.OpeningStage is "movement" or "second-movement" or "stage-entry-movement")
                    {
                        if (declarations == 4 && !moved && entry.OpeningStage == "stage-entry-movement")
                        {
                            foreach (var element in entry.Elements)
                                candidates.Add((seat, entry.OpeningStage, entry.ActionStage, element));
                        }
                        continue;
                    }
                    foreach (var key in entry.Elements)
                        candidates.Add((seat, entry.OpeningStage, entry.ActionStage, key));
                }
            }
            Assert.NotEmpty(candidates);
            Assert.Single(candidates.Select(candidate => candidate.Seat.Audience).Distinct());
            var selected = candidates.Where(value => value.Stage != "stage-entry-movement")
                .OrderBy(value => value.Key, StringComparer.Ordinal).Last();
            if (selected.Stage is "initiative-order" or "stage-entry-initiative-declaration") declarations++;
            if (declarations == 4 && selected.Stage == "stage-entry-movement-completion" && !moved)
            {
                foreach (var candidate in candidates.Where(value => value.Stage == "stage-entry-movement"))
                {
                    Assert.Equal(selected.Seat, candidate.Seat);
                    var opening = await QueryOpeningForOpenSeatTest(outward, candidate.Seat, candidate.Key, candidate.Stage);
                    Assert.NotEmpty(opening.Refs);
                    foreach (var actionRef in opening.Refs)
                    {
                        var result = await outward.SubmitResponse(candidate.Seat, candidate.Key, candidate.ActionStage, opening.Revision, actionRef);
                        if (result.Status == HttpStatusCode.Conflict)
                        {
                            // T3 explicitly rejects successor-turn Reaction. Do not change the owner-visible
                            // offer set based on hidden opposing state. The unsupported action is a separate gap.
                            Assert.Contains("rule-not-implemented", result.Body);
                            continue;
                        }
                        Assert.Equal(HttpStatusCode.OK, result.Status);
                        moved = true;
                        VerifyReplay();
                        break;
                    }
                    if (moved) break;
                }
                if (moved) continue;
            }
            var cut = await QueryOpeningForOpenSeatTest(outward, selected.Seat, selected.Key, selected.Stage);
            var action = cut.Refs[^1];
            if (selected.Stage is "reserve-designation" or "second-reserve" or "stage-entry-reserve")
            {
                var choices = cut.Visible.GetProperty("choices").EnumerateArray().ToArray();
                var complete = Array.FindIndex(choices, choice => choice.GetProperty("kind").GetString() == "complete");
                Assert.True(complete >= 0);
                action = cut.Refs[complete];
            }
            var successorOwnerStep = declarations == 4 && selected.Stage is "stage-entry-reserve" or "stage-entry-movement-completion";
            if (successorOwnerStep)
            {
                var other = Assert.Single(seats, seat => seat.Audience != selected.Seat.Audience);
                Assert.Equal(HttpStatusCode.Conflict, (await outward.OpeningResponse(other, selected.Key, selected.Stage)).Status);
                Assert.Equal(HttpStatusCode.Conflict, (await outward.SubmitResponse(other, selected.Key, selected.ActionStage, cut.Revision, action)).Status);
                Assert.Equal(HttpStatusCode.Conflict, (await outward.SubmitResponse(selected.Seat, selected.Key, selected.ActionStage, cut.Revision + 1, action)).Status);
            }
            var (accepted, response) = await outward.SubmitResponse(selected.Seat, selected.Key, selected.ActionStage, cut.Revision, action);
            Assert.True(accepted == HttpStatusCode.OK, $"{selected.Stage}: {accepted} {response}");
            if (successorOwnerStep)
                Assert.Equal((accepted, response), await outward.SubmitResponse(selected.Seat, selected.Key, selected.ActionStage, cut.Revision, action));
            if (declarations == 4)
            {
                var session = VerifyReplay();
                if (selected.Stage == "stage-entry-movement-completion")
                {
                    Assert.True(moved || seed == 2UL, "Expected a real successor Move before completion.");
                    Assert.Equal("land.position.operation-1.first-player.movement-and-combat.breakdown-determination",
                        CampaignExercises.QueryCheckpoint(session).PositionId);
                    var records = await fixture.ReadCanonicalCheckpointEvents(request.CampaignId);
                    AssertCheckpointTamper(session, records[^1]);
                    var pinnedPrefixes = new HashSet<int>();
                    await fixture.AssertEveryPersistedPendingPrefix(request, session,
                        prefixCheck: (prefix, live, cold) => TurnSuccessorViewGoldens.AssertPrefix(seed, prefix, live, cold, pinnedPrefixes));
                    TurnSuccessorViewGoldens.AssertComplete(seed, pinnedPrefixes);
                    TestContext.Current.TestOutputHelper?.WriteLine($"GT{initialTurn}, seed {seed}: movement accepted={moved}");
                    return;
                }
            }
        }
        throw new InvalidOperationException("Successor movement completion not reached.");

        ExerciseSession VerifyReplay()
        {
            var live = journal.ReadVerified(request.CampaignId);
            var cold = fixture.Open(clock).ReadVerified(request.CampaignId);
            AssertPendingPrefixParity(live, cold);
            var expected = CampaignExercises.Reconstruct(live);
            var actual = CampaignExercises.Reconstruct(cold);
            Assert.True(expected.IsVerified, expected.FailureReason.ToString());
            Assert.True(actual.IsVerified, actual.FailureReason.ToString());
            Assert.Equal(expected.EventStreamHash, actual.EventStreamHash);
            Assert.Equal(expected.ReconstructedSnapshotBytes, actual.ReconstructedSnapshotBytes);
            return cold;
        }
    }
}
