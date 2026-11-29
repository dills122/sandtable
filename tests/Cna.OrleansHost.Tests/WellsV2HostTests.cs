using System.Globalization;
using System.Net;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Rules;
using Cna.OrleansHost.Api;

namespace Cna.OrleansHost.Tests;

public sealed partial class CampaignDurableAuthorityJournalTests
{
    [Fact]
    public async Task WellsV2DirectedContactReplaysThroughHttp()
    {
        const ulong seed = 66;
        var request = new CampaignCreationRequest(1, "campaign-wells-v2", Cna1979Ruleset.Manifest.Hash, seed,
            "tp.race-to-the-wells.v2", "sha256:211a31dd6b296a315b76dcdfe18b2de492411c691508d40e6397ae9ab08dc749",
            "rules-lab.content.race-to-the-wells.v2", "sha256:6364d94a0c46e5fcc2e8e21929823d0755aa1c3d1ad6904fbc296e580160f3ce",
            "race-to-the-wells-v2");
        using var fixture = new JournalFixture();
        var clock = new ManualClock();
        var journal = fixture.Create(clock);
        await using var outward = await OwnerHttpHarness.Start(journal, request.CampaignId);
        await outward.CreateCampaign(request, Timing(request), OperatorSecret);
        CampaignSeatCredential[] seats =
        [
            await outward.IssueAndRedeemSeat(CampaignActionAudience.Axis, OperatorSecret),
            await outward.IssueAndRedeemSeat(CampaignActionAudience.Commonwealth, OperatorSecret),
        ];
        var rows = new Dictionary<string, int>(StringComparer.Ordinal)
        {
            ["north-rifle-01"] = 3,
            ["south-rifle-01"] = 33,
        };
        var declarations = 0;
        int? contactReadyDeclaration = null;
        var selected = false;
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var trace = new List<string>();
        for (var step = 0; step < 350; step++)
        {
            var candidates = new List<(CampaignSeatCredential Seat, string Opening, string Action, string Element)>();
            var moved = false;
            foreach (var seat in seats)
            {
                var (status, body) = await outward.OpenForSeatResponse(seat);
                Assert.True(status == HttpStatusCode.OK, body);
                foreach (var entry in ParseOpen(body))
                {
                    Assert.False(entry.RuleNotImplemented, entry.OpeningStage);
                    if (entry.OpeningStage is "movement" or "second-movement" or "stage-entry-movement")
                    {
                        foreach (var element in entry.Elements.Where(rows.ContainsKey))
                        {
                            var north = element.StartsWith("north-", StringComparison.Ordinal);
                            var target = north ? 17 : 18;
                            if (rows[element] == target) continue;
                            var next = rows[element] + (north ? 1 : -1);
                            var destination = $"c02-r{next.ToString("D2", CultureInfo.InvariantCulture)}";
                            var move = await QueryOpeningForOpenSeatTest(outward, seat, element, entry.OpeningStage);
                            var offers = move.Visible.GetProperty("movementOffers").EnumerateArray().ToArray();
                            var index = Array.FindIndex(offers, value => value.GetProperty("destinationLocationId").GetString() == destination);
                            if (index < 0) continue;
                            var submission = await outward.SubmitResponse(seat, element, entry.ActionStage, move.Revision, move.Refs[index]);
                            Assert.True(submission.Status == HttpStatusCode.OK, submission.Body);
                            rows[element] = next;
                            moved = true;
                            if (rows["north-rifle-01"] == 17 && rows["south-rifle-01"] == 18)
                                contactReadyDeclaration = declarations + 1;
                            break;
                        }
                        if (moved) break;
                        continue;
                    }
                    foreach (var element in entry.Elements)
                        candidates.Add((seat, entry.OpeningStage, entry.ActionStage, element));
                }
                if (moved) break;
            }
            if (moved) continue;
            Assert.True(candidates.Count > 0, string.Join(',', trace));
            var candidate = candidates.OrderBy(value => value.Element, StringComparer.Ordinal).First();
            var stage = candidate.Opening;
            trace.Add(stage);
            if (stage is "initiative-order" or "stage-entry-initiative-declaration") declarations++;
            if (selected && stage == "cycle-control")
            {
                Assert.Contains("force-assignment:Axis", visited);
                Assert.Contains("force-assignment:Commonwealth", visited);
                Assert.True(visited.Contains("custody") || visited.Contains("post-assault-retreat"), string.Join(',', visited));
                var live = journal.ReadVerified(request.CampaignId);
                var cold = fixture.Open(clock).ReadVerified(request.CampaignId);
                AssertPendingPrefixParity(live, cold);
                var expected = CampaignExercises.Reconstruct(live);
                var actual = CampaignExercises.Reconstruct(cold);
                Assert.True(expected.IsVerified, expected.FailureReason.ToString());
                Assert.True(actual.IsVerified, actual.FailureReason.ToString());
                Assert.Equal(expected.EventStreamHash, actual.EventStreamHash);
                Assert.Equal(expected.ReconstructedSnapshotBytes, actual.ReconstructedSnapshotBytes);
                return;
            }
            var opening = await QueryOpeningForOpenSeatTest(outward, candidate.Seat, candidate.Element, stage);
            Assert.NotEmpty(opening.Refs);
            var reference = stage is "force-assignment" or "post-assault-retreat" or "custody" ? opening.Refs[0] : opening.Refs[^1];
            if (stage is "reserve-designation" or "second-reserve" or "stage-entry-reserve")
            {
                var choices = opening.Visible.GetProperty("choices").EnumerateArray()
                    .Select(choice => choice.GetProperty("kind").GetString()).ToArray();
                reference = opening.Refs[Array.IndexOf(choices, "complete")];
            }
            if (stage == "combat-selection" && !selected && contactReadyDeclaration <= declarations && opening.Refs.Length > 1)
            {
                reference = opening.Refs[0];
                selected = true;
            }
            var (accepted, response) = await outward.SubmitResponse(candidate.Seat, candidate.Element,
                candidate.Action, opening.Revision, reference);
            Assert.True(accepted == HttpStatusCode.OK, $"{stage}: {response}; declaration {declarations}; " +
                $"{string.Join(',', rows.Select(pair => $"{pair.Key}={pair.Value}"))}; trace: {string.Join(',', trace)}");
            visited.Add(stage);
            if (stage == "force-assignment") visited.Add($"{stage}:{candidate.Seat.Audience}");
        }
        throw new InvalidOperationException($"V2 contact did not settle: {string.Join(',', trace)}");
    }
}
