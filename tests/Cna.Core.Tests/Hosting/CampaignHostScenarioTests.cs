using System.Text.Json;
using Cna.Core.Actions;
using Cna.Core.Campaigns;
using Cna.Core.Content;
using Cna.Core.Exercises;
using Cna.Core.Hosting;
using Cna.Core.Rules;
using Cna.Core.Scenario;
using Cna.Core.Setups;
using Cna.Core.Tests.Exercises.Sequencing;

namespace Cna.Core.Tests.Hosting;

// The scenario cut the Host adds to a Race to the Wells v2 seat observation (#748).
public sealed class CampaignHostScenarioTests
{
    private const string V2 = "tp.race-to-the-wells.v2";
    private static readonly string[] Wells = ["c02-r07", "c06-r07", "c10-r07"];
    private static readonly string[] Terrains = ["clear", "desert"];
    private static readonly string[] WeatherKinds = ["normal", "hot", "sandstorm", "rainstorm", "unknown"];

    [Fact]
    public void LayoutIsTheWholeStaticBoardWithBothEndpointsOfEveryHexside()
    {
        var session = Begin(V2);
        var axis = CampaignHostObservation.Query(session, CampaignActionAudience.Axis);
        var commonwealth = CampaignHostObservation.Query(session, CampaignActionAudience.Commonwealth);
        var layout = Assert.IsType<CampaignHostLayout>(axis.Scenario?.Layout);

        Assert.Equal(CampaignHostScenario.GridOrientation, layout.GridOrientation);
        Assert.Equal(156, layout.Hexes.Count);
        Assert.Equal((12, 13), (layout.Hexes.Max(hex => hex.Col), layout.Hexes.Max(hex => hex.Row)));
        Assert.Equal(156, layout.Hexes.Select(hex => (hex.Col, hex.Row)).Distinct().Count());
        Assert.All(layout.Hexes, hex => Assert.Contains(hex.Terrain, Terrains));
        Assert.Equal((40, 6, 2), (layout.Hexsides.Count(side => side.Kind == "ridge"),
            layout.Hexsides.Count(side => side.Kind == "track"), layout.Hexsides.Count(side => side.Kind == "road")));
        Assert.Equal(48, layout.Hexsides.Count);
        Assert.Equal(Wells, layout.Markers.Select(marker => marker.HexId));
        Assert.Equal(["Well 1", "Well 2", "Well 3"], layout.Markers.Select(marker => marker.Label));
        Assert.All(layout.Markers, marker => Assert.Equal("well", marker.Kind));

        // Only geography the observation already admits is released, with both endpoints.
        var admitted = axis.VisibleLocations.Select(location => location.LocationId).ToHashSet(StringComparer.Ordinal);
        Assert.Equal(admitted, layout.Hexes.Select(hex => hex.Id).ToHashSet(StringComparer.Ordinal));
        Assert.All(layout.Hexsides, side => Assert.True(admitted.Contains(side.From) && admitted.Contains(side.To)));
        var edges = axis.VisibleEdges.Select(edge => (edge.FirstLocationId, edge.SecondLocationId)).ToHashSet();
        Assert.All(layout.Hexsides, side => Assert.Contains((side.From, side.To), edges));
        Assert.All(layout.Markers, marker => Assert.Contains(marker.HexId, admitted));

        // The board is public and static, so both seats receive one identity that play never changes.
        Assert.Equal("b4db85c8a7b97210e079e8f2f07df2c21d22b674ea8ef4414378bbc2ba739cc9", layout.LayoutHash);
        Assert.Equal(JsonSerializer.Serialize(layout), JsonSerializer.Serialize(commonwealth.Scenario?.Layout));
    }

