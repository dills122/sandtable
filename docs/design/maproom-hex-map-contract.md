# Maproom hex layout proposal

Status: prototype plus development-only mocked hot-seat integration; no Host route, schema or rules change. See [scenario UI contract](maproom-scenario-ui-contract.md).

## Rendering contract

The standalone `mr-hex-map` accepts `HexLayout` version 1, an own-side identifier,
an optional selected unit ID and a list of destination offers for that unit. Layout
contains only audience-approved display facts:

| Field | Meaning |
| --- | --- |
| `hexes[]: {id,col,row,terrain}` | Stable location ID, positive integer offset coordinates, clear/desert terrain |
| `hexsides[]: {from,to,kind}` | Two adjacent visible hex IDs; ridge, track or road |
| `markers[]: {hexId,kind,label}` | Visible objective marker (v1: well) |
| `units[]: {id,hexId,side,label,strength?}` | Visible counter; own side selectable; optional strength only when authorized |
| `allowedDestinations[]: {hexId,cpCost,costBreakdown}` | Explicit display offer for selected own unit; `cpCost` is a fixture number or exact Host-approved display string; cost breakdown is an array of approved strings |

One counter per cell is assumed in this prototype. Pointy-top, **one-based odd-row
offset** matches the committed invented pack's generator: odd rows are shifted
right by half a cell width. For radius R, center x = sqrt(3) R (col - 0.5 +
(row mod 2)/2), y = R + 1.5 R (row - 1). Ridge is drawn on the shared boundary,
track as a dashed center connection, road as a solid connection. Geometry is
display-only: adjacency checks reject malformed drawing edges, not game moves.
Missing endpoints, markers, units or offers outside supplied cells are not rendered.
No ID parsing, route finding, movement cost calculation or hidden-state inference
occurs in the component.

Up to and including 2,000 hexes use SVG polygons. Above 2,000, one bounded
2048-pixel-long-edge canvas draws the terrain and feature edges; camera changes
transform the existing scene instead of redrawing every cell. Both paths use
the same offset lookup (at most nine candidates per pointer hit), SVG focus and
offer overlays, HTML Field Atlas counters and native destination buttons.
Board focus supports arrow navigation by row/column and Enter/Space activation;
Tab reaches own counters and offers, with labels and a live cell summary.
Large-map terrain is a low-resolution overview, not a full-resolution tile atlas;
the existing camera supports 100–200% zoom. Production may need tiled rendering
and finer-grained zoom at full-map scale, especially if there are many counters.

## Host integration proposal (future)

