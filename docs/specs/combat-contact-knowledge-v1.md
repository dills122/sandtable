# Campaign contact knowledge v1

This is the first Core implementation of the permanent contact-based fog rule
described in [the architecture decision](../history/combat-delivery.md "archived: docs/research/combat-fog-of-war-architecture-spike.md").
It is the foundation of the successor to `CMB-CON-005`, not another campaign
profile. Historical V6/V7 observations and P01 records keep their original
meaning. New campaigns must not publish this partial contact view until Core
source detection, durable replay, Host opening, and all outward consumers use
the successor together.

## Authority and event shape

Core alone emits `CampaignContactTransition` at an adjudicated authority cut.
Version 1 carries campaign, side, authority version, unique source event ID,
visibility rule ID, transition kind, observer-scoped handle, private bound map representation,
observer formation, apparent location, identification level and access scope.
The private binding and source IDs remain in authority storage. The handle is
allocated monotonically for each observing formation. Its stable scope is derived
from campaign, side, and own formation identity; another formation's contact count
cannot change this observer's handle or revision. The handle never derives from
an opponent ID or private hash.

Transitions are `observed`, `updated`, `lost`, and `rediscovered`. `Observed`
creates a new contact; `updated` changes an existing current contact after new
visible evidence; `lost` preserves its last-known fields and marks it stale;
`rediscovered` makes that same stale binding current after new observation.
A private authority transition may update source provenance without changing
any player-visible field. Such a transition does not advance audience revision.
No side-visible transition may be inferred solely from hidden enemy movement.

Replay rejects wrong campaign or side, regressing authority version, duplicate
source/contact pair, invented or reused handle, and a transition against the
wrong private binding. Event replay, not a caller-supplied World projection,
is the source of side contact knowledge for the successor.

`CampaignContactJournal` now retains canonical contact records beside the
campaign's committed movement stream. Its cold readback re-derives each record
from independently replayed movement events and compares exact bytes; a
missing, altered, or invented contact record fails closed. The journal owns
both sides' knowledge and emits only the requested side's view. This is the
Core replay contract that durable campaign storage must append atomically
with its source event. It does not by itself issue an owner opening.
`CampaignExercises` now carries this journal with its accepted event history;
session reconstruction independently replays contact records from that
history and rejects a mismatch. The current V7 observation remains a
historical reader. New owner observations must use the successor contact
projection and action set at one cut.

The default live source is Core's adjacency rule at creation and accepted
ordinary Movement v3 or Reaction Movement v2 cuts. Core compares map
representations at the before and after
cuts for each formation on both sides. A formation currently in the same or an
adjacent location gains or updates an observer-local contact; separation marks
that contact stale at its last apparent location. A later adjacent observation
rediscovers the same handle. Reaction eligibility does not control sight.
Derivation uses private truth only at event application and independently
replays the same transitions from the retained authority stream. Player queries
read side knowledge; they never inspect opposing World state to invent a contact.

## Player view and action boundary

Core's `CampaignContactOwnerVisibleCutV1` serializes the owner-facing part of
one contact/action cut in fixed JSON order: contract and campaign identity,
side and acting formation, contact audience revision, side contact observation,
published locations and edges, acting own element, and Movement offers with
origin, destination and exact total cost. Existing observation writers retain
full published map and own-element fields. It excludes the private authority
version, opposing representation binding, contact source event, and Core action
ID. Equal owner-visible cuts must produce identical bytes even when hidden
opponent positions differ. Host must durably bind these bytes to an authenticated
seat, opening revision and private action mapping before issuing a public action
reference. The projection is an input to that normal campaign path, not an
independently issuable decision.

`CampaignContactObservationV1` projects only contacts accessible to the acting
formation and an observer-scoped audience revision. A current contact can become a
visibility-qualified target candidate. A stale contact remains a last-known
marker and cannot be a direct-assault target candidate. A local contact is
usable by its observer; a side-shared contact is usable by the side. Combat
resources, obligations and timing must further filter target candidates before
any legal action is offered. A side observation never contains a private
opponent ID, source ID, or authority version. The private target lookup stays
inside Core and rejects stale or inaccessible handles.

Core now retains contact transitions with campaign evidence and supplies a same-cut owner
movement view and offers. Host stores a private owner opening and accepts contact-derived
movement through the durable journal. Host atomically stores the initial and per-step canonical
contact records with their source evidence, then compares them to Core re-adjudication on cold
read. The bounded native contact path has since gained Combat owner drafts and
submissions, including selection and later choices, through the trusted
[Host adapter](../../src/Cna.Core/Hosting/CampaignHostAdapter.cs). The current
[baseline evidence](../work/reviews/2026-10-24-rc-baseline-evidence.md) records
its selected assault/repeat and cold-replay scope. Its Development loopback route
does not certify public Combat activation or the original P01 profile. Explicit
sharing, full source-backed detection and the successor publication contract
remain open. This contract does not by itself admit Combat.

The shared adjacency source can also derive contact transitions for an atomic
addition of independently represented members. It rejects changed existing
state, mismatched or duplicate bindings and mixed-side additions. An unobserved
addition yields no opposing contact; an adjacent addition yields an opaque
contact handle. This accepts only already-adjudicated world cuts and does not
prove arrival timing or placement legality. No arrival event or normal Host
replay calls it yet; that integration remains open.
