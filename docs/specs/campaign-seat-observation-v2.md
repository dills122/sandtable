# Seat-filtered campaign observation (outward HTTP v2)

`POST /api/v2/campaigns/{campaignId}/observation` is a side-effect-free read on the same
Development-only, loopback, same-origin route group as opening discovery. Body:

```json
{"contractVersion":2,"credential":{"campaignId":"example","audience":"axis","epoch":1,"secret":"<seat secret>","expiresUnixMs":0}}
```

Credentials have the same campaign, seat, expiry and epoch checks as existing v2 reads.
The reply is `application/json` with `Cache-Control: no-store`; invalid credentials
return 401, rejected origin or remote address returns 403, malformed requests return
400, and an unavailable or invalid journal returns the existing v2 error envelope.

## Response

| Field | Meaning |
| --- | --- |
| `contractVersion`, `campaignId`, `audience` | Version 2, requested campaign, authenticated seat (axis or commonwealth). |
| `observationRevision` | Opaque deterministic SHA-256 of the published cut, including campaign and audience; equality only, not a global authority counter or action capability. |
| `position` | Committed `gameTurn`, `operationStage`, `positionId`, `activeSide` (nullable). Turn and stage follow the retained sequence and rollover history, not setup's initial turn. Null when no gameplay position is admitted. |
| `deadline` | Unix milliseconds for an already collecting owner round with an exposed choice at this cut, otherwise null. No round is opened or advanced by this read. |
| `worldAvailable` | False if no canonical owner world cut is available. Render only the state panel in that case. |
| `visibleLocations` | Stable `locationId`, `label` (ID fallback). |
| `visibleEdges` | `firstLocationId`, `secondLocationId` from the published topology. |
| `ownElements` | `elementId`, `parentFormationId`, `currentLocationId`, `displayLabel` (ID fallback), for independently placed own elements only. Race to the Wells v2 adds an optional `strength` (see below). |
| `apparentContacts` | Formation-accessible contact views: opaque `handle`, `observerFormationId`, `apparentLocationId`, `identification`, `access`, `isCurrent`. Lost contacts remain explicitly non-current; never substitute authoritative opposing identities or placement. |
| `terminal` | Present only once the game is over: `result` (`AxisWin`, `CommonwealthWin` or `Draw`), `axisWells`, `commonwealthWells`, `turn`. Both seats receive the same object. It is absent while play continues, so earlier responses and revisions are unchanged. |

| `layoutVersion`, `layoutHash`, `layout`, `tally`, `turnCard` | Race to the Wells v2 only (see below). Absent for every other campaign, so their responses and revisions are unchanged. |

The response reads a single verified committed head. It does not preview system steps
(the discovery route may preview them), create openings, persist events, update timing
high-water marks, arm timers, or insert a new journal cache entry. Read-only Marten
working sets use repeatable-read transaction isolation and are discarded without flushing.
Source setup and source-turn worlds are not represented by the admitted synthetic owner
projection: their response is a state panel without map rows.

The canonical owner location/edge projections do not expose display coordinates or
labels. No coordinates are guessed. Drawing a map requires an admitted, versioned
topology-presentation mapping keyed by published location IDs (including a declared
coordinate system); a UI should not infer positions from names or hidden World rows.
The Host supplies that mapping for one board, described next.

## Race to the Wells v2 scenario fields

For a `tp.race-to-the-wells.v2` campaign with an available world, the observation also
carries the fields below. Every other campaign omits all of them, including the other
Race to the Wells packs. The Host derives each field from the pinned content pack and
the retained history. A field the Host cannot derive is omitted, never guessed.

`layout`, `tally` and `turnCard` are envelopes. Each repeats `version: 1` and the exact
`campaignId`, `audience` and `observationRevision` of the observation that carries it.
`observationRevision` covers these fields too: it is computed over the whole response
with the three nested revision values still null.

| Field | Meaning |
| --- | --- |
| `layoutVersion` | Literal `1`. |
| `layoutHash` | Opaque SHA-256 of the static board (`gridOrientation`, `hexes`, `hexsides`, `markers`). Equal to `layout.layoutHash`. The board is public and never changes, so both seats receive the same value at every revision. It carries no play state. |
| `layout.gridOrientation` | `pointy-odd-row-one-based`: odd rows sit half a cell to the right. |
| `layout.hexes[]` | `id`, `col`, `row`, `terrain` (`clear` or `desert`) for exactly the locations in `visibleLocations`. The 12 by 13 board has 156. |
| `layout.hexsides[]` | `from`, `to`, `kind` (`ridge`, `track` or `road`). Both endpoints are always admitted hexes. The Ledge (escarpment) is 40 `ridge` hexsides, with 6 `track` and 2 `road` hexsides. |
| `layout.markers[]` | `hexId`, `kind: "well"`, `label` for the three wells. |
| `tally.wells[]` | `hexId` and `holder`: `axis`, `commonwealth`, `unheld` or `unknown`. |
| `tally.current`, `tally.history[]` | Rows `{turn, axis, commonwealth}`, each side `{wellsHeld, cumulativeLosses}`. `history` holds one row per completed turn, from turn 1. `current` is the latest completed row, or the turn 0 row before any turn is completed. |
| `tally.endSummary` | Null until the game is over. Then one sentence with the result and both counts, the same for both seats. |
| `turnCard` | `turn`, `totalTurns` (3), `initiative` (`axis`, `commonwealth` or `unknown`) and `weather` (`normal`, `hot`, `sandstorm`, `rainstorm` or `unknown`) for the current turn and Operation Stage. |
| `ownElements[].strength` | The element's current strength. Present only on the seat's own elements. |

**Coordinates.** The pack stores no display coordinates. The v2 generator names each hex
by column and row, and the Host turns those names into `col` and `row` only after the
pack's own topology proves them: every published edge must join two neighbours on that
grid and every neighbouring pair must have an edge. Unknown terrain, an unknown or
directed hexside feature, or any mismatch means no layout. Without a layout the Host
also omits `tally` and `turnCard`.

**Tally rows.** A row is Core's `WellsTally` for one completed turn, read from that
turn's accepted terminal pass and the settled world retained with it. A cold replay of
the same history gives the same rows. The turn 0 row comes from the scenario's initial
placements. Rows are a public scoreboard: both seats receive the same rows, and a row
appears only when its turn's terminal pass is accepted and never changes afterwards.
`cumulativeLosses` is strength lost since the start, in the same unit as `strength`.

**Holders.** `holder` uses Core's control rule: a well is held by the side that alone
has a surviving counter on it. The Host releases a holder only on a well where the
observing seat's own surviving counter stands. There it reads the seat's own side, or
`unheld` when the other side shares the hex. Every other well reads `unknown` until
the game is over, so an opposing arrival, departure or loss does not change this
seat's response. After the final tally every holder is released to both seats. The
published per-turn counts can still let a seat infer how many wells the other side
holds, though not which ones.

**Strength.** The source is the retained world's current TOE per component, summed per
element. The unit is the TOE strength point. Only the owning seat receives it. A missing
`strength` means unknown, and no opposing strength is ever sent.

Discover actionable elements via `POST /api/v2/campaigns/{campaignId}/openings/open`;
link `actingElementIds` to `ownElements.elementId`. Allowed-destination highlights
must come from the visible choices of the current owner opening and its public
references, never from topology alone. An observation is not an action submission
fence; existing opening revision and public-reference checks remain authoritative.
