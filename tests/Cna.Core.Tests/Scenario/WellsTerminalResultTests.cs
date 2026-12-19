using Cna.Core.Scenario;

namespace Cna.Core.Tests.Scenario;

public sealed class WellsTerminalResultTests
{
    [Fact]
    public void NorthIsAxisAndSouthIsCommonwealth()
    {
        var north = new WellsTallyRow(3, 3, 2, 1, 10, 1, WellsStanding.North, true);
        var south = new WellsTallyRow(3, 3, 0, 1, 1, 10, WellsStanding.South, true);

        Assert.Equal(new WellsTerminalResult(WellsOutcome.AxisWin, 2, 1), WellsTerminalResult.Evaluate(north));
        Assert.Equal(new WellsTerminalResult(WellsOutcome.CommonwealthWin, 0, 1), WellsTerminalResult.Evaluate(south));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void EqualCountsAlwaysDrawRegardlessOfLosses(int wells)
    {
        var tied = new WellsTallyRow(3, 3, wells, wells, 12, 3, WellsStanding.South, true);
        var expected = new WellsTerminalResult(WellsOutcome.Draw, wells, wells);

        Assert.Equal(expected, WellsTerminalResult.Evaluate(tied));
        Assert.Equal(expected, WellsTerminalResult.Evaluate(tied with
        {
            NorthLosses = 3,
            SouthLosses = 12,
            Standing = WellsStanding.North,
        }));
    }

    [Fact]
    public void EveryThreeWellSplitIsDeterministicAndSymmetric()
    {
        const int total = 3;
        for (var north = 0; north <= total; north++)
        {
            for (var south = 0; south + north <= total; south++)
            {
                var row = new WellsTallyRow(3, total, north, south, 0, 0, WellsStanding.Draw, true);
                var result = WellsTerminalResult.Evaluate(row);
                Assert.Equal(result, WellsTerminalResult.Evaluate(row));
                Assert.Equal((north, south), (result.AxisWells, result.CommonwealthWells));
                Assert.Equal(north == south, result.Result == WellsOutcome.Draw);

                var swapped = WellsTerminalResult.Evaluate(row with { NorthWells = south, SouthWells = north });
                var opposite = result.Result switch
                {
                    WellsOutcome.AxisWin => WellsOutcome.CommonwealthWin,
                    WellsOutcome.CommonwealthWin => WellsOutcome.AxisWin,
                    _ => WellsOutcome.Draw,
                };
                Assert.Equal(new WellsTerminalResult(opposite, south, north), swapped);
            }
        }
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void RequiresFinalTurnThreeRow(int turn, bool isFinal)
    {
        var row = new WellsTallyRow(turn, 3, 1, 0, 0, 0, WellsStanding.North, isFinal);
        Assert.Throws<ArgumentException>("tally", () => WellsTerminalResult.Evaluate(row));
    }
}
