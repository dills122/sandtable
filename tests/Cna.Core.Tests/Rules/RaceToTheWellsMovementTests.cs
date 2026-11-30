using System.Globalization;
using Cna.Core.Campaigns;
using Cna.Core.Content;
using Cna.Core.Rules;
using Cna.Core.Setups;

namespace Cna.Core.Tests.Rules;

public sealed class RaceToTheWellsMovementTests
{
    private static ContentPackV6Artifact Artifact => Cna1979SyntheticContentCatalog.RaceToTheWellsArtifactV6;
    private static ContentPackDefinition Board => Artifact.Definition.LegacyDefinition;
    private static ContentCombatElement Foot => Board.Elements.Single(element => element.ElementId == "north-rifle-01");

    // Motorized rows verify the existing cost rules against scenario topology only. They do not
    // manufacture a motorized combat counter in the certified V6 pack or admit one to a campaign.
    [Theory]
    [InlineData("c10-r03", "c10-r04", "land.mobility.non-motorized", 2, 1)]
    [InlineData("c10-r03", "c10-r04", "land.mobility.motorized", 2, 1)]
    [InlineData("c02-r03", "c02-r04", "land.mobility.non-motorized", 3, 1)]
    [InlineData("c02-r03", "c02-r04", "land.mobility.motorized", 4, 1)]
    [InlineData("c01-r01", "c02-r01", "land.mobility.non-motorized", 1, 1)]
    [InlineData("c01-r01", "c02-r01", "land.mobility.motorized", 1, 2)]
    [InlineData("c02-r06", "c02-r07", "land.mobility.non-motorized", 3, 2)]
    [InlineData("c02-r06", "c02-r07", "land.mobility.motorized", 2, 1)]
    [InlineData("c01-r07", "c01-r08", "land.mobility.non-motorized", 5, 1)]
    [InlineData("c01-r07", "c01-r08", "land.mobility.motorized", 8, 1)]
    [InlineData("c02-r07", "c02-r08", "land.mobility.non-motorized", 3, 2)]
    [InlineData("c02-r07", "c02-r08", "land.mobility.motorized", 2, 1)]
    public void MovementCostsOnActualFixtureEdgesAreExact(string from, string to, string mobility, long numerator, int denominator)
    {
        // An ample budget isolates edge arithmetic from the real scenario's three-CP ledger.
        var expected = new CapabilityPointAmount(numerator, denominator);
        Assert.Equal(expected, Cost(from, to, mobility, 20, CapabilityPointAmount.Zero).Cost.TotalCost);
        Assert.Equal(expected, Cost(Mirror(from), Mirror(to), mobility, 20, CapabilityPointAmount.Zero).Cost.TotalCost);
    }

    [Fact]
    public void PassCrossingFitsTheActualLedgerButRidgeEntryDoesNot()
    {
        Assert.Equal(3, Foot.BaseCapabilityPointAllowance);
        var first = Cost("c02-r06", "c02-r07", Foot.MobilityId, Foot.BaseCapabilityPointAllowance, CapabilityPointAmount.Zero);
        Assert.Equal(new CapabilityPointAmount(3, 2), first.ExpendedAfter);
        var second = Cost("c02-r07", "c02-r08", Foot.MobilityId, Foot.BaseCapabilityPointAllowance, first.ExpendedAfter);
        Assert.Equal(new CapabilityPointAmount(3, 1), second.ExpendedAfter);
        Assert.Throws<InvalidOperationException>(() => Cost("c02-r08", "c02-r09", Foot.MobilityId,
            Foot.BaseCapabilityPointAllowance, second.ExpendedAfter));
        Assert.Throws<InvalidOperationException>(() => Cost("c01-r07", "c01-r08", Foot.MobilityId,
            Foot.BaseCapabilityPointAllowance, CapabilityPointAmount.Zero));
        Assert.Throws<InvalidOperationException>(() => Cost("c01-r07", "c02-r08", Foot.MobilityId,
            Foot.BaseCapabilityPointAllowance, CapabilityPointAmount.Zero));
    }

