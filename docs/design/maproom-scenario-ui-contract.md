# Maproom scenario preview UI contract

Status: mocked client integration; no Host endpoint yet. See [layout proposal](maproom-hex-map-contract.md).

The default hot-seat route uses an unavailable layout provider. The development-only
`/hot-seat-wells` route opts into invented Race to the Wells fixtures; it is not a
source of authoritative scenario facts. The Host integration should replace this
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

`ScenarioTally` and `TurnCard` each carry the same revision binding and `version: 1`.
Tally contains current wells (location id and holder: `axis`, `commonwealth`,
`unheld`, or `unknown`), current side totals (wells held, cumulative strength lost),
completed turn rows, and a nullable end summary. A turn card contains turn number,
total turns, initiative and weather display text. No client derivation from unit
positions, no rules calculations. Unknown or withheld facts must be absent or
explicitly unknown, never inferred from missing opposing counters.

The provider must supply only the current audience's authorized facts, including
history and aggregate totals. Cross-seat aggregate release is a Host decision;
never send hidden facts to the client for masking. Mock panels clearly identify
sample data and display “Preview result, not an official outcome”. The Host is
responsible for final-boundary detection and summary; UI does not infer completion
from turn number alone. All seat data, selections and offers are discarded on
handoff; asynchronous responses from an older epoch are ignored.

## Action flow

Map selection is intent only; movement offers come from explicit current opening
entries aligned to opaque refs. Display exact rational cost and supplied details;
review and confirm one alternative, submitting through existing v2 owner action
path unchanged. Movement completion uses an offered completion ref only. Refresh
after acceptance and invalidate obsolete selection and refs. No route finding or
cost computation in the client.
