using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Hosting;
using Cna.OrleansHost.Api;

namespace Cna.OrleansHost.Tests;

// The Race to the Wells v2 layout, tally, turn card and own strength in the seat observation (#748).
public sealed partial class CampaignDurableAuthorityJournalTests
{
    private const string WellsV2LayoutHash = "b4db85c8a7b97210e079e8f2f07df2c21d22b674ea8ef4414378bbc2ba739cc9";
    private static readonly string[] WellsV2Wells = ["c02-r07", "c06-r07", "c10-r07"];
    private static readonly string[] ScenarioProperties = ["layoutVersion", "layoutHash", "layout", "tally", "turnCard"];
    private static readonly string[] ScenarioSides = ["axis", "commonwealth"];
    private static readonly string[] ScenarioInitiative = ["axis", "commonwealth", "unknown"];
    private static readonly string[] ScenarioWeather = ["normal", "hot", "sandstorm", "rainstorm", "unknown"];

    private static CampaignCreationRequest WellsV2Request(string campaignId, ulong seed) => new(1, campaignId,
        Cna.Core.Rules.Cna1979Ruleset.Manifest.Hash, seed, "tp.race-to-the-wells.v2",
        "sha256:57ca00e4c329fcea5ed1c5efdb1073d2847eb01adbe2f5ee7c30f00dd035dc8e",
        "rules-lab.content.race-to-the-wells.v2",
        "sha256:d8acd7cc8f5ea1dcacdc3166a8caf1981b79ce40e23acba5f8b47df7a886e360", "race-to-the-wells-v2");

