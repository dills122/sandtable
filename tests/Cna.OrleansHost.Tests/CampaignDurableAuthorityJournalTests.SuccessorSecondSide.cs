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
    public Task FreshContactLabHttpCampaignExercisesSuccessorSecondSideRepeat() => RunContactJourney(OptionSample.None);

    [Fact]
    public Task FreshHttpCampaignResumesSuccessorSecondSideReaction() =>
        RunSuccessorFirstMovementHttp(1, 2UL, false, true, completeFirstSide: true, completeStageTwoPreamble: true);

    [Fact]
    public Task EveryAdvertisedSuccessorOwnerOptionIsAcceptedFromItsSampledHttpOpening() =>
        RunSuccessorFirstMovementHttp(1, 3UL, false, false, completeFirstSide: true,
            completeStageTwoPreamble: true, optionSample: OptionSample.All);

    [Fact]
    public Task EvenIndexedSecondSideContactOptionsAreAcceptedFromSampledHttpOpenings() =>
        RunContactJourney(OptionSample.Even);

    [Fact]
    public Task OddIndexedSecondSideContactOptionsAreAcceptedFromSampledHttpOpenings() =>
        RunContactJourney(OptionSample.Odd);

    // These three rows share one pinned event stream. The first verifies every persisted prefix.
    // The parity rows submit every option from its own fork and replay the accepted branch cold.
    private static Task RunContactJourney(OptionSample sample) =>
        RunSuccessorFirstMovementHttp(1, 100UL, false, false, completeFirstSide: true, exerciseRuntimeBranch: true,
            completeStageTwoPreamble: true, optionSample: sample);

    private static bool IncludesOrdinal(OptionSample sample, int ordinal) => sample switch
    {
        OptionSample.Even => ordinal % 2 == 0,
        OptionSample.Odd => ordinal % 2 != 0,
        _ => true,
    };

    private enum OptionSample { None, All, Even, Odd }

    private static async Task<int> AssertSampledHttpOptions(OwnerHttpHarness outward, JournalFixture fixture,
        ManualClock clock, CampaignCreationRequest request, HashSet<string> sampledStages,
        List<(CampaignSeatCredential Seat, string Stage, string ActionStage, string Key)> advertised,
        OptionSample sample, int optionOrdinal)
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
                // Each independently scheduled contact row enumerates the same choices in
                // discovery order. Splitting the ordinal stream also distributes singleton cuts.
                if (!IncludesOrdinal(sample, optionOrdinal++)) continue;
                using var fork = fixture.ForkSqliteOpening();
                var journal = fork.Open(clock);
                await using var probe = await OwnerHttpHarness.Start(journal, request.CampaignId);
                var (status, body) = await probe.SubmitResponse(entry.Seat, entry.Key,
                    entry.ActionStage, options.Revision, option);
                Assert.True(status == HttpStatusCode.OK, $"{entry.Stage}/{entry.Key}: {status} {body}");
                var live = CampaignExercises.Reconstruct(journal.ReadVerified(request.CampaignId));
                var cold = CampaignExercises.Reconstruct(fork.Open(clock).ReadVerified(request.CampaignId));
                Assert.True(live.IsVerified);
                Assert.True(cold.IsVerified);
                Assert.Equal(live.EventStreamHash, cold.EventStreamHash);
                Assert.Equal(live.ReconstructedSnapshotBytes, cold.ReconstructedSnapshotBytes);
            }
        }
        return optionOrdinal;
    }

    private static async Task AssertHistoricalReserveAccepted(OwnerHttpHarness outward,
        JournalFixture fixture, ManualClock clock, CampaignCreationRequest request, ExerciseSession frontier, CampaignSeatCredential[] seats, int sourceVersion,
        OptionSample previewSample = OptionSample.All)
    {
        var position = CampaignExercises.QueryCheckpoint(frontier);
        var activeSide = CampaignHostObservation.Query(frontier, seats[0].Audience).Position!.ActiveSide;
        var owner = Assert.Single(seats, seat => seat.Audience.ToString().Equals(activeSide, StringComparison.OrdinalIgnoreCase));
        var waiting = Assert.Single(seats, seat => seat != owner);
        Assert.Equal(sourceVersion, position.ContractVersion);
        var expected = TurnSuccessorViewGoldens.AssertDiscoveryDelta(frontier, request, owner.Audience, sourceVersion);
        var index = PendingOracleAssertions.HistoryCount(frontier);
        var previewReserveEvents = new List<byte[]>();
        if (sourceVersion == 54 && fixture.UsesSqlite)
        {
            var hashes = TurnSuccessorViewGoldens.PreviewHashes(frontier, request, owner.Audience);
            var originalHistory = await fixture.ReadCanonicalCheckpointEvents(request.CampaignId);
            for (var i = 0; i < hashes.Count; i++)
            {
                if (!IncludesOrdinal(previewSample, i)) continue;
                var prefix = index - 1 - hashes.Count + i;
                using var fork = fixture.ForkSqliteOpening(request.CampaignId, prefix);
                var probe = fork.Open(clock);
                var before = CampaignExercises.Reconstruct(probe.ReadVerified(request.CampaignId));
                Assert.True(before.IsVerified);
                Assert.Equal(hashes[i], before.EventStreamHash);
                await using var http = await OwnerHttpHarness.Start(probe, request.CampaignId);
                await AcceptReserve(http);
                var live = CampaignExercises.Reconstruct(probe.ReadVerified(request.CampaignId));
                var cold = CampaignExercises.Reconstruct(fork.Open(clock).ReadVerified(request.CampaignId));
                Assert.True(live.IsVerified && cold.IsVerified);
                Assert.Equal(live.EventStreamHash, cold.EventStreamHash);
                Assert.Equal(live.ReconstructedSnapshotBytes, cold.ReconstructedSnapshotBytes);
                var forkedHistory = await fork.ReadCanonicalCheckpointEvents(request.CampaignId);
                Assert.Equal(index + 1, forkedHistory.Length);
                for (var step = prefix + 1; step < index; step++)
                    Assert.Equal(originalHistory[step], forkedHistory[step]);
                previewReserveEvents.Add(forkedHistory[index]);
            }
        }
        await AcceptReserve(outward);
        var history = await fixture.ReadCanonicalCheckpointEvents(request.CampaignId);
        Assert.All(previewReserveEvents, bytes => Assert.Equal(history[index], bytes));
        using var reserve = JsonDocument.Parse(history[index]);
        Assert.Equal(sourceVersion == 54 ? 58 : 43, reserve.RootElement.GetProperty("contractVersion").GetInt32());
        Assert.Equal(position.PositionId, reserve.RootElement.GetProperty("positionId").GetString());
        Assert.Equal(activeSide, reserve.RootElement.GetProperty("side").GetString());

        async Task AcceptReserve(OwnerHttpHarness http)
        {
            var waitingResponse = await http.OpenForSeatResponse(waiting);
            Assert.Equal(HttpStatusCode.OK, waitingResponse.Status);
            Assert.Empty(ParseOpen(waitingResponse.Body));
            var ownerResponse = await http.OpenForSeatResponse(owner);
            Assert.Equal(HttpStatusCode.OK, ownerResponse.Status);
            var offer = Assert.Single(ParseOpen(ownerResponse.Body));
            Assert.Equal(expected.OpeningStage, offer.OpeningStage);
            Assert.Equal(expected.ActionStage, offer.ActionStage);
            Assert.Equal(expected.ActingElementIds, offer.Elements);
            Assert.Equal(expected.RuleNotImplemented, offer.RuleNotImplemented);
            var actor = Assert.Single(offer.Elements);
            var opening = await QueryOpeningForOpenSeatTest(http, owner, actor, offer.OpeningStage);
            var choices = opening.Visible.GetProperty("choices").EnumerateArray().ToArray();
            var complete = Array.FindIndex(choices, choice => choice.GetProperty("kind").GetString() == "complete");
            Assert.True(complete >= 0);
            var accepted = await http.SubmitResponse(owner, actor, offer.ActionStage, opening.Revision, opening.Refs[complete]);
            Assert.True(accepted.Status == HttpStatusCode.OK, accepted.ToString());
        }
    }

    private static void AssertSecondSideHistory(byte[][] records, int initialTurn,
        bool exerciseRuntimeBranch, bool exerciseSuccessorReaction)
    {
        var versions = records.Select(bytes =>
        {
            using var record = JsonDocument.Parse(bytes);
            return record.RootElement.GetProperty("contractVersion").GetInt32();
        }).ToArray();
        var reserveIndex = Array.LastIndexOf(versions, 43);
        Assert.True(reserveIndex >= 0);
        using var secondReserve = JsonDocument.Parse(records[reserveIndex]);
        Assert.Equal("land.position.operation-1.second-player.reserve-designation",
            secondReserve.RootElement.GetProperty("positionId").GetString());
        var secondBlock = versions[reserveIndex..];
        foreach (var version in new[] { 45, 46, 47, 27, 28, 41, 42 })
            Assert.Contains(version, secondBlock);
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
        if (window.ValueKind != JsonValueKind.Object || window.GetProperty("frozenOpportunities").GetArrayLength() == 0)
            return false;
        var reacting = seat == CampaignActionAudience.Axis ? CampaignActionAudience.Commonwealth : CampaignActionAudience.Axis;
        var reply = CampaignHostAdapter.QueryReactionOwnerDraft(trial.SuccessorSession!, reacting);
        using var visible = JsonDocument.Parse(reply.VisibleBytes);
        return visible.RootElement.GetProperty("choices").EnumerateArray().Any(choice => choice.GetProperty("kind").GetString() == "move");
    }
}
