# Race to the Wells v2 terminal result

For `tp.race-to-the-wells.v2`, Core's `WellsTerminalResult.Evaluate` takes a final
Turn 3 `WellsTallyRow`. North counts for Axis and South for Commonwealth. The side
holding more wells wins. Equal counts, including zero each, draw. The existing
tally defines control. Its loss totals and loss-based `Standing` have no effect.

## Host boundary

At Turn 3 End of Turn the Host reads the accepted or replayed final post-combat pass and
its matching retained world. `WellsTally.Project` admits the v1, contact-lab and v2
packs with one control calculation. `CampaignHostAdapter.QueryTerminal` evaluates the
resulting row. Discovery, openings, submissions and observations all read that one
predicate. No Turn 4 rollover and no new event are needed, so a cold replay of the same
history yields the same result.

The Host exposes the same game-over marker to both seats only at that boundary. It
appears in each seat's observation and in discovery, whose `open` list is empty.

```json
{
  "terminal": { "result": "AxisWin", "axisWells": 2, "commonwealthWells": 1, "turn": 3 }
}
```

`result` is `AxisWin`, `CommonwealthWin`, or `Draw`. Both counts are held wells
at the end of `turn`. Once terminal, neither seat receives a decision. Openings and
new submissions from either seat return HTTP 409 with `game-over`, and the journal
keeps its bytes. An exact retry of an earlier accepted submission still returns its
receipt. The marker is omitted before the game ends, so earlier observations and
discovery responses keep their bytes. No event bytes changed.
