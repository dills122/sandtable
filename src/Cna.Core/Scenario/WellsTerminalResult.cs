namespace Cna.Core.Scenario;

internal enum WellsOutcome
{
    Draw,
    AxisWin,
    CommonwealthWin,
}

internal sealed record WellsTerminalResult(WellsOutcome Result, int AxisWells, int CommonwealthWells)
{
    internal static WellsTerminalResult Evaluate(WellsTallyRow tally)
    {
        ArgumentNullException.ThrowIfNull(tally);
        if (!tally.IsFinal || tally.GameTurn != 3)
            throw new ArgumentException("Expected the final Turn 3 wells tally.", nameof(tally));

        // The preview standing breaks ties by losses. The v2 terminal rule uses only held wells.
        var result = tally.NorthWells.CompareTo(tally.SouthWells) switch
        {
            > 0 => WellsOutcome.AxisWin,
            < 0 => WellsOutcome.CommonwealthWin,
            _ => WellsOutcome.Draw,
        };
        return new(result, tally.NorthWells, tally.SouthWells);
    }
}
