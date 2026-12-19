using System.Net;
using Cna.Core.Actions;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Tests.Exercises.Sequencing;
using Cna.OrleansHost.Api;

namespace Cna.OrleansHost.Tests;

public sealed partial class CampaignDurableAuthorityJournalTests
{
    [Fact]
    public Task LaterStageCombatSelectionRunsThroughHttpStageTwoFirstSide() =>
        AssertLaterStageCombatSelectionThroughHttp(2, "first-player");

    [Fact]
    public Task LaterStageCombatSelectionRunsThroughHttpStageTwoSecondSide() =>
        AssertLaterStageCombatSelectionThroughHttp(2, "second-player");

    [Fact]
    public Task LaterStageCombatSelectionRunsThroughHttpStageThreeFirstSide() =>
        AssertLaterStageCombatSelectionThroughHttp(3, "first-player");

    [Fact]
    public Task LaterStageCombatSelectionRunsThroughHttpStageThreeSecondSide() =>
        AssertLaterStageCombatSelectionThroughHttp(3, "second-player");

    private static async Task AssertLaterStageCombatSelectionThroughHttp(int stage, string role)
    {
        var custodySeed = stage == 2 ? 66ul : 83ul;
        var retreatSeed = stage == 2 ? 5ul : 12345ul;
        var first = await DriveLaterStageCombatHttp(stage, role, custodySeed);
        Assert.Contains("custody", first.Visited);
        var repeat = await DriveLaterStageCombatHttp(stage, role, custodySeed);
        Assert.Equal(first.CanonicalBytes, repeat.CanonicalBytes);
        Assert.Equal(first.Visited, repeat.Visited);
        var alternate = await DriveLaterStageCombatHttp(stage, role, retreatSeed);
        Assert.Contains("post-assault-retreat", alternate.Visited);
    }

    [Theory]
    [InlineData(2, 66ul)]
    [InlineData(3, 83ul)]
    public async Task LaterStageFirstSideRepeatIsNeitherOfferedNorAccepted(int stage, ulong seed)
    {
        // #779: the initial turn has no repeated cycle here. Repeat used to be offered and
        // accepted, then left both seats without a decision. The occurrence now finishes.
        var result = await DriveLaterStageCombatHttp(stage, "first-player", seed, repeatAtCycleControl: true);
        Assert.Contains("cycle-repeat-refused", result.Visited);
        Assert.Contains("cycle-control", result.Visited);
        Assert.Contains("post-combat-pass", result.Visited);
    }

    [Theory]
    [InlineData(2, 66ul)]
    [InlineData(3, 83ul)]
    public async Task LaterStageSecondRoleReserveReleaseBuilderMatchesLegacy(int stage, ulong seed)
    {
        var result = await DriveLaterStageCombatHttp(stage, "second-player", seed, designateTargetReserve: true);
        Assert.Contains("reserve-release", result.Visited);
    }

