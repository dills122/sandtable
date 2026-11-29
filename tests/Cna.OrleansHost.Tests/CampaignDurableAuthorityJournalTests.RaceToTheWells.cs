using System.Net;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Rules;
using Cna.OrleansHost.Api;

namespace Cna.OrleansHost.Tests;

public sealed partial class CampaignDurableAuthorityJournalTests
{
    [Fact]
    public async Task ContactLabDirectedCombatReplaysThroughHttp()
    {
        const ulong seed = 66;
        var request = new CampaignCreationRequest(1, "campaign-wells-contact-lab", Cna1979Ruleset.Manifest.Hash, seed,
            "tp.race-to-the-wells.contact-lab.v1", "sha256:9957cbe804082fe1286c62febe53f95ae08d803238a9d29ec9540b7753b2961d",
            "rules-lab.content.race-to-the-wells.contact-lab.v1", "sha256:634e276e7671f40ecd4e49bc306ab99bbc53b02df5f5a738a2c5ae1a88c36960",
            "race-to-the-wells-contact-lab");
        var result = await DriveCombatTurnBoundary(seed, stopAfterCombat: true, requestOverride: request);
        Assert.Contains("combat-selection", result.Visited);
        Assert.Contains("force-assignment:Axis", result.Visited);
        Assert.Contains("force-assignment:Commonwealth", result.Visited);
        Assert.Contains(result.Visited, stage => stage is "post-assault-retreat" or "custody");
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
