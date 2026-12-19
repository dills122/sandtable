using Cna.Core.Campaigns;
using Cna.Core.Content;
using Cna.Core.Rules;

namespace Cna.Core.Scenario;

internal enum WellsStanding
{
    Draw,
    North,
    South,
}

// Derived preview result only: neither an authoritative event nor an official victory ruling.
internal sealed record WellsTallyRow(int GameTurn, int TotalWells, int NorthWells, int SouthWells,
    long NorthLosses, long SouthLosses, WellsStanding Standing, bool IsFinal);

internal static class WellsTally
{
    private const string SourceId = "sandtable-race-to-the-wells";
    private const string NorthSideId = "axis";
    private const string SouthSideId = "commonwealth";

    // Every admitted pack marks its wells and sides the same way, so one control rule serves them all.
    internal static bool Admits(CampaignContentContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.ArtifactV6 is not { } artifact) return false;
        var (admitted, scenarioId) = artifact.Identity.PackId switch
        {
            Cna1979BreakdownContentCatalog.RaceToTheWellsPackId => (Cna1979BreakdownContentCatalog.RaceToTheWellsArtifact, "race-to-the-wells"),
            Cna1979BreakdownContentCatalog.RaceToTheWellsContactLabPackId =>
                (Cna1979BreakdownContentCatalog.RaceToTheWellsContactLabArtifact, "race-to-the-wells-contact-lab"),
            Cna1979BreakdownContentCatalog.RaceToTheWellsV2PackId => (Cna1979BreakdownContentCatalog.RaceToTheWellsV2Artifact, "race-to-the-wells-v2"),
            _ => (null, null),
        };
        return admitted is not null && artifact.Identity == admitted.Identity && context.Scenario.ScenarioId == scenarioId;
    }

    /// <summary>True only for the v2 pack with its own scenario, the one board the Host draws.</summary>
    internal static bool AdmitsV2(CampaignContentContext context) =>
        Admits(context) && context.ArtifactV6!.Identity.PackId == Cna1979BreakdownContentCatalog.RaceToTheWellsV2PackId;

    // The generator records well markers as synthetic provenance locators because V6 has no
    // semantic location-tag field. Derive them rather than maintaining a second coordinate list.
    internal static IReadOnlyList<string> Wells(ContentPackV6Artifact artifact) =>
        [.. artifact.Definition.LegacyDefinition.Locations.Where(location => location.Origin.References.Any(reference =>
                reference.SourceId == SourceId && reference.Locator == $"map.well.{location.LocationId}"))
            .Select(location => location.LocationId).Order(StringComparer.Ordinal)];

    /// <summary>
    /// The one control rule: each well maps to the side that alone has surviving counters on it,
    /// or to null. A destroyed counter cannot hold a well; a hex occupied by surviving counters
    /// from both sides is contested and does not count for either side.
    /// </summary>
    internal static IReadOnlyDictionary<string, string?> Control(ContentPackV6Artifact artifact, CampaignWorldSnapshotV6 world)
    {
        var sides = artifact.Definition.LegacyDefinition.Elements.ToDictionary(element => element.ElementId,
            element => element.SideId, StringComparer.Ordinal);
        var present = world.Elements.Where(element => element.Components.Sum(component => (long)component.CurrentToe) > 0)
            .ToLookup(element => element.CurrentLocationId, element => sides[element.ElementId], StringComparer.Ordinal);
        return Wells(artifact).ToDictionary(well => well, well =>
        {
            var held = present[well].Distinct(StringComparer.Ordinal).ToArray();
            return held.Length == 1 ? held[0] : null;
        }, StringComparer.Ordinal);
    }

    /// <summary>
    /// The standing before any turn is completed, from the scenario's own initial placements.
    /// Nothing has been lost yet, so both loss totals are zero.
    /// </summary>
    internal static WellsTallyRow Initial(CampaignContentContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.ArtifactV6 is not { } artifact || !Admits(context))
            throw new ArgumentException("Wells tally requires the admitted Race to the Wells content.", nameof(context));
        var definition = artifact.Definition;
        var sides = definition.LegacyDefinition.Elements.ToDictionary(element => element.ElementId,
            element => element.SideId, StringComparer.Ordinal);
        var strength = definition.InitialPlacementCombatFacts.Where(facts => facts.ScenarioId == context.Scenario.ScenarioId)
            .ToDictionary(facts => facts.ElementId, facts => facts.InitialComponentToes.Sum(toe => (long)toe.CurrentToe), StringComparer.Ordinal);
        var present = context.Scenario.InitialPlacements
            .Where(placement => strength.TryGetValue(placement.ElementId, out var toe) && toe > 0)
            .ToLookup(placement => placement.LocationId, placement => sides[placement.ElementId], StringComparer.Ordinal);
        var wells = Wells(artifact);
        var holders = wells.Select(well => present[well].Distinct(StringComparer.Ordinal).ToArray())
            .Where(held => held.Length == 1).Select(held => held[0]).ToArray();
        return new(0, wells.Count, holders.Count(side => side == NorthSideId), holders.Count(side => side == SouthSideId),
            0, 0, WellsStanding.Draw, false);
    }

    /// <summary>
    /// Computes one preview tally row from a verified terminal post-combat pass and its retained
    /// world. The caller must obtain those inputs from accepted/replayed history; this projection
    /// does not establish authority, advance the turn, or disclose information to either seat.
    /// The terminal pass precedes End of Turn, so the final turn does not require a rollover event.
    /// </summary>
    internal static WellsTallyRow Project(CampaignContentContext context, CampaignWorldSnapshotV6 world,
        CampaignNativePostCombatPassV42 terminalPass)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(terminalPass);
        if (context.ArtifactV6 is not { } artifact || !Admits(context)
            || !CampaignWorldV6Validator.IsValid(world, artifact, context.Scenario))
            throw new ArgumentException("Wells tally requires the admitted Race to the Wells world.", nameof(context));
        var scenarioId = context.Scenario.ScenarioId;

        var ledger = world.Elements[0].OperationalState;
        var gameTurn = ledger.LedgerGameTurn;
        var positions = Cna1979LandSequenceV4.CreateTurn(gameTurn);
        var lastStage = positions[^2].OperationStage;
        if (terminalPass.ContractVersion != CampaignNativePostCombatPassV42.CurrentContractVersion
            || terminalPass.PositionId != positions[^2].PositionId || terminalPass.NextPositionId != positions[^1].PositionId
            || positions[^1].PhaseId != LandPhaseIds.EndOfTurn || ledger.LedgerOperationStage != lastStage
            || terminalPass.WorldHash != CampaignNativeCombatPaidWorldV22.Hash(world))
            throw new ArgumentException("Wells tally requires the terminal post-combat pass and its matching final-stage world.", nameof(terminalPass));

        var definition = artifact.Definition;
        var sides = definition.LegacyDefinition.Elements.ToDictionary(element => element.ElementId,
            element => element.SideId, StringComparer.Ordinal);
        var initial = definition.InitialPlacementCombatFacts.Where(facts => facts.ScenarioId == scenarioId)
            .ToDictionary(facts => facts.ElementId, facts => facts.InitialComponentToes.Sum(toe => (long)toe.CurrentToe), StringComparer.Ordinal);
        var current = world.Elements.ToDictionary(element => element.ElementId,
            element => element.Components.Sum(component => (long)component.CurrentToe), StringComparer.Ordinal);
        var holders = Control(artifact, world).Values.Where(side => side is not null).ToArray();
        var northWells = holders.Count(side => side == NorthSideId);
        var southWells = holders.Count(side => side == SouthSideId);
        var northLosses = Losses(NorthSideId);
        var southLosses = Losses(SouthSideId);
        var comparison = northWells.CompareTo(southWells);
        if (comparison == 0) comparison = southLosses.CompareTo(northLosses);
        var standing = comparison == 0 ? WellsStanding.Draw : comparison > 0 ? WellsStanding.North : WellsStanding.South;
        return new(gameTurn, Wells(artifact).Count, northWells, southWells, northLosses, southLosses, standing,
            gameTurn == context.Scenario.End.GameTurn);

        long Losses(string sideId) => world.Elements.Where(element => sides[element.ElementId] == sideId)
            .Sum(element => initial[element.ElementId] - current[element.ElementId]);
    }
}
