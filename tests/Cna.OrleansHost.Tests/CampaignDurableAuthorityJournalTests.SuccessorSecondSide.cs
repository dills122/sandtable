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
    [Fact]
    public Task FreshHttpSeedTwoCompletesSuccessorSecondSideAndStageTwoPreamble() =>
        RunSuccessorFirstMovementHttp(1, 2UL, false, false, completeFirstSide: true, completeStageTwoPreamble: true);

    [Fact]
    public Task FreshHttpSeedThreeCompletesSuccessorSecondSideAndStageTwoPreamble() =>
        RunSuccessorFirstMovementHttp(1, 3UL, false, false, completeFirstSide: true, completeStageTwoPreamble: true);

    [Fact]
    public Task FreshHttpTurnThirteenCompletesSuccessorSecondSideAndStageTwoPreamble() =>
        RunSuccessorFirstMovementHttp(12, 12345UL, false, false, completeFirstSide: true, completeStageTwoPreamble: true);

    [Fact]
    public Task FreshWellsV2HttpCompletesSuccessorSecondSideAndStageTwoPreamble() =>
        RunSuccessorFirstMovementHttp(1, 106UL, true, false, wellsV2: true, completeFirstSide: true, completeStageTwoPreamble: true);

    [Fact]
    public Task FreshContactLabHttpCampaignExercisesSuccessorSecondSideRepeat() =>
        RunSuccessorFirstMovementHttp(1, 100UL, false, false, completeFirstSide: true,
            exerciseRuntimeBranch: true, completeStageTwoPreamble: true);

    [Fact]
    public Task FreshHttpCampaignResumesSuccessorSecondSideReaction() =>
        RunSuccessorFirstMovementHttp(1, 2UL, false, true, completeFirstSide: true, completeStageTwoPreamble: true);

    [Fact]
    public Task EveryAdvertisedSuccessorOwnerOptionIsAcceptedFromItsSampledHttpOpening() =>
        RunSuccessorFirstMovementHttp(1, 3UL, false, false, completeFirstSide: true,
            completeStageTwoPreamble: true, sampleOptions: true);

    [Fact]
    public Task EveryAdvertisedSecondSideContactOptionIsAcceptedFromItsSampledHttpOpening() =>
        RunSuccessorFirstMovementHttp(1, 100UL, false, false, completeFirstSide: true, exerciseRuntimeBranch: true,
            completeStageTwoPreamble: true, sampleOptions: true);

    private static async Task AssertSampledHttpOptions(OwnerHttpHarness outward, JournalFixture fixture,
        ManualClock clock, CampaignCreationRequest request, HashSet<string> sampledStages,
        List<(CampaignSeatCredential Seat, string Stage, string ActionStage, string Key)> advertised)
    {
        // Sample the first occurrence of each new route. Fork the exact authenticated
        // opening for each opaque option, including sibling routes at that same cut.
        foreach (var entry in advertised)
        {
            sampledStages.Add(entry.Stage);
            var options = await QueryOpeningForOpenSeatTest(outward, entry.Seat, entry.Key, entry.Stage);
            Assert.NotEmpty(options.Refs);
            foreach (var option in options.Refs)
            {
                using var fork = fixture.ForkSqliteOpening();
                await using var probe = await OwnerHttpHarness.Start(fork.Open(clock), request.CampaignId);
                var (status, body) = await probe.SubmitResponse(entry.Seat, entry.Key,
                    entry.ActionStage, options.Revision, option);
                Assert.True(status == HttpStatusCode.OK, $"{entry.Stage}/{entry.Key}: {status} {body}");
                Assert.True(CampaignExercises.Reconstruct(fork.Open(clock).ReadVerified(request.CampaignId)).IsVerified);
            }
        }
    }

    private static async Task AssertHistoricalSecondReserveAccepted(OwnerHttpHarness outward,
        JournalFixture fixture, CampaignCreationRequest request, ExerciseSession frontier, CampaignSeatCredential[] seats)
    {
        var position = CampaignExercises.QueryCheckpoint(frontier);
        var activeSide = CampaignHostObservation.Query(frontier, seats[0].Audience).Position!.ActiveSide;
        var owner = Assert.Single(seats, seat => seat.Audience.ToString().Equals(activeSide, StringComparison.OrdinalIgnoreCase));
        var waiting = Assert.Single(seats, seat => seat != owner);
        var waitingResponse = await outward.OpenForSeatResponse(waiting);
        Assert.Equal(HttpStatusCode.OK, waitingResponse.Status);
        Assert.Empty(ParseOpen(waitingResponse.Body));
        var expected = TurnSuccessorViewGoldens.AssertDiscoveryDelta(frontier, request, owner.Audience, 42);
        var ownerResponse = await outward.OpenForSeatResponse(owner);
        Assert.Equal(HttpStatusCode.OK, ownerResponse.Status);
        var offer = Assert.Single(ParseOpen(ownerResponse.Body));
        Assert.Equal(expected.OpeningStage, offer.OpeningStage);
        Assert.Equal(expected.ActionStage, offer.ActionStage);
        Assert.Equal(expected.ActingElementIds, offer.Elements);
        var actor = Assert.Single(offer.Elements);
        var opening = await QueryOpeningForOpenSeatTest(outward, owner, actor, offer.OpeningStage);
        var choices = opening.Visible.GetProperty("choices").EnumerateArray().ToArray();
        var complete = Array.FindIndex(choices, choice => choice.GetProperty("kind").GetString() == "complete");
        Assert.True(complete >= 0);
        var accepted = await outward.SubmitResponse(owner, actor, offer.ActionStage, opening.Revision, opening.Refs[complete]);
        Assert.True(accepted.Status == HttpStatusCode.OK, accepted.ToString());
        var history = await fixture.ReadCanonicalCheckpointEvents(request.CampaignId);
        var index = PendingOracleAssertions.HistoryCount(frontier);
        using var reserve = JsonDocument.Parse(history[index]);
        Assert.Equal(43, reserve.RootElement.GetProperty("contractVersion").GetInt32());
        Assert.Equal(position.PositionId, reserve.RootElement.GetProperty("positionId").GetString());
        Assert.Equal(activeSide, reserve.RootElement.GetProperty("side").GetString());

    }

    private static void AssertSecondSideHistory(IReadOnlyList<byte[]> records, int initialTurn,
        bool exerciseRuntimeBranch, bool exerciseSuccessorReaction)
    {
        var versions = records.Select(bytes =>
        {
            using var record = JsonDocument.Parse(bytes);
            return record.RootElement.GetProperty("contractVersion").GetInt32();
        }).ToArray();
        var secondBlock = versions.Skip(Array.LastIndexOf(versions, 43)).ToArray();
        Assert.Equal(43, secondBlock[0]);
        if (exerciseRuntimeBranch)
            foreach (var version in new[] { 14, 18, 22, 23, 24, 25, 29, 30, 31, 32 })
                Assert.Contains(version, secondBlock);
        if (exerciseSuccessorReaction)
        {
            Assert.Contains(44, secondBlock);
            Assert.Contains(59, secondBlock);
            Assert.Contains(60, secondBlock);
        }
        Assert.Equal(Enumerable.Range(49, 6), records.TakeLast(6).Select(record =>
        {
            using var json = JsonDocument.Parse(record);
            Assert.Equal(initialTurn + 1, json.RootElement.GetProperty("gameTurn").GetInt32());
            Assert.Equal(2, json.RootElement.GetProperty("operationStage").GetInt32());
            return json.RootElement.GetProperty("contractVersion").GetInt32();
        }));
    }

    // Select a legal HTTP option that exercises the player-owned branch of this synthetic fixture.
    private static bool OpensPlayerReaction(ExerciseSession session, CampaignActionAudience seat, string element, int index)
    {
        var head = CampaignExercises.QueryCheckpoint(session);
        var draft = CampaignHostAdapter.QueryStageEntryMovementOwnerDraft(session, seat, element);
        var action = new CampaignActionSubmission(1, head.CampaignId, head.StateVersion, head.PositionId, seat, draft.PrivateActionIds[index]);
        var trial = CampaignHostAdapter.SubmitStageEntryMovement(session, action, element);
        Assert.True(trial.IsAccepted);
        using var moved = JsonDocument.Parse(Assert.Single(trial.Evidence!.EventRecords));
        var window = moved.RootElement.GetProperty("reactionWindow");
        return window.ValueKind == JsonValueKind.Object && window.GetProperty("frozenOpportunities").GetArrayLength() > 0;
    }
}
