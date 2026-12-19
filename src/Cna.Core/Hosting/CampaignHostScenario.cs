using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using Cna.Core.Campaigns;
using Cna.Core.Content;
using Cna.Core.Exercises;
using Cna.Core.Rules;
using Cna.Core.Scenario;

namespace Cna.Core.Hosting;

// Display facts for the one board the Host draws, Race to the Wells v2. They are never
// action capabilities and no rule reads them.
public sealed record CampaignHostLayoutHex(string Id, int Col, int Row, string Terrain);
public sealed record CampaignHostLayoutHexside(string From, string To, string Kind);
public sealed record CampaignHostLayoutMarker(string HexId, string Kind, string Label);

/// <summary>Static public geography. The hash covers these fields only, never play state.</summary>
public sealed record CampaignHostLayout(string LayoutHash, string GridOrientation,
    IReadOnlyList<CampaignHostLayoutHex> Hexes, IReadOnlyList<CampaignHostLayoutHexside> Hexsides,
    IReadOnlyList<CampaignHostLayoutMarker> Markers);

public sealed record CampaignHostWell(string HexId, string Holder);
public sealed record CampaignHostSideTotals(int WellsHeld, long CumulativeLosses);
public sealed record CampaignHostTallyRow(int Turn, CampaignHostSideTotals Axis, CampaignHostSideTotals Commonwealth);
public sealed record CampaignHostTally(IReadOnlyList<CampaignHostWell> Wells, CampaignHostTallyRow Current,
    IReadOnlyList<CampaignHostTallyRow> History, string? EndSummary);
public sealed record CampaignHostTurnCard(int Turn, int TotalTurns, string Initiative, string Weather);