    [Fact]
    public void HandComputedRouteGoldensRespectThreeSeparateStageBudgetsPerTurn()
    {
        // Unoccupied-map routes only: the three ordinary entries each cost 2 CP and must occupy
        // separate stages. The two tracks share the fourth stage (Turn 2 stage 1).
        CheckRoute(["c10-r03", "c10-r04", "c09-r05", "c10-r06", "c10-r07", "c10-r08"], 4, 9);
        // A baseline counter reaches the well in six stages, i.e. Turn 2 stage 3, before Turn 3.
        CheckRoute(["c09-r01", "c09-r02", "c08-r03", "c09-r04", "c09-r05", "c10-r06", "c10-r07", "c10-r08"], 6, 13);
        CheckRoute(["c06-r01", "c06-r02", "c05-r03", "c05-r04", "c05-r05", "c06-r06", "c06-r07", "c06-r08"], 6, 17);
    }

    [Theory]
    [InlineData(2, 3, 2, 21)]
    [InlineData(6, 3, 2, 21)]
    [InlineData(10, 3, 2, 21)]
    [InlineData(2, 1, 2, 29)]
    [InlineData(6, 1, 2, 31)]
    [InlineData(10, 1, 2, 33)]
    [InlineData(1, 3, 2, 28)] // The non-pass ridge costs 3.5 more than the pass.
    public void V2BoardRouteGoldensReachLedgeDuringTurnOne(int column, int firstRow, int expectedStages, int expectedHalfPoints)
    {
        var board = Cna1979BreakdownContentCatalog.RaceToTheWellsV2Artifact.Definition.LegacyDefinition;
        var foot = board.Elements.Single(element => element.ElementId == "north-rifle-01");
        Assert.Equal(10, foot.BaseCapabilityPointAllowance);
        for (var reflected = 0; reflected <= 1; reflected++)
        {
            var route = Enumerable.Range(firstRow, 8 - firstRow).Select(row =>
                FormattableString.Invariant($"c{column:D2}-r{(reflected == 0 ? row : 14 - row):D2}")).ToArray();
            var stages = 1;
            var used = CapabilityPointAmount.Zero;
            var total = CapabilityPointAmount.Zero;
            for (var i = 1; i < route.Length; i++)
            {
                var cost = Cost(route[i - 1], route[i], foot.MobilityId, foot.BaseCapabilityPointAllowance,
                    CapabilityPointAmount.Zero, board).Cost.TotalCost;
                if (used + cost > new CapabilityPointAmount(foot.BaseCapabilityPointAllowance, 1))
                {
                    stages++;
                    used = CapabilityPointAmount.Zero;
                }
                used = Cost(route[i - 1], route[i], foot.MobilityId, foot.BaseCapabilityPointAllowance, used, board).ExpendedAfter;
                total += cost;
            }
            Assert.Equal(expectedStages, stages);
            Assert.Equal(new CapabilityPointAmount(expectedHalfPoints, 2), total);
        }
    }

    [Fact]
    public void LedgeAdjacencyAndZocUseExistingBoundedProfile()
    {
        var ridge = Edge("c01-r07", "c02-r08");
        var pass = Edge("c02-r07", "c02-r08");
        Assert.Equal("land.edge.ridge", Assert.Single(ridge.Features).FeatureId);
        Assert.Equal("land.edge.track", Assert.Single(pass.Features).FeatureId);
        Assert.Null(CampaignElementMovedV3Factory.FindEdge(Board, "c02-r06", "c02-r08"));
        var source = Cna1979Zoc.EvaluateSource(new ZocSourceFacts(Cna1979Combat.CombatUnitClassificationId,
            1, 0, 20, false));
        Assert.False(source.IsQualified);
        Assert.Contains(ZocSourceFailureKind.InsufficientStackingPoints, source.Failures);
        // A ridge is not the excluded escarpment topology kind. Projection is also gated by
        // destination enterability, independently of the fact that these counters lack ZOC.
        Assert.False(Cna1979Zoc.EvaluateProjection(new ZocProjectionFacts(ridge.Features.Select(f => f.FeatureId), false)).IsQualified);
        Assert.True(Cna1979Zoc.EvaluateProjection(new ZocProjectionFacts(pass.Features.Select(f => f.FeatureId), true)).IsQualified);
    }