    private static async Task<(byte[] CanonicalBytes, string[] Visited)> DriveLaterStageCombatHttp(int stage, string role, ulong seed,
        bool repeatAtCycleControl = false, bool designateTargetReserve = false)
    {
        using var fixture = new JournalFixture();
        var clock = new ManualClock();
        var journal = fixture.Create(clock);
        var request = PositiveCombatRequest(seed);
        if (repeatAtCycleControl || designateTargetReserve)
            request = PendingOracleAssertions.DoubleFreshRequest(seed);
        await using var outward = await OwnerHttpHarness.Start(journal, request.CampaignId);
        await outward.CreateCampaign(request, Timing(request), OperatorSecret);
        CampaignSeatCredential[] seats =
        [
            await outward.IssueAndRedeemSeat(CampaignActionAudience.Axis, OperatorSecret),
            await outward.IssueAndRedeemSeat(CampaignActionAudience.Commonwealth, OperatorSecret),
        ];
        var target = $"land.position.operation-{stage}.{role}.";
        var selected = false;
        var designated = false;
        var visited = new HashSet<string>();
        for (var step = 0; step < 112; step++)
        {
            var live = journal.ReadVerified(request.CampaignId);
            var checkpoint = CampaignExercises.QueryCheckpoint(live);
            var position = checkpoint.PositionId;
            var inTarget = position.StartsWith(target, StringComparison.Ordinal);
            if (selected && !inTarget)
            {
                Assert.Contains("retreat-before-assault", visited);
                Assert.Contains("force-assignment", visited);
                Assert.Contains("post-combat-pass", visited);
                VerifyReplay(live, position);
                var canonical = await fixture.ReadCanonicalCheckpointEvents(request.CampaignId);
                var prefixes = designateTargetReserve
                    ? await fixture.AssertEveryPersistedPendingPrefix(request, live, "s7c-later-second-release", buildersOnly: true)
                    : await fixture.AssertEveryPersistedPendingPrefix(request, live);
                TestContext.Current.TestOutputHelper?.WriteLine($"{target} seed {seed}: {prefixes} persisted prefixes");
                return (canonical.SelectMany(value => value).ToArray(), visited.Order().ToArray());
            }

            var candidates = new List<(CampaignSeatCredential Seat, string Opening, string Action, string Element)>();
            foreach (var seat in seats)
            {
                var (status, body) = await outward.OpenForSeatResponse(seat);
                Assert.True(status == HttpStatusCode.OK, $"{position}: {status} {body}");
                foreach (var entry in ParseOpen(body))
                {
                    Assert.False(entry.RuleNotImplemented, $"{position}: {entry.OpeningStage}");
                    if (entry.OpeningStage is "movement" or "second-movement" or "stage-entry-movement") continue;
                    foreach (var element in entry.Elements)
                        candidates.Add((seat, entry.OpeningStage, entry.ActionStage, element));
                }
            }
            Assert.True(candidates.Count > 0, $"No owner opening at {position}.");
            var candidate = candidates.OrderBy(value => value.Element, StringComparer.Ordinal).First();
            var opening = await QueryOpeningForOpenSeatTest(outward, candidate.Seat, candidate.Element, candidate.Opening);
            Assert.NotEmpty(opening.Refs);
            var reference = candidate.Opening is "force-assignment" or "post-assault-retreat" or "custody"
                ? opening.Refs[0] : opening.Refs[^1];
            if (repeatAtCycleControl && candidate.Opening == "stage-entry-initiative-declaration"
                && position.StartsWith($"land.position.operation-{stage}.", StringComparison.Ordinal))
                reference = opening.Refs[0];
            if (candidate.Opening is "reserve-designation" or "second-reserve" or "stage-entry-reserve")
            {
                var choices = opening.Visible.GetProperty("choices").EnumerateArray()
                    .Select(choice => choice.GetProperty("kind").GetString()).ToArray();
                reference = opening.Refs[Array.IndexOf(choices, "complete")];
                if ((repeatAtCycleControl || designateTargetReserve) && !designated && candidate.Opening == "stage-entry-reserve"
                    && CampaignExercises.QueryCheckpoint(journal.ReadVerified(request.CampaignId)).PositionId.StartsWith(target, StringComparison.Ordinal))
                {
                    var options = opening.Visible.GetProperty("choices").EnumerateArray().ToArray();
                    var index = Array.FindIndex(options, choice => choice.GetProperty("kind").GetString() == "designate"
                        && choice.GetProperty("elementId").GetString()!.EndsWith("-second", StringComparison.Ordinal));
                    Assert.True(index >= 0, $"{target}: no separate reserve element was offered.");
                    reference = opening.Refs[index];
                    designated = true;
                }
            }
            if (candidate.Opening == "combat-selection" && inTarget && !selected)
            {
                Assert.True(opening.Refs.Length > 1, $"No attack offer at {position} for {candidate.Element}.");
                reference = opening.Refs[0];
                selected = true;
            }
            if (selected && role == "second-player" && candidate.Opening == "cycle-control")
            {
                var head = journal.ReadVerified(request.CampaignId);
                await AssertUnsupportedRepeatRefusal(fixture, outward, head, candidate.Seat, candidate.Element, opening);
                AssertPendingPair(head, fixture.Open(clock).ReadVerified(request.CampaignId));
            }
            if (designateTargetReserve && selected && candidate.Opening == "reserve-release")
                Assert.True(CampaignHostAdapter.TimeoutNativeReserveRelease(live, null,
                    -1, -1, -1, null, "reserve-release-unavailable").IsAccepted);
            if (repeatAtCycleControl && selected && candidate.Opening == "reserve-release") reference = opening.Refs[0];
            if (repeatAtCycleControl && selected && candidate.Opening == "cycle-control")
            {
                // The movement witness and retained Combat cursor exist, so only the role predicate withholds Repeat.
                var head = journal.ReadVerified(request.CampaignId);
                PendingOracleAssertions.AssertRepeatWitnessExists(head);
                await AssertUnsupportedRepeatRefusal(fixture, outward, head, candidate.Seat, candidate.Element, opening);
                AssertPendingPair(head, fixture.Open(clock).ReadVerified(request.CampaignId));
                visited.Add("cycle-repeat-refused");
            }
            if (selected)
            {
                visited.Add(candidate.Opening);
                VerifyReplay(live, position);
                foreach (var listed in candidates)
                {
                    var advertised = await QueryOpeningForOpenSeatTest(outward, listed.Seat, listed.Element, listed.Opening);
                    Assert.NotEmpty(advertised.Refs);
                    var other = seats.Single(seat => seat != listed.Seat);
                    Assert.Equal(HttpStatusCode.Conflict, (await outward.OpeningResponse(other, listed.Element, listed.Opening)).Status);
                }
            }
            var (accepted, response) = await outward.SubmitResponse(candidate.Seat, candidate.Element,
                candidate.Action, opening.Revision, reference);
            Assert.True(accepted == HttpStatusCode.OK, $"{position}/{candidate.Opening}: {accepted} {response}");
        }
        throw new InvalidOperationException($"Did not complete target occurrence {target}.");

        void VerifyReplay(ExerciseSession live, string position)
        {
            var cold = fixture.Open(clock).ReadVerified(request.CampaignId);
            AssertPendingPrefixParity(live, cold);
            var replay = CampaignExercises.Reconstruct(cold);
            var authoritative = CampaignExercises.Reconstruct(live);
            Assert.True(replay.IsVerified, $"{position}: {replay.FailureReason}");
            Assert.True(authoritative.IsVerified, $"{position}: {authoritative.FailureReason}");
            Assert.Equal(authoritative.EventStreamHash, replay.EventStreamHash);
            Assert.Equal(authoritative.ReconstructedSnapshotBytes, replay.ReconstructedSnapshotBytes);
            Assert.Equal(position, CampaignExercises.QueryCheckpoint(cold).PositionId);
        }
    }
}