/// <summary>
/// The seat's scenario cut. Any part the Host cannot derive is null and is then not published.
/// <see cref="OwnStrength"/> holds only the observing side's own elements.
/// </summary>
public sealed record CampaignHostScenario(CampaignHostLayout? Layout, CampaignHostTally? Tally,
    CampaignHostTurnCard? TurnCard, IReadOnlyDictionary<string, long> OwnStrength)
{
    public const string GridOrientation = "pointy-odd-row-one-based";
    public const string HolderUnheld = "unheld";
    public const string HolderUnknown = "unknown";
    private const string Unknown = "unknown";

    private static readonly Lazy<CampaignHostLayout?> WellsV2Layout = new(() =>
    {
        var artifact = Cna1979BreakdownContentCatalog.RaceToTheWellsV2Artifact;
        var definition = artifact.Definition.LegacyDefinition;
        return TryBuildLayout(definition.Locations, definition.Edges, WellsTally.Wells(artifact));
    });

    internal static CampaignHostScenario? Project(ExerciseSession session, CampaignWorldSnapshotV6 world,
        LandSide side, int turn, int stage, LandSide? initiativeHolder, CampaignHostTerminal? terminal)
    {
        if (!WellsTally.AdmitsV2(session.Context)) return null;
        var artifact = session.Context.ArtifactV6!;
        var sideId = CampaignSnapshotSerializer.FormatSide(side);
        var sides = artifact.Definition.LegacyDefinition.Elements.ToDictionary(element => element.ElementId,
            element => element.SideId, StringComparer.Ordinal);
        // Source: the retained World's current TOE per component, summed per element. The unit is
        // the TOE strength point, the same unit the tally's losses use. Only the owner receives it.
        var strength = world.Elements.Where(element => sides[element.ElementId] == sideId)
            .ToDictionary(element => element.ElementId,
                element => element.Components.Sum(component => (long)component.CurrentToe), StringComparer.Ordinal);
        var layout = WellsV2Layout.Value;
        return new(layout, layout is null ? null : ProjectTally(session, artifact, world, strength, terminal),
            layout is null ? null : new CampaignHostTurnCard(turn, session.Context.Scenario.End.GameTurn,
                initiativeHolder is { } holder ? CampaignSnapshotSerializer.FormatSide(holder) : Unknown,
                Weather(session, turn, stage)), strength);
    }

    /// <summary>
    /// Builds the layout only when the pack's own topology proves the coordinates. The v2 generator
    /// names each hex by column and row. Those names become coordinates only if every published edge
    /// joins two neighbours of the one-based odd-row offset grid and no neighbouring pair lacks an
    /// edge. Any other terrain, feature or shape yields no layout instead of a guessed one.
    /// </summary>
    internal static CampaignHostLayout? TryBuildLayout(IReadOnlyList<ContentHex> locations,
        IReadOnlyList<ContentHexEdge> edges, IReadOnlyList<string> wells)
    {
        var cells = new Dictionary<string, (int Col, int Row)>(StringComparer.Ordinal);
        var hexes = new List<CampaignHostLayoutHex>();
        foreach (var location in locations.OrderBy(value => value.LocationId, StringComparer.Ordinal))
        {
            var match = Regex.Match(location.LocationId, "^c([0-9]{2})-r([0-9]{2})$", RegexOptions.CultureInvariant);
            var terrain = location.TerrainId switch
            {
                "land.terrain.clear" => "clear",
                "land.terrain.desert" => "desert",
                _ => null,
            };
            if (!match.Success || terrain is null) return null;
            var cell = (Col: int.Parse(match.Groups[1].ValueSpan, CultureInfo.InvariantCulture),
                Row: int.Parse(match.Groups[2].ValueSpan, CultureInfo.InvariantCulture));
            if (cell.Col < 1 || cell.Row < 1 || !cells.TryAdd(location.LocationId, cell)) return null;
            hexes.Add(new(location.LocationId, cell.Col, cell.Row, terrain));
        }
        var occupied = cells.Values.ToHashSet();
        if (occupied.Count != cells.Count) return null;
        // Odd rows sit half a cell to the right, so each cell has three forward neighbours.
        var expected = occupied.Sum(cell => new[]
        {
            (cell.Col + 1, cell.Row), (cell.Col, cell.Row + 1), (cell.Col + (cell.Row % 2 == 1 ? 1 : -1), cell.Row + 1),
        }.Count(occupied.Contains));
        var hexsides = new List<CampaignHostLayoutHexside>();
        var seen = new HashSet<(string, string)>();
        foreach (var edge in edges)
        {
            if (!cells.TryGetValue(edge.FirstLocationId, out var first) || !cells.TryGetValue(edge.SecondLocationId, out var second)
                || !Adjacent(first, second) || !seen.Add((edge.FirstLocationId, edge.SecondLocationId)))
                return null;
            foreach (var feature in edge.Features)
            {
                var kind = feature.FeatureId switch
                {
                    "land.edge.ridge" => "ridge",
                    "land.edge.track" => "track",
                    "land.edge.road" => "road",
                    _ => null,
                };
                if (kind is null || feature.DirectionFromLocationId is not null) return null;
                hexsides.Add(new(edge.FirstLocationId, edge.SecondLocationId, kind));
            }
        }
        if (seen.Count != expected || wells.Any(well => !cells.ContainsKey(well))) return null;
        var ordered = hexsides.OrderBy(value => value.From, StringComparer.Ordinal)
            .ThenBy(value => value.To, StringComparer.Ordinal).ThenBy(value => value.Kind, StringComparer.Ordinal).ToArray();
        if (ordered.Distinct().Count() != ordered.Length) return null;
        var markers = wells.Order(StringComparer.Ordinal).Select((well, index) =>
            new CampaignHostLayoutMarker(well, "well", $"Well {(index + 1).ToString(CultureInfo.InvariantCulture)}")).ToArray();
        var hash = Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { Version = 1, GridOrientation, Hexes = hexes, Hexsides = ordered, Markers = markers })));
        return new(hash, GridOrientation, hexes, ordered, markers);
    }

    private static bool Adjacent((int Col, int Row) first, (int Col, int Row) second)
    {
        var (low, high) = first.Row <= second.Row ? (first, second) : (second, first);
        if (low.Row == high.Row) return Math.Abs(low.Col - high.Col) == 1;
        return high.Row == low.Row + 1 && (high.Col == low.Col || high.Col == low.Col + (low.Row % 2 == 1 ? 1 : -1));
    }

    // Rows are the public scoreboard: they change only when a turn's terminal pass is accepted, and
    // both seats receive the same rows. A well's holder is released only where this seat already
    // knows it: on a well its own surviving counter stands on, or everywhere once the game is over.
    // Every other well reads "unknown", so an opposing arrival or departure changes nothing here.
    private static CampaignHostTally? ProjectTally(ExerciseSession session, ContentPackV6Artifact artifact,
        CampaignWorldSnapshotV6 world, Dictionary<string, long> strength,
        CampaignHostTerminal? terminal)
    {
        if (CampaignExercises.QueryCompletedWellsTallies(session) is not { } completed
            || completed.Where((row, index) => row.GameTurn != index + 1).Any()
            || (terminal is not null && (completed.Count == 0 || !completed[^1].IsFinal)))
            return null;
        var occupied = world.Elements.Where(element => strength.TryGetValue(element.ElementId, out var toe) && toe > 0)
            .Select(element => element.CurrentLocationId).ToHashSet(StringComparer.Ordinal);
        var wells = WellsTally.Control(artifact, world).OrderBy(pair => pair.Key, StringComparer.Ordinal)
            .Select(pair => new CampaignHostWell(pair.Key, terminal is not null || occupied.Contains(pair.Key)
                ? pair.Value ?? HolderUnheld : HolderUnknown)).ToArray();
        var history = completed.Select(Row).ToArray();
        var summary = terminal is null ? null : string.Create(CultureInfo.InvariantCulture,
            $"{terminal.Result switch { "AxisWin" => "Axis win", "CommonwealthWin" => "Commonwealth win", _ => "Draw" }}: Axis holds {terminal.AxisWells} of {wells.Length} wells, Commonwealth holds {terminal.CommonwealthWells}.");
        return new(wells, history.Length == 0 ? Row(WellsTally.Initial(session.Context)) : history[^1], history, summary);

        static CampaignHostTallyRow Row(WellsTallyRow row) =>
            new(row.GameTurn, new(row.NorthWells, row.NorthLosses), new(row.SouthWells, row.SouthLosses));
    }

    // Weather is already a seat-visible fact. Before the stage's determination it reads "unknown".
    private static string Weather(ExerciseSession session, int turn, int stage)
    {
        var kind = session.CurrentHistory.OfType<CampaignNativeWeatherDeterminationV50>()
                .LastOrDefault(value => value.GameTurn == turn && value.OperationStage == stage)?.Kind
            ?? session.CurrentSnapshot.OperationStageWeather
                .SingleOrDefault(value => value.GameTurn == turn && value.OperationStage == stage)?.Kind;
        return kind switch
        {
            WeatherKind.Normal => "normal",
            WeatherKind.Hot => "hot",
            WeatherKind.Sandstorm => "sandstorm",
            WeatherKind.Rainstorm => "rainstorm",
            _ => Unknown,
        };
    }
}
