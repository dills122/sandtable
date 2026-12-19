using System.Net;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Rules;
using Cna.OrleansHost.Api;

namespace Cna.OrleansHost.Tests;

public sealed partial class CampaignDurableAuthorityJournalTests
{
    [Theory]
    [InlineData(66ul, "custody")]
    [InlineData(6ul, "post-assault-retreat")]
    public async Task ContactLabDirectedCombatReplaysThroughHttp(ulong seed, string expectedBranch)
    {
        var request = new CampaignCreationRequest(1, "campaign-wells-contact-lab", Cna1979Ruleset.Manifest.Hash, seed,
            "tp.race-to-the-wells.contact-lab.v1", "sha256:45949317b83635769298a708370530a085c0aba56628cb7fa0de8b79cab65e17",
            "rules-lab.content.race-to-the-wells.contact-lab.v1", "sha256:b0fa34eed06568260c862e4f4bc7b147e07f0c5f3e5f675d98e478709517cb56",
            "race-to-the-wells-contact-lab");
        var result = await DriveCombatTurnBoundary(seed, stopAfterCombat: true, requestOverride: request);
        Assert.Contains("combat-selection", result.Visited);
        Assert.Contains("force-assignment:Axis", result.Visited);
        Assert.Contains("force-assignment:Commonwealth", result.Visited);
        Assert.Contains(expectedBranch, result.Visited);
    }

    [Fact]
    public async Task RaceToTheWellsCreatesAndDiscoversBothSeatsThroughHttp()
    {
        using var fixture = new JournalFixture();
        var journal = fixture.Create(new ManualClock());
        var request = new CampaignCreationRequest(1, "campaign-race-to-the-wells", Cna1979Ruleset.Manifest.Hash, 12345,
            "tp.race-to-the-wells.v1", "sha256:d61102e6537885077a8a6a6914a2f08af13cec4b2b0b5ef69e5f68149834f518",
            "rules-lab.content.race-to-the-wells.v1", "sha256:c302d76fe7c024e9fe3c8b8bbf3c42fbf415a941af4df929b6f75cc392c3800e",
            "race-to-the-wells");
        await using var outward = await OwnerHttpHarness.Start(journal, request.CampaignId);
        await outward.CreateCampaign(request, Timing(request), OperatorSecret);
        var axis = await outward.IssueAndRedeemSeat(CampaignActionAudience.Axis, OperatorSecret);
        var commonwealth = await outward.IssueAndRedeemSeat(CampaignActionAudience.Commonwealth, OperatorSecret);
        var axisObservation = await ReadObservation(outward, axis);
        var commonwealthObservation = await ReadObservation(outward, commonwealth);
        Assert.Equal(HttpStatusCode.OK, axisObservation.Status);
        Assert.Equal(HttpStatusCode.OK, commonwealthObservation.Status);
        // Only the v2 pack publishes a board, tally, turn card or strength (#748).
        AssertNoScenarioCut(axisObservation.Body);
        AssertNoScenarioCut(commonwealthObservation.Body);
        Assert.Contains("north-rifle-01", axisObservation.Body);
        Assert.DoesNotContain("south-rifle-01", axisObservation.Body);
        Assert.Contains("south-rifle-01", commonwealthObservation.Body);
        Assert.DoesNotContain("north-rifle-01", commonwealthObservation.Body);

        var axisOpen = await Open(axis);
        var commonwealthOpen = await Open(commonwealth);
        var (winner, loser, winnerOpen, loserOpen) = axisOpen.Count > 0
            ? (axis, commonwealth, axisOpen, commonwealthOpen) : (commonwealth, axis, commonwealthOpen, axisOpen);
        Assert.Empty(loserOpen);
        var initiative = Assert.Single(winnerOpen);
        Assert.Equal("initiative-order", initiative.OpeningStage);
        Assert.False(initiative.RuleNotImplemented);
        Assert.Equal(["land.initiative-order"], initiative.Elements);
        var (revision, refs, visible) = await QueryOpeningForOpenSeatTest(outward, winner, initiative.Elements[0], initiative.OpeningStage);
        var choices = visible.GetProperty("choices").EnumerateArray().Select(value => value.GetString()).ToArray();
        var actLast = Array.IndexOf(choices, "act-last");
        Assert.True(actLast >= 0);
        var (submitStatus, submitBody) = await outward.SubmitResponse(winner, initiative.Elements[0],
            initiative.OpeningStage, revision, refs[actLast]);
        Assert.True(submitStatus == HttpStatusCode.OK, submitBody);
        Assert.Empty(await Open(winner));
        var reserve = Assert.Single(await Open(loser));
        Assert.Equal("reserve-designation", reserve.OpeningStage);
        Assert.False(reserve.RuleNotImplemented);
        Assert.Equal(["land.reserve-designation"], reserve.Elements);
        Assert.Equal(HttpStatusCode.OK, (await outward.OpeningResponse(loser, reserve.Elements[0], reserve.OpeningStage)).Status);

        async Task<List<(string OpeningStage, string ActionStage, string[] Elements, bool RuleNotImplemented)>> Open(
            CampaignSeatCredential seat)
        {
            var (status, body) = await outward.OpenForSeatResponse(seat);
            Assert.True(status == HttpStatusCode.OK, body);
            return ParseOpen(body);
        }
    }
}