    // Maproom's development fixture is generated from the same pack by an independent script.
    [Fact]
    public void LayoutMatchesTheMaproomDevelopmentFixtureGeography()
    {
        var layout = CampaignHostObservation.Query(Begin(V2), CampaignActionAudience.Axis).Scenario!.Layout!;
        DirectoryInfo? root = new(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Sandtable.slnx"))) root = root.Parent;
        Assert.NotNull(root);
        using var fixture = JsonDocument.Parse(File.ReadAllText(Path.Combine(root.FullName, "src", "Cna.Maproom", "projects",
            "maproom-alpha", "src", "app", "hex-map", "wells-v2.development.json")));
        var json = fixture.RootElement;
        Assert.Equal(layout.GridOrientation, json.GetProperty("gridOrientation").GetString());
        Assert.Equal(layout.Hexes.Select(hex => (hex.Id, hex.Col, hex.Row, hex.Terrain)).Order(),
            json.GetProperty("hexes").EnumerateArray().Select(hex => (hex.GetProperty("id").GetString()!,
                hex.GetProperty("col").GetInt32(), hex.GetProperty("row").GetInt32(), hex.GetProperty("terrain").GetString()!)).Order());
        Assert.Equal(layout.Hexsides.Select(side => (side.From, side.To, side.Kind)).Order(),
            json.GetProperty("hexsides").EnumerateArray().Select(side => (side.GetProperty("from").GetString()!,
                side.GetProperty("to").GetString()!, side.GetProperty("kind").GetString()!)).Order());
        Assert.Equal(layout.Markers.Select(marker => (marker.HexId, marker.Kind, marker.Label)),
            json.GetProperty("markers").EnumerateArray().Select(marker => (marker.GetProperty("hexId").GetString()!,
                marker.GetProperty("kind").GetString()!, marker.GetProperty("label").GetString()!)));
    }

    [Fact]
    public void LayoutIsUnavailableUnlessTheTopologyProvesTheCoordinates()
    {
        var definition = Cna1979BreakdownContentCatalog.RaceToTheWellsV2Artifact.Definition.LegacyDefinition;
        var locations = definition.Locations.ToArray();
        var edges = definition.Edges.ToArray();
        Assert.NotNull(CampaignHostScenario.TryBuildLayout(locations, edges, Wells));

        // A missing adjacency, an edge between cells that are not neighbours, an unknown terrain,
        // an unknown feature, a name that carries no coordinates and an unplaced well each withhold it.
        Assert.Null(CampaignHostScenario.TryBuildLayout(locations, edges[1..], Wells));
        var origin = edges[0].Origin;
        Assert.Null(CampaignHostScenario.TryBuildLayout(locations,
            [.. edges[1..], new ContentHexEdge("c01-r01", "c05-r09", [], origin)], Wells));
        Assert.Null(CampaignHostScenario.TryBuildLayout(
            [.. locations[1..], new ContentHex(locations[0].LocationId, "land.terrain.major-city", null, locations[0].Origin)], edges, Wells));
        Assert.Null(CampaignHostScenario.TryBuildLayout(locations,
            [.. edges[1..], new ContentHexEdge(edges[0].FirstLocationId, edges[0].SecondLocationId,
                [new ContentEdgeFeature("land.edge.wadi", null, origin)], origin)], Wells));
        Assert.Null(CampaignHostScenario.TryBuildLayout(
            [.. locations, new ContentHex("oasis", "land.terrain.clear", null, locations[0].Origin)], edges, Wells));
        Assert.Null(CampaignHostScenario.TryBuildLayout(locations, edges, [.. Wells, "c99-r99"]));
    }

    [Theory]
    [InlineData("tp.race-to-the-wells.v1")]
    [InlineData("tp.race-to-the-wells.contact-lab.v1")]
    [InlineData("rules-lab.breakdown.turn-boundary.gt1.v1")]
    [InlineData("rules-lab.breakdown.turn-boundary.combat.gt1.v1")]
    public void OtherCampaignsCarryNoScenarioCut(string setupId)
    {
        var session = Begin(setupId);
        foreach (var audience in new[] { CampaignActionAudience.Axis, CampaignActionAudience.Commonwealth })
        {
            var observation = CampaignHostObservation.Query(session, audience);
            Assert.True(observation.WorldAvailable);
            Assert.Null(observation.Scenario);
        }
    }

    [Fact]
    public void ScenarioCutNeverEntersTheRetainedObservationBytes()
    {
        var observation = CampaignHostObservation.Query(Begin(V2), CampaignActionAudience.Axis);
        Assert.NotNull(observation.Scenario);
        var json = JsonSerializer.Serialize(observation);
        Assert.Equal(json, JsonSerializer.Serialize(observation with { Scenario = null }));
        foreach (var name in new[] { "Scenario", "Layout", "Tally", "TurnCard", "Strength" })
            Assert.DoesNotContain(name, json, StringComparison.Ordinal);
        Assert.DoesNotContain("\"Terminal\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void InitialTallyTurnCardAndOwnStrengthComeFromTheScenario()
    {
        var session = Begin(V2);
        var context = session.Context;
        Assert.Equal(new WellsTallyRow(0, 3, 0, 0, 0, 0, WellsStanding.Draw, false), WellsTally.Initial(context));
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyList<WellsTallyRow>>(CampaignExercises.QueryCompletedWellsTallies(session)));
        foreach (var (audience, own, other) in new[]
                 {
                     (CampaignActionAudience.Axis, "north-", "south-"), (CampaignActionAudience.Commonwealth, "south-", "north-"),
                 })
        {
            var observation = CampaignHostObservation.Query(session, audience);
            var scenario = Assert.IsType<CampaignHostScenario>(observation.Scenario);
            var tally = Assert.IsType<CampaignHostTally>(scenario.Tally);
            Assert.Equal(new CampaignHostTallyRow(0, new(0, 0), new(0, 0)), tally.Current);
            Assert.Empty(tally.History);
            Assert.Null(tally.EndSummary);
            // Nobody starts on a well, so no holder is released to either seat.
            Assert.Equal(Wells.Select(well => new CampaignHostWell(well, CampaignHostScenario.HolderUnknown)), tally.Wells);

            var card = Assert.IsType<CampaignHostTurnCard>(scenario.TurnCard);
            Assert.Equal((observation.Position!.GameTurn, 3), (card.Turn, card.TotalTurns));
            Assert.Equal("unknown", card.Initiative);
            Assert.Contains(card.Weather, WeatherKinds);

            // Strength is the element's current TOE and exists only for the seat's own elements.
            Assert.Equal(observation.OwnElements.Select(element => element.ElementId).Order(StringComparer.Ordinal),
                scenario.OwnStrength.Keys.Order(StringComparer.Ordinal));
            Assert.Equal(14, scenario.OwnStrength.Count);
            Assert.All(scenario.OwnStrength, pair =>
            {
                Assert.StartsWith(own, pair.Key, StringComparison.Ordinal);
                Assert.Equal(10, pair.Value);
            });
            Assert.DoesNotContain(other, JsonSerializer.Serialize(scenario), StringComparison.Ordinal);
        }
    }

    [Fact]
    public void HolderIsReleasedOnlyWhereTheSeatsOwnSurvivingCounterStands()
    {
        var session = Begin(V2);
        // Axis stands on the first well and Commonwealth on the second. The third is empty.
        var world = World(session, ("north-rifle-01", "c02-r07", 10), ("south-rifle-01", "c06-r07", 10));
        Assert.Equal(["axis", "unknown", "unknown"], Holders(session, world, LandSide.Axis));
        Assert.Equal(["unknown", "commonwealth", "unknown"], Holders(session, world, LandSide.Commonwealth));

        // A hidden opposing arrival, departure or loss changes nothing in the other seat's cut.
        var before = Cut(session, world, LandSide.Axis);
        foreach (var hidden in new[]
                 {
                     World(session, ("north-rifle-01", "c02-r07", 10)),
                     World(session, ("north-rifle-01", "c02-r07", 10), ("south-rifle-01", "c10-r07", 10)),
                     World(session, ("north-rifle-01", "c02-r07", 10), ("south-rifle-01", "c06-r07", 3), ("south-rifle-02", "c10-r07", 1)),
                 })
            Assert.Equal(before, Cut(session, hidden, LandSide.Axis));

        // Both sides on one well: each already shares the hex, and Core counts it for neither.
        var contested = World(session, ("north-rifle-01", "c02-r07", 10), ("south-rifle-01", "c02-r07", 10));
        Assert.Equal(["unheld", "unknown", "unknown"], Holders(session, contested, LandSide.Axis));
        Assert.Equal(["unheld", "unknown", "unknown"], Holders(session, contested, LandSide.Commonwealth));
        Assert.Null(WellsTally.Control(session.Context.ArtifactV6!, contested)["c02-r07"]);

        // A destroyed counter holds nothing and releases nothing. Its strength is still its owner's.
        var destroyed = World(session, ("north-rifle-01", "c02-r07", 0));
        Assert.Equal(["unknown", "unknown", "unknown"], Holders(session, destroyed, LandSide.Axis));
        Assert.Equal(0, Project(session, destroyed, LandSide.Axis).OwnStrength["north-rifle-01"]);
        Assert.False(Project(session, destroyed, LandSide.Commonwealth).OwnStrength.ContainsKey("north-rifle-01"));
    }

    [Fact]
    public void TurnCardWaitsForTheNewTurnsInitiativeDetermination()
    {
        var samples = SequencingScenarios.DriveTurnBoundary(V2, 12345).Samples;
        var initial = samples.Single(sample => sample.Label == "op3.second.post-combat-pass-3").Session;
        var pending = samples.Single(sample => sample.Label == "turn.end").Session;
        var determined = samples.Single(sample => sample.Label == "turn.initiative").Session;
        var rollover = Assert.IsType<CampaignNativeEndOfTurnV55>(pending.CurrentHistory[^1]);
        var initiative = Assert.IsType<CampaignNativeTurnInitiativeV56>(determined.CurrentHistory[^1]);
        Assert.Equal(rollover.NextGameTurn, initiative.GameTurn);
        foreach (var seat in new[] { CampaignActionAudience.Axis, CampaignActionAudience.Commonwealth })
        {
            var first = Assert.IsType<CampaignHostTurnCard>(CampaignHostObservation.Query(initial, seat).Scenario?.TurnCard);
            Assert.Equal(CampaignSnapshotSerializer.FormatSide(initial.CurrentSnapshot.InitiativeHolder!.Value), first.Initiative);
            var before = Assert.IsType<CampaignHostTurnCard>(CampaignHostObservation.Query(pending, seat).Scenario?.TurnCard);
            var after = Assert.IsType<CampaignHostTurnCard>(CampaignHostObservation.Query(determined, seat).Scenario?.TurnCard);
            Assert.Equal((rollover.NextGameTurn, "unknown"), (before.Turn, before.Initiative));
            Assert.Equal((initiative.GameTurn, CampaignSnapshotSerializer.FormatSide(initiative.Holder)), (after.Turn, after.Initiative));
        }
    }

    private static string[] Holders(ExerciseSession session, CampaignWorldSnapshotV6 world, LandSide side) =>
        [.. Project(session, world, side).Tally!.Wells.Select(well => well.Holder)];

    private static string Cut(ExerciseSession session, CampaignWorldSnapshotV6 world, LandSide side) =>
        JsonSerializer.Serialize(Project(session, world, side));

    private static CampaignHostScenario Project(ExerciseSession session, CampaignWorldSnapshotV6 world, LandSide side) =>
        Assert.IsType<CampaignHostScenario>(CampaignHostScenario.Project(session, world, side, 1, 1, LandSide.Axis, null));

    private static ExerciseSession Begin(string setupId)
    {
        var setup = Cna1979BreakdownSetupCatalog.Definitions.Single(value => value.SetupId == setupId);
        var started = CampaignHostAdapter.Create(new CampaignCreationRequest(1, "host-scenario-test",
            Cna1979Ruleset.Manifest.Hash, 12345, setup.SetupId, setup.Hash, setup.Content.Pack.PackId,
            setup.Content.Pack.Hash, setup.Content.ScenarioId));
        Assert.True(started.IsStarted, started.RejectionReason.ToString());
        return started.Session!;
    }

    private static CampaignWorldSnapshotV6 World(ExerciseSession session, params (string Id, string Location, int Toe)[] changes)
    {
        var initial = session.CurrentSnapshot.World;
        var byId = changes.ToDictionary(value => value.Id, StringComparer.Ordinal);
        var world = new CampaignWorldSnapshotV6(6, initial.Elements.Select(element =>
            byId.TryGetValue(element.ElementId, out var change)
                ? new CampaignElementStateV5(element.ElementId, change.Location, element.ReserveStatus, element.OperationalState,
                    element.Components.Select(component => new CampaignComponentToeState(component.ComponentId, change.Toe, component.InitialToeOrigin)))
                : element), initial.Representations.Select(representation =>
            byId.TryGetValue(Assert.Single(representation.BoundElementIds), out var change)
                ? new CampaignMapRepresentationState(representation.RepresentationId, change.Location, representation.BindingKind, representation.BoundElementIds)
                : representation), []);
        Assert.True(CampaignWorldV6Validator.IsValid(world, session.Context.ArtifactV6!, session.Context.Scenario));
        return world;
    }
}
