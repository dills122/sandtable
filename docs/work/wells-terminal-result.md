# Race to the Wells v2 terminal result

For `tp.race-to-the-wells.v2`, Core's `WellsTerminalResult.Evaluate` takes a final
Turn 3 `WellsTallyRow`. North counts for Axis and South for Commonwealth. The side
holding more wells wins. Equal counts, including zero each, draw. The existing
tally defines control. Its loss totals and loss-based `Standing` have no effect.

## A5b integration (planned)

At Turn 3 End of Turn, use the accepted or replayed final post-combat pass and
its matching retained world. `WellsTally.Project` currently admits only v1. A5b
must extend that projection to the v2 artifact and scenario, reuse its control
calculation, and evaluate the resulting row before offering any successor decision.
No Turn 4 rollover is needed.

The Host will expose the same game-over marker to both seats only at that boundary.

```json
{
  "terminal": { "result": "AxisWin", "axisWells": 2, "commonwealthWells": 1, "turn": 3 }
}
```

`result` is `AxisWin`, `CommonwealthWin`, or `Draw`. Both counts are held wells
at the end of `turn`. Once terminal, neither seat receives a decision and the Host
refuses submissions from both seats. N1 adds only the evaluator and tests. It
does not change Host observations, decisions, or event bytes.