T6 ([merged PR #685](https://github.com/dills122/sandtable/pull/685);
[observation contract](../specs/campaign-seat-observation-v2.md)) supplies
`visibleLocations` (IDs/labels), visible topology edges, own elements with
current location, audience-safe apparent contacts, position and observation
revision. It does not supply geometry, terrain or feature styles. The current
projection exposes the definition's locations and edges when world is available,
not necessarily a visibility-restricted geography in future scenarios.

**Preferred end state:** a seat-authorized, immutable scenario layout resource
keyed by layout schema version and opaque content/configuration hash. It contains
only static geography explicitly classified as public to that audience: IDs,
col/row, terrain, feature edges, objective definitions, and no unit placements,
current holders or private state. The same audience's observation references
the exact layout identity. Client intersects layout with the observation's
visible location IDs, drops edges unless both endpoints and feature are admitted,
and builds the dynamic marker/counter cut exclusively from that observation.
If geography itself is hidden, do not send full layout then mask it in the UI:
serve a seat-filtered visible layout cut instead, keyed by audience and
observation revision, or use the inline alternative below.

**Inline alternative:** version the observation with additive optional
`layoutVersion`, `layoutHash`, `gridOrientation` and per-visible-location
`col`, `row`, `terrain`, plus admitted feature edges and objective markers.
This is simpler for the first connected implementation and naturally shares the
observation's revision/fog boundary, but repeats static geometry on every read.
Do not substitute guessed coordinates or arbitrary x/y positions. Explicit
offset coordinates preserve hex geometry; x/y are pixels with ambiguous scale
and orientation. Missing/unsupported layout must retain the existing read-only
state panel. Never infer geometry from opaque location IDs.

Proposed envelope fields: `campaignId`, `audience`, `observationRevision`,
`layoutVersion: 1`, `layoutHash`, `gridOrientation: "pointy-odd-row-one-based"`
and the arrays above excluding units for static resources. For a public resource,
the hash identifies immutable static bytes; for filtered resources use an
opaque audience-scoped identity that does not disclose unseen changes. Validate
shape, unique IDs and coordinates, bounds, version, revision, campaign and
audience before rendering. Do not silently accept mismatched revisions or
unknown enum values. On seat handover, destroy the map, selection, offers,
tooltip, status text and any seat-scoped cache; discard late responses. A
truly public static layout may be cached by hash; never persist private cuts.
Contact summaries must use apparent handles/identification and approved location
only, not opposing representation IDs or private strength. Objective holder,
tally, weather, initiative, turn/stage, and end summary are additional
audience-approved dynamic observations, not derived from absent counters.

For destination offers, resolve current opening discovery's acting element IDs
to the selected own element, and project only that opening's visible choices and
opaque public action refs. Adapt exact rational host cost to an approved display
value and breakdown (do not recompute or round authority). Tie the list and
ref mapping to campaign, seat epoch, observation and opening revisions, and
selected element; clear it immediately on any change. If multiple refs share
one destination, present explicit alternatives instead of choosing a ref
arbitrarily. A destination event is intent, not submission or a move.
Confirm using the existing owner action API with the unchanged chosen ref and
revision; on acceptance refresh observation/discovery. No stale or unoffered
destination may be submitted.

## Lab and reproduction

Run from `src/Cna.Maproom`:

```sh
python3 scripts/generate-wells-layout.py
npm start
# Open http://127.0.0.1:4200/hex-lab
```

The committed JSON is projected from the invented 12 × 15 pack only. The
generator includes three objective markers and the North seat's 14 counters,
not opposing placements or source-derived content. The scenario draft describes
a larger earlier version; the committed pack is authoritative for this lab
(three wells on row 8, infantry-only roster). Forward counters have explicit
canned offers; selection produces intent only. Full turn/tally, holder, weather
and handover features are outside the isolated lab and exercised by the separate
mock hot-seat route.
Storybook: Workspace / Hex map.

The lab's benchmark toggle creates a synthetic 100 × 70 grid. Run
`npm run test:e2e -- e2e/hex-map.spec.ts` for repeatable browser measurements.

### Payload sizing at 7,000 hexes

A compact UTF-8 JSON model with 100 × 70 cells, nine-character ASCII IDs,
two terrain names and one-based integer coordinates measures approximately
388 kB raw / 37 kB gzip for cells alone. A 10%-featured grid (2,067 edges)
with explicit endpoint IDs and feature names measures 498 kB / 49 kB;
all 20,661 adjacency edges annotated as features would measure 1.48 MB /
102 kB. Measurements exclude dynamic units, observation envelope and HTTP
headers, and do not assume compression is always available. IDs/labels and
edge density affect size. Repeating 388 kB+ on every observation is unnecessary
when static geometry is public and reusable. A filtered inline cut should
carry only approved cells and edges, not padding to the full map size.

### Prototype benchmark

One local run on macOS arm64, Playwright 1.64.1 headless Chromium, desktop
viewport from the existing Playwright configuration, Angular development
build. Timings are illustrative and not a performance SLA:

| Metric | Result |
| --- | ---: |
| 180-cell SVG, map subtree element count | 313 |
| 7,000-cell canvas, map subtree element count | 25 |
| Switch from 180 cells to visible 7,000-cell canvas (driver wall clock) | 108 ms |
| 20 zoom clicks, click-to-second-animation-frame p95 | 32.9 ms |
| Animation-frame interval p95 during zoom | 16.7 ms |
| Ten-step pointer pan, driver wall clock | 178 ms |

This run uses a sparse dynamic overlay (one counter, one marker, no feature
edges at the stress size); it establishes large terrain geometry/rendering,
not a guarantee for thousands of simultaneous counters. The test checks
actual selection and offered destination on the canvas path too. Browser and
machine load can change timings; element-count assertion is deterministic.
