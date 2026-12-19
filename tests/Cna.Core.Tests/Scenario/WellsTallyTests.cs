using Cna.Core.Campaigns;
using Cna.Core.Content;
using Cna.Core.Rules;
using Cna.Core.Scenario;
using Cna.Core.Setups;

namespace Cna.Core.Tests.Scenario;

public sealed class WellsTallyTests
{
    private static readonly ContentPackV6Artifact Artifact = Cna1979SyntheticContentCatalog.RaceToTheWellsArtifactV6;
    private static readonly CampaignContentContext Context = CampaignContentContext.Create(Artifact, "race-to-the-wells");

    [Fact]
    public void UnheldWellsAndNoLossesProduceDrawAtTurnOne()
    {
        var world = World(1);
        var before = CampaignNativeCombatPaidWorldV22.Hash(world);
        var row = WellsTally.Project(Context, world, Terminal(world, 1));
        Assert.Equal(new WellsTallyRow(1, 3, 0, 0, 0, 0, WellsStanding.Draw, false), row);
        Assert.Equal(before, CampaignNativeCombatPaidWorldV22.Hash(world));
        Assert.Equal(row, WellsTally.Project(Context, world, Terminal(world, 1)));
    }

    [Fact]
    public void MoreWellsWinsEvenWithGreaterLosses()
    {
        var world = World(2, ("north-rifle-01", "c02-r08", 4), ("north-rifle-02", "c06-r08", 6),
            ("south-rifle-01", "c10-r08", 9));
        Assert.Equal(new WellsTallyRow(2, 3, 2, 1, 10, 1, WellsStanding.North, false),
            WellsTally.Project(Context, world, Terminal(world, 2)));
    }

    [Theory]
    [InlineData(6, 8, "South")]
    [InlineData(8, 6, "North")]
    [InlineData(6, 6, "Draw")]
    public void TiedWellsUseLowerCumulativeToeLossAndEqualMeansDraw(int northToe, int southToe, string expected)
    {
        var world = World(3, ("north-rifle-01", "c02-r08", northToe), ("south-rifle-01", "c06-r08", southToe));
        var row = WellsTally.Project(Context, world, Terminal(world, 3));
        Assert.Equal(new WellsTallyRow(3, 3, 1, 1, 10 - northToe, 10 - southToe, Enum.Parse<WellsStanding>(expected), true), row);
    }

    [Fact]
    public void LaterRowUsesCurrentOccupationAndInitialStrengthNotPreviousRow()
    {
        var first = World(1, ("north-rifle-01", "c02-r08", 8));
        var later = World(2, ("north-rifle-01", "c02-r07", 5), ("south-rifle-01", "c02-r08", 9));
        Assert.Equal(new WellsTallyRow(1, 3, 1, 0, 2, 0, WellsStanding.North, false),
            WellsTally.Project(Context, first, Terminal(first, 1)));
        Assert.Equal(new WellsTallyRow(2, 3, 0, 1, 5, 1, WellsStanding.South, false),
            WellsTally.Project(Context, later, Terminal(later, 2)));
    }

    [Fact]
    public void DestroyedAndContestedCountersDoNotControlWells()
    {
        var world = World(3, ("north-rifle-01", "c02-r08", 0), ("north-rifle-02", "c06-r08", 8),
            ("south-rifle-01", "c06-r08", 7));
        var row = WellsTally.Project(Context, world, Terminal(world, 3));
        Assert.Equal(new WellsTallyRow(3, 3, 0, 0, 12, 3, WellsStanding.South, true), row);
    }

    [Fact]
    public void RejectsUnmatchedWorldAndNonTerminalPass()
    {
        var world = World(1);
        var pass = Terminal(world, 1);
        Assert.Throws<ArgumentException>(() => WellsTally.Project(Context,
            World(1, ("north-rifle-01", "c02-r08", 10)), pass));
        Assert.Throws<ArgumentException>(() => WellsTally.Project(Context, world,
            pass with { NextPositionId = "land.position.operation-2.initiative-declaration" }));
        var initialStage = World(1, stage: 1, changes: []);
        Assert.Throws<ArgumentException>(() => WellsTally.Project(Context, initialStage, Terminal(initialStage, 1)));
    }

    [Fact]
    public void RejectsUnrelatedScenarioContext()
    {
        var world = World(1);
        var other = Cna1979SyntheticContentCatalog.ArtifactV6;
        var context = CampaignContentContext.Create(other, Assert.Single(other.Definition.LegacyDefinition.Scenarios).ScenarioId);
        Assert.Throws<ArgumentException>(() => WellsTally.Project(context, world, Terminal(world, 1)));
    }