    [Fact]
    public async Task WellsV2ObservationPublishesTheBoardTallyAndOwnStrengthToEachSeat()
    {
        using var fixture = new JournalFixture();
        var clock = new ManualClock();
        var journal = fixture.Create(clock);
        var request = WellsV2Request("campaign-wells-v2-scenario", 106);
        await using var outward = await OwnerHttpHarness.Start(journal, request.CampaignId);
        await outward.CreateCampaign(request, Timing(request), OperatorSecret);
        CampaignSeatCredential[] seats =
        [
            await outward.IssueAndRedeemSeat(CampaignActionAudience.Axis, OperatorSecret),
            await outward.IssueAndRedeemSeat(CampaignActionAudience.Commonwealth, OperatorSecret),
        ];
        var before = await fixture.ReadCanonicalCheckpointEvents(request.CampaignId);
        var audit = new WellsScenarioAudit();
        var first = await audit.Observe(outward, seats);

        // One static board for both seats: 12 by 13 hexes, the Ledge as ridge hexsides, three wells.
        for (var index = 0; index < seats.Length; index++)
        {
            using var json = JsonDocument.Parse(first[index]);
            var root = json.RootElement;
            var layout = root.GetProperty("layout");
            var hexes = layout.GetProperty("hexes").EnumerateArray().ToArray();
            Assert.Equal(156, hexes.Length);
            Assert.Equal((12, 13), (hexes.Max(hex => hex.GetProperty("col").GetInt32()), hexes.Max(hex => hex.GetProperty("row").GetInt32())));
            var kinds = layout.GetProperty("hexsides").EnumerateArray().Select(side => side.GetProperty("kind").GetString()).ToArray();
            Assert.Equal((40, 6, 2), (kinds.Count(kind => kind == "ridge"), kinds.Count(kind => kind == "track"), kinds.Count(kind => kind == "road")));
            Assert.Equal(WellsV2Wells, layout.GetProperty("markers").EnumerateArray().Select(marker => marker.GetProperty("hexId").GetString()));
            // The initial tally: nothing held, nothing lost, no completed turn and no summary.
            var tally = root.GetProperty("tally");
            Assert.Equal("{\"turn\":0,\"axis\":{\"wellsHeld\":0,\"cumulativeLosses\":0},\"commonwealth\":{\"wellsHeld\":0,\"cumulativeLosses\":0}}",
                tally.GetProperty("current").GetRawText());
            Assert.Equal(0, tally.GetProperty("history").GetArrayLength());
            Assert.Equal(14, root.GetProperty("ownElements").GetArrayLength());
            Assert.All(root.GetProperty("ownElements").EnumerateArray(), element => Assert.Equal(10, element.GetProperty("strength").GetInt64()));
            // A repeated read returns the same bytes, and the read writes nothing.
            Assert.Equal(first[index], (await ReadObservation(outward, seats[index])).Body);
        }
        using (var axis = JsonDocument.Parse(first[0]))
        using (var commonwealth = JsonDocument.Parse(first[1]))
        {
            foreach (var part in new[] { "hexes", "hexsides", "markers" })
                Assert.Equal(axis.RootElement.GetProperty("layout").GetProperty(part).GetRawText(),
                    commonwealth.RootElement.GetProperty("layout").GetProperty(part).GetRawText());
            Assert.NotEqual(axis.RootElement.GetProperty("observationRevision").GetString(),
                commonwealth.RootElement.GetProperty("observationRevision").GetString());
        }
        Assert.Equal(before, await fixture.ReadCanonicalCheckpointEvents(request.CampaignId));

        // A wrong-seat credential returns nothing. No credential can name the other seat's cut.
        foreach (var (seat, other) in new[] { (seats[0], seats[1]), (seats[1], seats[0]) })
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await ReadObservation(outward, seat with { Secret = other.Secret })).Status);
            Assert.Equal(HttpStatusCode.Unauthorized, (await ReadObservation(outward, seat with { Audience = other.Audience })).Status);
            Assert.Equal(HttpStatusCode.Unauthorized, (await ReadObservation(outward, seat with { Epoch = seat.Epoch + 1 })).Status);
            Assert.Equal(HttpStatusCode.Unauthorized, (await ReadObservation(outward, seat with { CampaignId = "campaign-other" })).Status);
        }

        // After an accepted decision every envelope carries the new revision. The earlier revision
        // names nothing in the new response, and the board keeps its identity.
        var holder = ParseOpen((await outward.OpenForSeatResponse(seats[0])).Body).Count > 0 ? seats[0] : seats[1];
        var opening = await QueryOpeningForOpenSeatTest(outward, holder, "land.initiative-order", "initiative-order");
        Assert.Equal(HttpStatusCode.OK, (await outward.SubmitResponse(holder, "land.initiative-order", "initiative-order",
            opening.Revision, opening.Refs[0])).Status);
        var second = await audit.Observe(outward, seats);
        for (var index = 0; index < seats.Length; index++)
        {
            using var stale = JsonDocument.Parse(first[index]);
            using var current = JsonDocument.Parse(second[index]);
            var earlier = stale.RootElement.GetProperty("observationRevision").GetString()!;
            Assert.NotEqual(earlier, current.RootElement.GetProperty("observationRevision").GetString());
            Assert.DoesNotContain(earlier, second[index], StringComparison.Ordinal);
            Assert.Equal(stale.RootElement.GetProperty("layout").GetProperty("hexes").GetRawText(),
                current.RootElement.GetProperty("layout").GetProperty("hexes").GetRawText());
        }

        // A cold reopen of the journal yields the same scenario cut for each seat.
        var live = journal.ReadVerified(request.CampaignId);
        var cold = fixture.Open(clock).ReadVerified(request.CampaignId);
        foreach (var seat in seats)
            Assert.Equal(JsonSerializer.Serialize(CampaignHostObservation.Query(live, seat.Audience).Scenario),
                JsonSerializer.Serialize(Assert.IsType<CampaignHostScenario>(CampaignHostObservation.Query(cold, seat.Audience).Scenario)));
        Assert.Equal(0, audit.CompletedTurns);
    }

    // A13: one non-terminal observation and one discovery response of a non-Wells campaign, as
    // bytes, for each seat. The optional terminal and scenario properties are omitted, so no digest
    // may ever move. The same four digests were measured on b28d88c9, before the scenario cut existed.
    private static void AssertPinnedNonWellsBytes((string Observation, string Discovery) axis,
        (string Observation, string Discovery) commonwealth)
    {
        foreach (var body in new[] { axis.Observation, commonwealth.Observation })
        {
            AssertNoScenarioCut(body);
            Assert.DoesNotContain("\"terminal\"", body, StringComparison.Ordinal);
        }
        Assert.Equal(
        [
            "55d4a0a7e9383dc82111a2f3cb7bde69ac977436cd40bcaaac71b674dff68d81",
            "f8d8925f249b2bc2da3a2278ff641e2236919f1574247cf848db8fa3be1c4dc3",
            "be1b661eb42c16ed43fefb0c3f54394483bcc890ee773231b0db21342551673d",
            "7cfe7c0b2da379a41d09948da928fa2903d5dbd9358c4c52b8307301856db0f7",
        ], new[] { axis.Observation, axis.Discovery, commonwealth.Observation, commonwealth.Discovery }
            .Select(body => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(body)))));
    }

    private static void AssertNoScenarioCut(string observation)
    {
        using var json = JsonDocument.Parse(observation);
        foreach (var name in ScenarioProperties)
            Assert.False(json.RootElement.TryGetProperty(name, out _), name);
        Assert.All(json.RootElement.GetProperty("ownElements").EnumerateArray(),
            element => Assert.False(element.TryGetProperty("strength", out _)));
    }

    /// <summary>
    /// Checks both seats' scenario cuts at one committed head against each other and against the
    /// two seats' own placements. Together those placements are the whole board, so they witness
    /// every holder and every newly completed tally row without reading the Host's own projection.
    /// Call it before any move of a new turn, so a new row still describes the placements read.
    /// </summary>
    private sealed class WellsScenarioAudit
    {
        private const int InitialStrength = 10;
        // Seed 104: south-rifle-03 reaches c10-r07 in Turn 1 and north-rifle-02 reaches
        // c06-r07 in Turn 2. The live prefix checks these rows independently of the restore.
        private static readonly string[] DrawCheckpointRows =
        [
            """{"turn":1,"axis":{"wellsHeld":0,"cumulativeLosses":0},"commonwealth":{"wellsHeld":1,"cumulativeLosses":0}}""",
            """{"turn":2,"axis":{"wellsHeld":1,"cumulativeLosses":0},"commonwealth":{"wellsHeld":1,"cumulativeLosses":0}}""",
        ];
        private readonly List<string> rows = [];

        public int CompletedTurns => rows.Count;

        public void AssertDrawCheckpoint() => Assert.Equal(DrawCheckpointRows, rows);

        public async Task ResumeDrawCheckpoint(OwnerHttpHarness http, CampaignSeatCredential[] seats)
        {
            Assert.Empty(rows);
            rows.AddRange(DrawCheckpointRows);
            await Observe(http, seats);
            AssertDrawCheckpoint();
        }

        public async Task<string[]> Observe(OwnerHttpHarness http, CampaignSeatCredential[] seats, CampaignHostTerminal? terminal = null)
        {
            var bodies = new List<string>();
            foreach (var seat in seats)
            {
                var observation = await ReadObservation(http, seat);
                Assert.Equal(HttpStatusCode.OK, observation.Status);
                bodies.Add(observation.Body);
            }
            Check(bodies, terminal);
            return [.. bodies];
        }

        public void Check(List<string> bodies, CampaignHostTerminal? terminal = null)
        {
            Assert.Equal(2, bodies.Count);
            var documents = bodies.Select(body => JsonDocument.Parse(body)).ToArray();
            try
            {
                var cuts = documents.Select(document => document.RootElement).ToArray();
                Assert.Equal(["axis", "commonwealth"], cuts.Select(cut => cut.GetProperty("audience").GetString()).Order());
                var units = cuts.SelectMany(cut => cut.GetProperty("ownElements").EnumerateArray().Select(element => (
                    Side: cut.GetProperty("audience").GetString()!, Location: element.GetProperty("currentLocationId").GetString()!,
                    Strength: element.GetProperty("strength").GetInt64()))).ToArray();
                Assert.All(units, unit => Assert.InRange(unit.Strength, 0, InitialStrength));
                // The control rule, restated: one side alone with a surviving counter on the well.
                var control = WellsV2Wells.ToDictionary(well => well, well =>
                {
                    var present = units.Where(unit => unit.Location == well && unit.Strength > 0).Select(unit => unit.Side).Distinct().ToArray();
                    return present.Length == 1 ? present[0] : null;
                }, StringComparer.Ordinal);
                string Row(int turn) => "{\"turn\":" + turn + string.Concat(ScenarioSides.Select(side =>
                    $",\"{side}\":{{\"wellsHeld\":{control.Values.Count(holder => holder == side)},\"cumulativeLosses\":{units.Where(unit => unit.Side == side).Sum(unit => InitialStrength - unit.Strength)}}}")) + "}";

                foreach (var cut in cuts)
                {
                    var side = cut.GetProperty("audience").GetString()!;
                    var revision = cut.GetProperty("observationRevision").GetString()!;
                    Assert.Equal(1, cut.GetProperty("layoutVersion").GetInt32());
                    Assert.Equal(WellsV2LayoutHash, cut.GetProperty("layoutHash").GetString());
                    var layout = cut.GetProperty("layout");
                    Assert.Equal(WellsV2LayoutHash, layout.GetProperty("layoutHash").GetString());
                    Assert.Equal("pointy-odd-row-one-based", layout.GetProperty("gridOrientation").GetString());
                    Assert.False(layout.TryGetProperty("units", out _));
                    var tally = cut.GetProperty("tally");
                    var card = cut.GetProperty("turnCard");
                    // Each envelope names this exact observation and no other.
                    foreach (var envelope in new[] { layout, tally, card })
                    {
                        Assert.Equal(1, envelope.GetProperty("version").GetInt32());
                        Assert.Equal(cut.GetProperty("campaignId").GetString(), envelope.GetProperty("campaignId").GetString());
                        Assert.Equal(side, envelope.GetProperty("audience").GetString());
                        Assert.Equal(revision, envelope.GetProperty("observationRevision").GetString());
                    }
                    // Only admitted geography, and both endpoints of every hexside.
                    var admitted = cut.GetProperty("visibleLocations").EnumerateArray()
                        .Select(location => location.GetProperty("locationId").GetString()!).ToHashSet(StringComparer.Ordinal);
                    Assert.Equal(admitted, layout.GetProperty("hexes").EnumerateArray()
                        .Select(hex => hex.GetProperty("id").GetString()!).ToHashSet(StringComparer.Ordinal));
                    Assert.All(layout.GetProperty("hexsides").EnumerateArray(), hexside => Assert.True(
                        admitted.Contains(hexside.GetProperty("from").GetString()!) && admitted.Contains(hexside.GetProperty("to").GetString()!)));

                    var turn = cut.GetProperty("position").GetProperty("gameTurn").GetInt32();
                    Assert.Equal((turn, 3), (card.GetProperty("turn").GetInt32(), card.GetProperty("totalTurns").GetInt32()));
                    Assert.Contains(card.GetProperty("initiative").GetString(), ScenarioInitiative);
                    Assert.Contains(card.GetProperty("weather").GetString(), ScenarioWeather);

                    // A holder is released only where this seat's own surviving counter stands, or
                    // everywhere once the game is over. Elsewhere it is withheld, not "unheld".
                    var own = units.Where(unit => unit.Side == side && unit.Strength > 0).Select(unit => unit.Location).ToHashSet(StringComparer.Ordinal);
                    Assert.Equal(WellsV2Wells.Select(well => (well, terminal is not null || own.Contains(well) ? control[well] ?? "unheld" : "unknown")),
                        tally.GetProperty("wells").EnumerateArray().Select(well => (well.GetProperty("hexId").GetString()!, well.GetProperty("holder").GetString()!)));
                    if (terminal is null)
                        Assert.Equal(JsonValueKind.Null, tally.GetProperty("endSummary").ValueKind);
                }

                // The rows are one public scoreboard. A completed row never changes afterwards.
                var history = cuts[0].GetProperty("tally").GetProperty("history").EnumerateArray().Select(row => row.GetRawText()).ToArray();
                Assert.Equal(history, cuts[1].GetProperty("tally").GetProperty("history").EnumerateArray().Select(row => row.GetRawText()));
                var current = cuts[0].GetProperty("tally").GetProperty("current").GetRawText();
                Assert.Equal(current, cuts[1].GetProperty("tally").GetProperty("current").GetRawText());
                Assert.Equal(rows, history.Take(rows.Count));
                Assert.InRange(history.Length - rows.Count, 0, 1);
                if (history.Length > rows.Count)
                {
                    Assert.Equal(Row(history.Length), history[^1]);
                    rows.Add(history[^1]);
                }
                Assert.Equal(history.Length == 0 ? "{\"turn\":0,\"axis\":{\"wellsHeld\":0,\"cumulativeLosses\":0},\"commonwealth\":{\"wellsHeld\":0,\"cumulativeLosses\":0}}"
                    : history[^1], current);
                Assert.True(history.Length <= cuts[0].GetProperty("position").GetProperty("gameTurn").GetInt32());

                if (terminal is not null)
                {
                    // The final tally: three rows, the result's own counts, and one summary for both.
                    Assert.Equal(3, history.Length);
                    Assert.Equal(Row(3), history[^1]);
                    Assert.Equal((terminal.AxisWells, terminal.CommonwealthWells),
                        (control.Values.Count(holder => holder == "axis"), control.Values.Count(holder => holder == "commonwealth")));
                    var label = terminal.Result switch { "AxisWin" => "Axis win", "CommonwealthWin" => "Commonwealth win", _ => "Draw" };
                    var summary = $"{label}: Axis holds {terminal.AxisWells} of 3 wells, Commonwealth holds {terminal.CommonwealthWells}.";
                    Assert.All(cuts, cut => Assert.Equal(summary, cut.GetProperty("tally").GetProperty("endSummary").GetString()));
                }
            }
            finally
            {
                foreach (var document in documents) document.Dispose();
            }
        }
    }
}