    [Fact]
    public void StackingTwoSameSideBattalionsOnTheLedgeIsRejected()
    {
        var setup = Cna1979BreakdownSetupCatalog.Definitions.Single(value => value.SetupId == "tp.race-to-the-wells.v1");
        var result = CampaignCreationExecution.Execute(new CampaignCreationRequest(1, "race-to-the-wells-stacking",
            Cna1979Ruleset.Manifest.Hash, 12345, setup.SetupId, setup.Hash, setup.Content.Pack.PackId,
            setup.Content.Pack.Hash, setup.Content.ScenarioId));
        Assert.True(result.IsCreated);
        var world = result.CurrentSnapshot!.World;
        var scenario = result.Context!.Scenario;
        var single = PlaceAtWell(world, ["north-rifle-01"]);
        Assert.True(CampaignWorldV6Validator.IsValid(single, Artifact, scenario));
        Assert.Empty(CampaignElementMovedV3Factory.DeriveZocAuthority(single, Artifact, scenario, LandSide.Axis).SourceRepresentationIds);
        var stacked = PlaceAtWell(world, ["north-rifle-01", "north-rifle-02"]);
        Assert.False(CampaignWorldV6Validator.IsValid(stacked, Artifact, scenario));
    }

    private static void CheckRoute(string[] locations, int expectedStages, int expectedTotal)
    {
        for (var reflected = 0; reflected <= 1; reflected++)
        {
            var route = reflected == 0 ? locations : locations.Select(Mirror).ToArray();
            var stages = 1;
            var used = CapabilityPointAmount.Zero;
            var total = CapabilityPointAmount.Zero;
            for (var index = 1; index < route.Length; index++)
            {
                var cost = Cost(route[index - 1], route[index], Foot.MobilityId, Foot.BaseCapabilityPointAllowance,
                    CapabilityPointAmount.Zero).Cost.TotalCost;
                if (used + cost > new CapabilityPointAmount(Foot.BaseCapabilityPointAllowance, 1))
                {
                    stages++;
                    used = CapabilityPointAmount.Zero;
                }
                used = Cost(route[index - 1], route[index], Foot.MobilityId, Foot.BaseCapabilityPointAllowance, used).ExpendedAfter;
                total += cost;
            }
            Assert.Equal(expectedStages, stages);
            Assert.Equal(new CapabilityPointAmount(expectedTotal, 1), total);
        }
    }

    private static CampaignWorldSnapshotV6 PlaceAtWell(CampaignWorldSnapshotV6 world, string[] movingIds) => new(
        world.ContractVersion, world.Elements.Select(element => !movingIds.Contains(element.ElementId) ? element
            : new CampaignElementStateV5(element.ElementId, "c02-r08", element.ReserveStatus, element.OperationalState, element.Components)),
        world.Representations.Select(representation => !representation.BoundElementIds.Any(movingIds.Contains) ? representation
            : new CampaignMapRepresentationState(representation.RepresentationId, "c02-r08", representation.BindingKind, representation.BoundElementIds)),
        world.BrokenVehicleLots);

    private static CampaignElementMovedV3Factory.MovementResult Cost(string from, string to, string mobility,
        int allowance, CapabilityPointAmount used, ContentPackDefinition? board = null)
    {
        board ??= Board;
        var content = new ContentCombatElement(Foot.ElementId, Foot.SideId, Foot.ParentFormationId, Foot.OrganizationId,
            mobility, allowance, Foot.PlacementMode, Foot.Origin);
        var state = new CampaignElementStateV5(Foot.ElementId, from, CampaignElementReserveStatus.None,
            new CampaignElementOperationalStateV5(1, 1, used, 0, null, null), []);
        var world = new CampaignWorldSnapshotV6(6, [state], [], []);
        return CampaignElementMovedV3Factory.CalculateMovement(world, board, content, state,
            Assert.IsType<ContentHexEdge>(CampaignElementMovedV3Factory.FindEdge(board, from, to)),
            board.Locations.Single(location => location.LocationId == to), from, to);
    }

    private static ContentHexEdge Edge(string from, string to) => Assert.IsType<ContentHexEdge>(
        CampaignElementMovedV3Factory.FindEdge(Board, from, to));

    private static string Mirror(string location) => FormattableString.Invariant(
        $"{location[..5]}{16 - int.Parse(location[5..], CultureInfo.InvariantCulture):D2}");
}
