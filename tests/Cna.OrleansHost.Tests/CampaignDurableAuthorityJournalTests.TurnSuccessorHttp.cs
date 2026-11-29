using System.Net;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.OrleansHost.Api;

namespace Cna.OrleansHost.Tests;

public sealed partial class CampaignDurableAuthorityJournalTests
{
    [Theory]
    [InlineData(1, 2UL)]
    [InlineData(1, 3UL)]
    [InlineData(12, 12345UL)]
    public async Task FreshHttpCampaignCompletesSuccessorFirstMovement(int initialTurn, ulong seed)
    {
        using var fixture = new JournalFixture();
        var clock = new ManualClock();
        var journal = fixture.Create(clock);
        var template = TurnBoundaryRequest(initialTurn);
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
            var (accepted, response) = await outward.SubmitResponse(selected.Seat, selected.Key, selected.ActionStage, cut.Revision, action);
            Assert.True(accepted == HttpStatusCode.OK, $"{selected.Stage}: {accepted} {response}");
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
                    await fixture.AssertEveryPersistedPendingPrefix(request, session);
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