    // The terminal boundary admits every Wells pack. Each derives its wells from its own
    // markers and counts them with the one control rule.
    [Theory]
    [InlineData("tp.race-to-the-wells.v1", "c10-r08", 1, 0, "AxisWin")]
    [InlineData("tp.race-to-the-wells.contact-lab.v1", "c10-r08", 0, 2, "CommonwealthWin")]
    [InlineData("tp.race-to-the-wells.v2", "c10-r07", 1, 0, "AxisWin")]
    public void EveryWellsPackUsesTheSameControlRule(string setupId, string well, int north, int south, string outcome)
    {
        var setup = Cna1979BreakdownSetupCatalog.Definitions.Single(value => value.SetupId == setupId);
        var artifact = Cna1979SyntheticContentResolver.Instance.ResolveV6(setup.Content.Pack.PackId, setup.Content.Pack.Hash).Artifact!;
        var context = CampaignContentContext.Create(artifact, setup.Content.ScenarioId);
        Assert.True(WellsTally.Admits(context));
        // The contact lab starts three Commonwealth counters on its wells. This one becomes contested.
        var world = World(3, 3, [("north-rifle-04", well, 10)], setupId);
        var row = WellsTally.Project(context, world, Terminal(world, 3));
        Assert.Equal((3, north, south, true), (row.TotalWells, row.NorthWells, row.SouthWells, row.IsFinal));
        Assert.Equal(new WellsTerminalResult(Enum.Parse<WellsOutcome>(outcome), north, south), WellsTerminalResult.Evaluate(row));
        // A pack is admitted only with its own scenario.
        var foreign = Cna1979SyntheticContentCatalog.ArtifactV6;
        Assert.False(WellsTally.Admits(CampaignContentContext.Create(foreign,
            Assert.Single(foreign.Definition.LegacyDefinition.Scenarios).ScenarioId)));
    }

    private static CampaignWorldSnapshotV6 World(int turn, params (string Id, string Location, int Toe)[] changes) =>
        World(turn, 3, changes);

    private static CampaignWorldSnapshotV6 World(int turn, int stage, (string Id, string Location, int Toe)[] changes,
        string setupId = "tp.race-to-the-wells.v1")
    {
        var setup = Cna1979BreakdownSetupCatalog.Definitions.Single(value => value.SetupId == setupId);
        var created = CampaignCreationExecution.Execute(new CampaignCreationRequest(1, "wells-tally-test",
            Cna1979Ruleset.Manifest.Hash, 12345, setup.SetupId, setup.Hash, setup.Content.Pack.PackId,
            setup.Content.Pack.Hash, setup.Content.ScenarioId));
        Assert.True(created.IsCreated);
        var initial = created.CurrentSnapshot!.World;
        var byId = changes.ToDictionary(value => value.Id, StringComparer.Ordinal);
        var elements = initial.Elements.Select(element =>
        {
            var hasChange = byId.TryGetValue(element.ElementId, out var change);
            return new CampaignElementStateV5(element.ElementId, hasChange ? change.Location : element.CurrentLocationId,
                element.ReserveStatus, new CampaignElementOperationalStateV5(turn, stage, CapabilityPointAmount.Zero, 0, null, null),
                element.Components.Select(component => hasChange ? new CampaignComponentToeState(component.ComponentId,
                    change.Toe, component.InitialToeOrigin) : component));
        });
        var world = new CampaignWorldSnapshotV6(6, elements, initial.Representations.Select(rep =>
            byId.TryGetValue(Assert.Single(rep.BoundElementIds), out var change)
                ? new CampaignMapRepresentationState(rep.RepresentationId, change.Location, rep.BindingKind, rep.BoundElementIds)
                : rep), []);
        var artifact = Cna1979SyntheticContentResolver.Instance.ResolveV6(setup.Content.Pack.PackId, setup.Content.Pack.Hash).Artifact!;
        Assert.True(CampaignWorldV6Validator.IsValid(world, artifact, CampaignContentContext.Create(artifact, setup.Content.ScenarioId).Scenario));
        return world;
    }

    private static CampaignNativePostCombatPassV42 Terminal(CampaignWorldSnapshotV6 world, int turn)
    {
        var positions = Cna1979LandSequenceV4.CreateTurn(turn);
        var convoy = positions.Last(position => position.PhaseId == LandPhaseIds.TruckConvoyMovement);
        var pass = new CampaignNativeTruckConvoyPassV41(41, "wells-tally-test", 100, "sha256:" + new string('a', 64),
            LandSide.Axis, convoy.PositionId, Cna1979LandSequenceV4.GetNext(convoy).PositionId,
            CampaignNativeCombatPaidWorldV22.Hash(world));
        var rail = CampaignNativePostCombatPassV42.Create(pass, LandSide.Axis, turn, pass.StateVersion);
        var towing = CampaignNativePostCombatPassV42.Create(rail, LandSide.Axis, turn, rail.StateVersion);
        var maintenance = CampaignNativePostCombatPassV42.Create(towing, LandSide.Axis, turn, towing.StateVersion);
        return CampaignNativePostCombatPassV42.Create(maintenance, LandSide.Axis, turn, maintenance.StateVersion);
    }
}
