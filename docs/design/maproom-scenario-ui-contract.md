# Maproom scenario preview UI contract

Status: mocked client integration; no Host endpoint yet. See [layout proposal](maproom-hex-map-contract.md).

The default hot-seat route uses an unavailable layout provider. The development-only
`/hot-seat-wells` route opts into invented Race to the Wells fixtures for the
explicit fake campaign ID `campaign-wells-fixture`; it is not a source of
authoritative scenario facts. Other campaign IDs still use the read-only panel. The Host integration should replace this
provider with a seat-authorized resource reader, not change action submission.

## Revision binding

Every response must echo `campaignId`, `audience`, `observationRevision` exactly.
The static layout envelope has `version: 1`, `layoutHash`,
`gridOrientation: "pointy-odd-row-one-based"`, `hexes`, `hexsides`, `markers`.
It contains no unit placements. Bounds are one-based integers, at most 1000 per
axis; identifiers and coordinates are unique. Unknown versions/enums are invalid.
Intersect geography with observation locations; only public fixture feature edges
are admitted until Host supplies an authorized feature cut. Build counters only
from `ownElements`. Missing or invalid layout preserves read-only state.

## Scenario data (v1)

`LayoutResponse` contains `layout: LayoutEnvelope` and optional `tally: ScenarioTally`
and `turnCard: TurnCard`. All three carry the revision binding independently.
The provider receives the current observation and seat credential; it must not
retain credentials or results after the request. The Host may expose separate
resources or inline fields, provided they are bound to the same observation.

| Field | Type and meaning |
| --- | --- |
| `ScenarioTally.version` | Literal `1` |
| `campaignId`, `audience`, `observationRevision` | Exact observation identity; audience `axis` (North) or `commonwealth` (South) |
| `wells[]` | `{hexId: string, holder: "axis" \| "commonwealth" \| "unheld" \| "unknown"}`; unique, admitted well IDs. `unheld` includes contested wells that count for neither side; `unknown` means withheld/not exposed. |
| `current` | `TallyRow`, latest authorized standing; turn 0 is an initial tally before any completed turn |
| `history[]` | Ordered completed `TallyRow`s, contiguous from turn 1; omit entire tally if these facts cannot be released for this audience |
| `TallyRow.turn` | Integer 0–3, never beyond current observation turn (history starts at 1) |
| `TallyRow.axis`, `TallyRow.commonwealth` | `{wellsHeld: integer 0–3, cumulativeLosses: nonnegative safe integer}`; strength loss measured in TOE units as defined by Core |
| `endSummary` | `string \| null`; authorized preview standing and reason, non-null only when Core's final terminal-pass tally is confirmed |
| `TurnCard.version` | Literal `1` |
| `campaignId`, `audience`, `observationRevision` | Same exact binding as above |
| `turn`, `totalTurns` | Current observed game turn (1–3), literal total 3 |
| `initiative`, `weather` | Audience-authorized display strings; may be explicitly unknown, must not describe effects unsupported by rules |

Core's `WellsTally` provides the completed row (`GameTurn`, `TotalWells`,
`NorthWells`, `SouthWells`, `NorthLosses`, `SouthLosses`, `Standing`, `IsFinal`)
from an accepted terminal pass. Host maps that row to the UI contract and
collects history from retained accepted/replayed facts; `current` may be the
most recently completed row while a new turn is underway. The Host separately
exposes admitted well holders and turn-card facts. No client derivation from
unit positions or rules calculations. For the fake campaign only, sample data
changes by turn and explicit mock `positionId: "wells-fixture-complete"` exercises
the final summary. A real position ID is opaque and not interpreted by Maproom.

The provider must supply only the current audience's authorized facts, including
history and aggregate totals. Cross-seat aggregate release is a Host decision;
never send hidden facts to the client for masking. Mock panels clearly identify
sample data and display “Preview result, not an official outcome”. The Host is
responsible for final-boundary detection and summary; UI does not infer completion
from turn number alone. All seat data, selections and offers are discarded on
handoff; asynchronous responses from an older epoch are ignored.

## Action flow

Map selection is intent only; movement offers come from explicit current opening
entries aligned to opaque refs. Display exact rational cost and supplied details (the current Host cut supplies
only total numerator/denominator, not per-edge cost contributions);
review and confirm one alternative, submitting through existing v2 owner action
path unchanged. Movement completion uses an offered completion ref only. Refresh
after acceptance and invalidate obsolete selection and refs. No route finding or
cost computation in the client.

Hot-seat routing uses read-only discovery to select a player. Fetch opening details,
observations and layouts only for the confirmed seat. After acceptance, discover again
for the current player first. Clear the screen before changing players. While neither
seat has an opening, poll discovery three seconds after the last lookup finishes.
A rejected submission pauses discovery until the player retries.

Automatic completion requires exactly one advertised acting element, one loaded form,
one offered ref, and an explicitly supported stage and choice in the seat's visible cut.
Bind the choice to the current observation position. Never infer a pass from a form title
or a missing competitor. Post-combat phase review authorizes only rail movement, towing,
maintenance and patrol in order for that seat, turn, operation stage and acting-player slot.
Rediscover after each accepted owner submission and leave unexpected successors for review.
