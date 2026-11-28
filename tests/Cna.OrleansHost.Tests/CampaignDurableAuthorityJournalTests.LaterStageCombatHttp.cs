using System.Net;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Exercises;
using Cna.Core.Rules;
using Cna.Core.Setups;
using Cna.OrleansHost.Api;

namespace Cna.OrleansHost.Tests;

public sealed partial class CampaignDurableAuthorityJournalTests
{
    [Theory]
    [InlineData(2, "first-player")]
    [InlineData(2, "second-player")]
    [InlineData(3, "first-player")]
    [InlineData(3, "second-player")]
    public async Task LaterStageCombatSelectionRunsThroughHttp(int stage, string role)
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
    public async Task LaterStageFirstSideRepeatHeadRetainsOccurrence(int stage, ulong seed)
    {
        var result = await DriveLaterStageCombatHttp(stage, "first-player", seed, repeatAtCycleControl: true);
        Assert.Contains("cycle-repeat", result.Visited);
    }

    private static async Task<(byte[] CanonicalBytes, string[] Visited)> DriveLaterStageCombatHttp(int stage, string role, ulong seed, bool repeatAtCycleControl = false)
    {
        using var fixture = new JournalFixture();
        var clock = new ManualClock();
        var journal = fixture.Create(clock);
        var request = PositiveCombatRequest(seed);
        if (repeatAtCycleControl)
        {
            // Use the existing synthetic fixture that proves the legacy Repeat path; keep
            // a distinct reserve element available for the later occurrence as in that proof.
            var setup = CampaignSetupSnapshotV6.FromDefinition(Cna1979BreakdownSetupCatalog.Definitions.Single(value =>
                value.SetupId == "rules-lab.breakdown.reaction.combat-double-fresh.v1"));
            request = new CampaignCreationRequest(1, "campaign-s3-nonlegacy-repeat", Cna1979Ruleset.Manifest.Hash,
                seed, setup.SetupId, setup.SetupHash, setup.Content.Pack.PackId, setup.Content.Pack.Hash, setup.Content.ScenarioId);
        }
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
                var prefixes = await fixture.AssertEveryPersistedPendingPrefix(request, live);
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
                if (repeatAtCycleControl && !designated && candidate.Opening == "stage-entry-reserve"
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
                var release = CampaignExercises.QueryPendingNativeCycleControl(head);
                Assert.True(release.HasRetainedCombatRandomCursor);
                var refused = CampaignExercises.SubmitNativeCycleControl(head, candidate.Seat.Audience,
                    CampaignNativeCycleControlChoiceV28.Repeat, "sha256:" + new string('0', 64));
                Assert.Equal(CampaignActionSubmissionRejectionReason.RuleNotImplemented, refused.RejectionReason);
                AssertPendingPair(head, fixture.Open(clock).ReadVerified(request.CampaignId));
            }
            if (repeatAtCycleControl && selected && candidate.Opening == "reserve-release") reference = opening.Refs[0];
            if (repeatAtCycleControl && selected && candidate.Opening == "cycle-control")
            {
                var choices = opening.Visible.GetProperty("choices").EnumerateArray()
                    .Select(choice => choice.GetString()).ToArray();
                var repeat = Array.FindIndex(choices, choice => string.Equals(choice, "Repeat", StringComparison.OrdinalIgnoreCase));
                Assert.True(repeat >= 0, $"{target} seed {seed}: no legal Repeat at {position}; choices={string.Join(',', choices)}");
                var (status, body) = await outward.SubmitResponse(candidate.Seat, candidate.Element,
                    candidate.Action, opening.Revision, opening.Refs[repeat]);
                Assert.True(status == HttpStatusCode.OK, $"{target} seed {seed}: {status}: {body}");
                var repeated = journal.ReadVerified(request.CampaignId);
                Assert.IsType<CampaignNativeCycleControlV28>(repeated.CurrentHistory[^1]);
                Assert.Equal(CampaignNativeCycleControlChoiceV28.Repeat, ((CampaignNativeCycleControlV28)repeated.CurrentHistory[^1]).Choice);
                Assert.EndsWith("movement-and-combat.movement", CampaignExercises.QueryCheckpoint(repeated).PositionId);
                VerifyReplay(repeated, CampaignExercises.QueryCheckpoint(repeated).PositionId);
                var records = await fixture.ReadCanonicalCheckpointEvents(request.CampaignId);
                var prefixes = await fixture.AssertEveryPersistedPendingPrefix(request, repeated);
                TestContext.Current.TestOutputHelper?.WriteLine($"{target} seed {seed} Repeat: {prefixes} persisted prefixes");
                visited.Add("cycle-repeat");
                return (records.SelectMany(value => value).ToArray(), visited.Order().ToArray());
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
