# Sandtable Naming and Domain Vocabulary

Sandtable draws on historical staff work, Kriegsspiel and campaign administration. Use flavor names
for major products and domains, and plain technical names inside modules. A name reserves a
responsibility; it does not imply a deployed service or implemented mechanic.

`PendingFromCursor` names the internal exercise sequence resolver. `CheckpointKey` names the
history-derived occurrence/mechanic used by checkpoint and replay dispatch; `CheckpointDispatch`
binds that key to its retained payload. `OccurrenceEventStore` names an in-memory immutable map
of retained events, predecessors, and associated in-memory state or World. Stage 1 second-side and
both role families in Stages 2 and 3 use their own `CheckpointOccurrence` keys; the standalone
Stage 1 first-side tails use the existing `Legacy` occurrence with distinct mechanic keys. `OccurrenceEventAddress`
distinguishes shared turn families by turn and position. Successor-turn native Reaction retains
its trigger and overlay at distinct mechanic keys within that chronological occurrence. For both successor acting sides,
Breakdown, Selection, Assault and Repeat use mechanic keys scoped to the accepted turn and Reserve position. The stage's first Reserve address identifies the V54 Fleet Repair entry that supplies its acting order.
The Turn Boundary address for initiative determination uses the turn closed by V55.
Every Turn 3 stage uses the same successor keys as Turn 2 with its own turn number.
`terminal` is the game-over result both seats receive after the final End of Turn. It is derived, not an event.
`IsSuccessorSelectionSlot` identifies the shared successor roles in submission and timeout handling. `CheckpointBinding` names the typed
pending cut and its immediate retained predecessor. `PendingDecision` is the temporary
compatibility projection, not a new Chronicle event or transport contract.

**OpenCodeReview (OCR)** names optional external PR-review tooling, not a Sandtable product,
Intelligence provider or authoritative game component. Its proposed
[pilot](docs/runbooks/optional-code-review.md) is opt-in and has no merge authority.

Local test **suites** select test projects; **shards** select CI-allocated Core groups
(`fast-*`, `long-*`, `r02-*`). These are developer-tooling terms, not game domains.
See [local testing](docs/runbooks/local-testing.md).

> Command decides. Staff plans. Dispatch carries. Umpire adjudicates. Chronicle remembers.
> Maproom shows.

The proposed [durable hosting architecture](docs/design/durable-orleans-campaign-hosting.md)
keeps grains, journals, schedulers and outboxes as technical modules. Umpire retains adjudication,
Chronicle history and Archives persistence; no new product names are introduced.

## Vocabulary

| Sandtable name                  | Technical responsibility              | Why                                                                       |
| ------------------------------- | ------------------------------------- | ------------------------------------------------------------------------- |
| **Umpire**                      | Deterministic simulation/rules engine | Direct Kriegsspiel lineage: the umpire adjudicates what actually happens. |
| **Maproom**                     | Main UI / campaign viewer             | Where you inspect the theater, units, supply, reports, and issue orders.  |
| **General Staff** / **Staff**   | Scripted planning system              | Converts strategic intent into concrete operational plans.                |
| **Command**                     | Human/AI strategic decision layer     | Decides _what we want to accomplish_.                                     |
| **Dispatch**                    | Command/event messaging               | Orders go in; reports/results come back.                                  |
| **Chronicle**                   | Event journal + replay                | Permanent authoritative history of the campaign.                          |
| **Archives**                    | Saves/snapshots/campaign storage      | Persistent campaign material.                                             |
| **Intelligence**                | Shared LLM service                    | Model routing, personas, narrative, optional memory.                      |
| **Signals**                     | gRPC/contracts/transport              | Historically appropriate and technically appropriate.                     |
| **Quartermaster**               | Logistics subsystem                   | Supply, fuel, water, ammunition, transport. Almost too perfect for CNA.   |
| **Order of Battle** / **ORBAT** | Units/formations definitions          | Actual military terminology.                                              |
| **Theater**                     | Map/world state                       | Geographic campaign environment.                                          |
| **Operations**                  | Movement/combat planning              | Operational actions and plan execution.                                   |
| **Air Staff**                   | Air subsystem                         | Straightforward historical terminology.                                   |
| **Admiralty**                   | Naval subsystem                       | More flavorful than `NavalService`.                                       |
| **Weather Bureau**              | Weather/environment                   | Period-flavored without being confusing.                                  |
| **War Diary**                   | Human-readable game history           | Narrative companion to Chronicle's machine event stream.                  |
| **Exercise**                    | Single simulation run                 | One automated simulation run.                                             |
| **Maneuvers**                   | Serial simulation/evaluation sets     | An ordered collection of Exercises.                                       |
| **War College**                 | AI evaluation/tournaments             | Run commanders against scenarios and measure performance.                 |

## Authority and application names

**Umpire** is the deterministic Core. Like a Kriegsspiel umpire, it knows the authoritative situation,
checks orders, resolves uncertainty and reports only what each side may know. Command, Staff,
Intelligence and Maproom cannot invent outcomes or mutate authority. Internally, use names such as
`CampaignEngine`, `MovementValidator` and `CombatResolver`, not a second layer of product branding.
`CampaignContactKnowledge` is a plain Core technical name for replayed side
knowledge in the permanent fog rule; `CampaignContactView` is its outward
projection, with private target binding retained only by Umpire.
`CampaignHostObservation` is the read-only display cut for an authenticated seat, not an
authoritative world, opening, or action capability.
`ScheduledArrivalIndex` is an internal Umpire technical name for a source-neutral
lookup; it does not execute arrivals or authorize a campaign action.
`ArrivalLabFixture` and `ArrivalLabState` name an isolated synthetic transition
model; they do not name a product or admitted campaign capability.
`CampaignScheduledArrivalContentDraft` names an internal content diagnostic, not
an admitted setup, artifact or campaign action.
`CampaignArrivalDraftIdentity` and `CampaignDeferredWorldDraft` name internal
candidate values; neither establishes an authoritative campaign identity or world.
`CampaignArrivalReplayDraft` and `CampaignArrivalDraftEventCodec` name a synthetic
replay experiment, not Chronicle events or Host persistence.
`CampaignArrivalSyntheticProfile` identifies one repository-owned test fixture;
it does not admit campaign creation.
`CampaignSyntheticArrivalPhase` names an isolated Core phase experiment; it is
not a Chronicle event, campaign save, or durable Host action.
`CampaignScheduledWorld6Bridge` and the journal's scheduled-World6 methods name
an internal synthetic integration cut, not a playable or historical campaign mode.
`CampaignScheduledWorld6NativePreambleCodec` names its versioned native-event envelope;
it is separate from the ordinary campaign event union.
`ContentScheduledArrival` names a source-linked scenario record in the production content
model; it is not itself a permitted campaign or an adjudicated arrival.
`ContentInitialGroup` records source-listed counters at a shared location without deciding
their attachment relationships or creating a map representation. `ContentSourceTruckQuantities`
retains printed quantities without allocating or motorizing trucks.
`ContentScheduledPackSerializer` and `ContentScheduledPackArtifact` name its canonical
content envelope and identity, not a campaign-admission profile.
`ContentScheduledCombatPackSerializer` and its artifact preserve partial combat facts,
source rating markers and TOE seeds; they do not activate unsupported combat rules.
`CampaignWorldV8Factory` constructs an internal scheduled-content initial world;
it does not admit a campaign or execute arrivals.
`CampaignSourceCreation` names the versioned source-initialization and replay contract;
the normal Host journal can retain it, but it is not a playable campaign session.
`Cna1979GrazianiCairoSourceExcerpt` builds partial source data for Cairo, not a complete
campaign or admitted map.
`CampaignPregameSourceCreation` names the provisional, source-backed Axis GT2 supply
planning cut; it is not full setup, convoy arrival, or campaign admission.
`CampaignSourceAuthorityState` retains the versioned successor's real setup choices,
partial force evidence and pending arrivals; it does not imply a playable campaign.
`CampaignSourceAxisSupplementalForces` names a versioned historical Axis source
supplement, not an executable formation or a complete order of battle.
`CampaignSourceBattlefield` records source-force locations and setup status; selected
independent units also enter World8, but grouped source evidence is not yet native play.
`CampaignGroupedWorld` retains a source-backed group and its motor reservations;
it is not yet an admitted native gameplay snapshot.
`Cna1979HistoricalMap` identifies the pinned map and the separately versioned,
provisional C/D seam policy; it does not certify the remaining map joins.
`IContentPackV6Resolver` supplies identity-checked certified content to ordinary creation and
Host replay; it is distinct from the source-initialization content envelope.
`Cna1979GrazianiCounterFacts` retains source-linked counter allowances for
identified Graziani formation members; it is not a complete scenario catalogue.
`CampaignElementMovedV3Factory.DeriveZocAuthority` is the shared World6 ZOC
calculation; it does not itself admit grouped historical content.
`ContentComponentToeLimit` records a shared source limit on selected component types;
the current combat capability cannot enforce it during play.
`ContentWeaponSourceProfile` and `ContentPrintedRating` preserve printed chart values
and markers, not adjudicated weapon behavior.
`CampaignNativeCombatSelectionStateV12` is the first internal Combat authority step:
it stores the selected contact action and private defender binding for deterministic
Exercise and Host replay. It is not a public Combat route or adjudicated result.
The normal Host's internal Combat opening and submission use the same seat and durable
journal as owner Movement; they do not publish a playable endpoint yet.
The private [actual repeated Movement completion contract](docs/specs/combat-actual-repeated-movement-completion-v1.md)
uses plain command names: `stop-element-movement`, `resolve-breakdown-stop` and
`complete-movement-segment`. Its trusted System actor resolves the pending empty stop; the owner
then completes Movement. Breakdown Determination entry reserves the next phase without claiming
that phase has executed or introducing another product name. C04's private native consumer uses
`CampaignCombatActualRepeatedMovementCompletion` and its codec; these remain technical module
names inside Umpire, with public activation governed separately.
The private [actual ordinal2 Breakdown completion reference](docs/specs/combat-actual-repeated-breakdown-completion-v1.md)
uses `complete-breakdown-segment`, authorized by System even though the catalog retains symbolic
first-side actor metadata. It enters Combat Position Determination without executing a Combat step
or introducing another product name. B03 uses the plain technical names `CampaignCombatActualRepeatedBreakdownCompletion` and its codec
inside Umpire; reviewed acceptance and public activation remain separate gates.
The private [authentic moved-repeat Breakdown reference](docs/specs/combat-actual-moved-repeat-breakdown-completion-v1.md)
uses the same plain `complete-breakdown-segment` command after full R02 moved-repeat completion.
R03 is its delivery label, not a product name. Its frozen 300-row reference, vector audit and all
788 nonterminal cuts pass. The private native consumer uses the plain technical names
`CampaignCombatActualMovedRepeatBreakdownCompletion` and its codec inside Umpire. Native parity
passes all 300 terminal rows. The private consumer merged in PR #216 after independent review and
exact-head hosted CI; public activation remains a separate gate.

P01 names the private ordinal-two Combat Position contract following R03; it is a delivery label,
not a new product. Its [acceptance matrix](docs/specs/combat-actual-moved-repeat-position-v1.md)
has a provisional private reference, bounded evidence and a disconnected
[owner alias draft](docs/specs/combat-p01-owner-projection-v0.md), but no supported public action.
The proposed alias is distinct from the Umpire-only `p01.` candidate identity. Any later native
implementation belongs inside Umpire under a plain technical name. The internal pure
`P01OwnerVisibleCodecV1` implements only approved private owner-visible bytes and IDs.
Accepted `CMB-POL-009` excludes voluntary surrender from
the initial RC bounded exercise; the remaining contract and proof gates still control admission.
The `combat-p01-no-attack-v0` name is a private ordinal-two contract inventory, not a new
Umpire capability or a completed Combat step path.
The `P01PrivateHostFoundation` name is a plain technical host module for disabled local
grant and fence experiments. Its probe records are not Chronicle events or Archives saves,
and they expose nothing to Maproom.
`P01A1PhysicalHostImportV1` is a private Core-to-host evidence adapter for one
pinned R03 cut; its import row is not an issued campaign or owner action.
`combat-p01-explicit-rba-v1` names a separate private successor for nonadjacent zero-assault
states with a retained defender RBA choice; it is not a public action or native consumer.
`CampaignCombatAutoSurrenderSourceV1` names the private pinned Content8/Setup8 Core reader;
it is a technical source boundary, not a campaign creator or a public Combat capability.
`CampaignCombatAutoSurrenderPreIssueSourceV1` names its canonical, unissuable source-byte seal;
its `source.` integrity label is not a creation binding or Chronicle receipt.

**Command** chooses strategic objectives, whether supplied by a person, scripted policy or optional
model. **Staff** converts intent into concrete deterministic plans. The Umpire validates and executes
accepted orders. **Intelligence** supplies untrusted proposals, personas, explanations and narrative;
it never owns campaign state or rules.

**Dispatch** is a domain order/report message. **Signals** is the transport carrying it. The protobuf
contract lives in `Cna.Intelligence.Contracts`; preserving message versions and wire compatibility
is a transport responsibility, while order legality stays in Core.

`CombatDependencySnapshot` and `CombatEvidenceRevisions` are internal Umpire helpers for
[private evidence revisions](docs/specs/combat-evidence-revisions-v1.md). They authenticate one
frozen legacy, PR334 or Snapshot-reconciled dependency set and retain its manifest identity; they are not admission certificates.
`CombatLegacyDependencyArchive` binds the fixed original P01 import adapter to its
authenticated original dependencies.

**Chronicle** is authoritative event history and replay. **War Diary** is its derived human-readable
account. **Archives** is campaign storage, snapshots and saves. The normal Host's internal
durable authority journal retains Core evidence and verifies it by replay, with private side
credential custody, owner-opening binding, atomic contact-record custody, and internal
contact-derived movement submission against the current equal-visible owner cut.
The same normal journal now retains internal contact-based Combat assault or no-attack
decisions with cold-replay receipts. Voluntary finish adds a V13 System no-attack completion
that records each remaining Combat successor through Reserve Release entry without releasing
reserves or adjudicating an assault. Selected infantry assault adds a V14 System no-effect
Barrage successor into Retreat Before Assault under the same durable owner submission. Defender
RBA move/decline candidates now come from the first side-scoped defender contact cut;
hidden occupancy does not control offer presence. Trusted Host draft keeps visible bytes
separate from private action IDs. An explicit defender decline uses a V15 owner event
and the normal durable Host receipt. A first defender retreat move uses a V16 owner
event, updates Core World/contact authority, and returns to the RBA choice through
the normal durable Host receipt. Further offered moves use the same ordered Core/Host
path. The next Core Force Assignment candidate binds only the owner's own current
infantry TOE; opponent allocation stays private. Core V17 and normal Host now
retain each owner's separate seal and cold-replay receipt. A distinct V18
System completion advances after both seals.
Normal campaign timing configuration is an explicit seven-window parent
binding retained in the durable Host journal; absent configuration blocks
Force Assignment opening and seals. Schema-5/6/7/8/9/10/11/12/13 journals stay read-only. Schema 14 retains one shared Force round for both seats at accepted RBA decline;
trusted deadline/high-water checks close incomplete rounds through Core V19 without
inventing an owner seal. Per-campaign round timeout grains tick these persisted Force
rounds even when neither owner queries an opening. The entry deadline never resets
on query or restart. Schema 14 also retains an RBA round at Barrage entry.
Background expiry records native V33 `combat-rba-cancelled`, preserving retreat
movement and reaching Reserve Release without a fabricated decline or combat result.
Core V20/normal Host complete the infantry-only empty
Anti Armor step from either Force outcome. Core V21 retains cancelled Close Assault
closure and same-slot Reserve Release. `force-unavailable` names a Core-verified
V19 System cancellation before a Force round exists when the selected contact
has no payable pinned role pair or timing envelope; it does not alter visible offer presence.
V34 names the explicit System cycle timeout: completed Reserve Release starts
a durable deadline, and expiry finishes the phase without fabricating an owner
choice or changing World/RNG. Cycle-control deadlines use their own per-campaign
round timeout grain, separate from Selection, RBA, Force, Retreat, Custody and Reserve Release.
V38 names explicit System Selection timeout: `no-selection` binds initial or
repeated decision entry, then uses native no-work continuation without an owner
choice. Its System identity is distinct from V12/V31 owner selection bytes.
V39 names the corrected initial owner selection when the initiative holder acts
last; V40 names its corresponding System timeout. Older V12/V38 evidence remains
readable under its recorded policy.
V37 names explicit System post-assault Retreat timeout: `refuse-retreat` applies
source refusal effects through settlement after the persisted result-entry deadline.
It is distinct from V33 RBA cancellation and from a defender-authored retreat.
V36 names the explicit System Custody timeout: the source-legal leave-unguarded
disposition records escape and deferred replacement eligibility, without an owner
choice or guard debit. A settlement-entry deadline drives background expiry and
atomic continuation into Reserve Release. Native support remains a single lot.
V35 names the explicit System Reserve Release timeout. It converts unresolved
Reserve I to Reserve II and retains unresolved Reserve II, preserving accepted
owner dispositions. Its entry deadline survives partial choices and restart;
completion enters the existing cycle-control lifecycle.
Initial V13/V21 completion enters V27 Reserve Release, and V28 offers Finish
alone when no Combat result cursor is retained;
normal Content 6 can resolve an exact-pack Combat source supplement for Basic Morale,
offensive ratings, and initial ammunition, with no positive draw until its hash is retained and replayed;
the 10-TOE adjacent-infantry assault setup is a normal catalog campaign;
its Core ammunition ledger is seeded by the same exact-pack source and must be
debited by replayed accepted settlements;
the normal positive-assault input cut binds both owner seals to those private facts;
Core V22 derives an ordered, replayable chart result from the retained RNG cursor,
binds both roles' paid capability points to canonical prior/paid normal World hashes,
and normal Host retains it with source-derived ammunition spend on cold readback,
and V24 now accepts World TOE/cohesion losses, moved retreat and pending
captives; Core V25 accepts custody disposition with typed guard or delayed
replacement assets and independent replay, while normal Host cold-replays the
System no-captive case;
internal V26 successor state derives Reserve Release, settled World, RNG,
and custody from accepted V25 without widening the historical V11 snapshot;
Exercise and normal Host cold-replay the V26 checkpoint, while the following
ordinary action remains pending;
normal Core Reserve Release rules derive only the acting side's due members,
choices, resulting World, and next-cycle movement allowance; Exercise and normal
Host retain and cold-replay V27 ordered choices and completion, with a side-safe
owner opening and fenced receipt. V28 names the separate authenticated
repeat-or-finish cycle choice; its Core event and normal Host cold replay enter
same-side Movement ordinal two or same-slot Truck Convoy. Repeat currently has
a released-unit movement witness; V29 now accepts one such owner movement
through normal Core/Host World/contact replay and a restart-stable receipt.
Raw ZOC qualification can use source-backed armor, reconnaissance and anti-tank
ratings; those names do not imply that their combat rules are admitted.
V41/V42 name explicit owner passes through convoy, rail, towing, maintenance
and patrol. V43 records second-side Reserve choices against the settled World and
completion to Movement. V58 is its versioned first post-preamble decision that rolls the expenditure
ledger to the current turn/stage; ordinary V43 decisions retain their prior byte contract. V44 records a one-hex second-side move-and-stop, retaining
any Reaction window. V45 records owner completion to Breakdown when no Reaction
is pending. Native V59 records a Reaction move and V60 records participant or window closure
over World V6. The Host uses the `reaction` owner route and `native-reaction` accepted-step
kind (contract 150), separate from `contact-reaction` contract 50. Both roles in Stages 2 and 3
use this same pending overlay; reactor-opened chains remain unsupported.
V30 records the cohortless Breakdown System determination into Combat with
normal Host cold replay. Internal V31 projects repeated Combat owner offers
without rebuilding V11 and binds an exact replayed owner choice. Exercise and
normal Host now accept it; a V32 voluntary finish reaches same-ordinal Reserve
Release and its subsequent cycle choice with cold replay. A selected V31 assault
uses the same native Combat event families V14-V28 against retained later-cycle
World, contact, and RNG authority, including World settlement and a restart-safe
Host receipt. A repeated defender RBA move now updates World/contact authority
before decline and remains replayable through the local owner HTTP route.
The repeated Force timeout retains cancellation and a no-result path to
same-slot Reserve Release. A second V28 Repeat can enter ordinal three when
a released-unit movement witness and retained Combat cursor exist. V28 has no
fixed ordinal cutoff; the tested third-cycle cut offers Finish only because
no legal witness remains;
Core rejects an unoffered Repeat event on replay. The bounded contact path covers an initial
assault plus two selected repeated assaults; further cycle shapes, vehicle accounting, and
certified public admission remain pending;
the internal Core custody cut derives captor choices from accepted V24 World,
current captor contact, and published route/terrain; normal Host now retains a
captor-only side-safe opening, submission and restart receipt, while the public
route and next campaign position remain pending;
the normal 10-TOE pack's separate retreat-source supplement pins side supply
anchors and Core derives post-result defender route/refusal offers from the
side contact cut; Core V23 and normal Host accept and cold-replay that
defender choice behind the durable seat/opening/reference fence;
positive Close Assault and non-infantry disposition remain unissued. Public
opening, Combat submission, and resume still need
their normal campaign path. A replay
checkpoint does not by itself
constitute a durable player save/resume product.

The normal journal's opt-in local `/api/v2/campaigns` route is a versioned
Host adapter for operator creation, seat grants, owner openings, and accepted
action acknowledgements; the private Core receipt stays in Chronicle/Archives.

**Maproom** is the player application: map, orders, legal actions and audience-safe reports.
`site/` is the existing project website, with labeled concept illustrations. The first Maproom target
is local hot-seat play; it must use the same typed, side-safe action boundary as every other client.
The accepted [local-server plan](docs/design/local-game-server-maproom-plan.md) starts with a
bounded Angular developer client before complete scenario play. **Field Atlas** names its
[visual direction](docs/design/maproom-design-system-v0.md) and internal Angular design library
`@sandtable/field-atlas`, not a new service or authority domain. The Angular CLI workspace is
`src/Cna.Maproom`, its first application is `maproom-alpha`, and Storybook is the living component
and pattern reference. The main application route offers a synthetic fixture study and a
URL-backed `?mode=campaign` local read mode using the same map presentation. `/connected`
remains a development deep link to the read-only operations view of one authorized initial
campaign cut through the generated client and loopback proxy; it is
not a command surface, a second authority, full hot-seat play or durable campaign resume.
The development-only `/hot-seat-wells` lane uses a mock layout provider and preview cards
with the same v2 owner action boundary as `/hot-seat`; the mock is not campaign authority.
**Operations workspace** describes Maproom's map, order inspector and linked formation records;
it adds no authority layer. The formation ledger is a player-view table, distinct from Chronicle's
authoritative event journal. War Diary entries may locate permitted formations without exposing
raw journal records or hidden causes.
The full-screen situation map and expanded order inspector are presentation states of this same
workspace; neither creates a separate command surface or campaign authority.
`Cna.Game.Contracts` contains the drafted outward OpenAPI browser and SignalR contracts;
private authority revisions remain server-side. This module is separate from
`Cna.Intelligence.Contracts`. Archives remains a host storage module, and War Diary remains an
audience-safe derived display rather than a raw Chronicle stream.
The [MAP-05 trusted host protocol](docs/specs/maproom-trusted-host-protocol-v1.md) keeps canonical
accepted-step evidence and publication heads in Chronicle/Archives private host records; Maproom
receives only authorized projected views and outward receipt status. Protocol design does not
instantiate a new service or a durable save path.
The MAP-06 trusted Core adapter stays inside Umpire; it exposes private accepted evidence to
the host while Chronicle/Archives still owns publication and recovery records.
MAP-07's temporary campaign grain lives in `Cna.OrleansHost`; it holds an opaque Umpire
session and an in-memory request record for the local rules lab. It is not Chronicle/Archives
durability or a Maproom endpoint. The host-owned side summary is a private bridge, not a
browser contract or a new authority source.
MAP-08A's `Cna.OrleansHost/Api` is a local ingress seam for operator bootstrap and seat sessions.
MAP-08B creation now binds the admitted Rules9 fixture, operator/request identity and one
short-lived grant pair; the campaign remains process-local. A bounded `/view` adapter renders
only the initial rules-lab cut from an authorized seat; later cuts fail closed pending a
coherent public successor projection. Approved private diary copy does not publish that view.
MAP-08B1 names the host-side prerequisite: typed permitted data and pinned presentation facts
between Umpire's side cut and Maproom's outward DTO. It grants no new authority to Maproom.
MAP-08B2 calls the process-local contact/action continuity record the **audience tracker**.
Its private side cut remains host data; Maproom receives only a validated player view. The
**presentation catalog** owns public fixture labels and layout, not Umpire authority.
The **audience outcome source** is a private Core hosting proof for one accepted transition.
It classifies known silent outcomes and approved diary keys. The owner-approved nine-entry
en-CA copy catalog and host-private audience tracker retain per-audience diary cursors and the
latest 50 entries, with outward IDs scoped to the seat session. They are not a browser diary,
public receipt or second adjudicator. MAP-09 names private seat-bound action ingress and exact
retry; it is not an HTTP submit or receipt route. The
**private outcome head binding** is the Orleans tracker's check that one paired proof and
both side cuts belong to the same accepted committed head. It grants no publication right.

**Proving Ground** names the local development test environment and
[runbook](docs/runbooks/proving-ground.md), not a game authority or separate service. Its first
Docker profile packages the Maproom shell and Development Orleans host; the Exercise Runner stays
a separate trusted CLI. Browser creation is limited to one admitted temporary fixture.
The **embedded local-play pilot** is an opt-in configuration of the existing Host, not a new
service. It uses the durable v2 API and private journal directory, not the temporary MAP-08 seat
sessions; see the [pilot results](docs/work/2026-11-embedded-local-play-pilot.md).
The [local play launcher](docs/work/embedded-local-play.md) serves the prebuilt Maproom from
that Host and opens the same synthetic campaign on each launch. The [Technical Preview bundle](docs/work/technical-preview-bundles.md)
packages both as a local application.

## Domain modules and reserved names

**Theater** owns geographic concepts and topology. **ORBAT** names immutable force and formation
definitions; campaign locations, status and losses belong to mutable world state. **Quartermaster**
names logistics rules such as supply, fuel, water, ammunition and transport. **Operations**, **Air
Staff**, **Admiralty** and **Weather Bureau** group related rule responsibilities. These names do not
justify independent microservices: keep domain modules together unless a real boundary requires one.

The pure Core uses technical namespaces for Rules, Randomness, Setups, Content, Campaigns,
Observations and Actions. Current capability status belongs to the
[roadmap](docs/roadmap/pre-alpha-roadmap.md), not this vocabulary.

Turn boundaries use the plain technical names `EndOfTurn`, `TurnInitiative`, and
`NoObligationTurnPhase` for native events. `TurnBoundaryPending` is an in-process Core
continuation, not a separate authority or transport. The Host reuses the existing stage-entry
opening names and assigns additive accepted-step versions to the boundary completions. The
existing Umpire remains authoritative. `TurnSuccessorPending` reuses stage-entry Reserve and
Movement opening names and accepted-step kinds, binding them to the successor history cursor.

## Simulation and evaluation

An **Exercise** is one fresh local simulation. A **Maneuver** is an ordered set of Exercises;
**Maneuvers** is the plural collection name. Current ExerciseRunner supports serial unpaired and
optional paired profiles with trusted local artifacts and deterministic replay checks.

`Cna.LoadHarness` is a plain technical name for a standalone developer tool that
exercises actual campaign grains either in-process or over the Development loopback HTTP API;
it is not an authoritative domain. Its synthetic checkpoint and full legal-choice policies,
coverage and optional replay fingerprints are developer evidence, distinct from Exercises and
Maneuvers. See the [harness README](tools/Cna.LoadHarness/README.md).

**War College** reserves the future evaluation environment: commander/persona comparisons,
tournaments, rule variants and strategy benchmarking. Existing Exercise/Maneuver reports are
instrumentation, not an implemented distributed tournament or evidence of model strength or balance.
Model-backed commanders and War College orchestration remain future work.

See [technical design](tech-design.md) for project mappings and authority rationale,
[documentation index](docs/README.md) for governing domain contracts, and
[Exercise Runner runbook](docs/runbooks/exercise-runner.md) for local commands. Historical implementation
checkpoints remain in the [dated ledger](docs/research/2026-10-05-project-documentation-snapshot.md)
and the linked domain research/reviews.

CampaignCombatActualReactionCombatEntry and its codec are private technical modules within Umpire.
The [Reaction-to-Combat entry contract](docs/specs/combat-actual-reaction-combat-entry-v1.md) uses existing
Movement stop/resolution/completion and System Breakdown names. A certified positive candidate at entry
is distinct from accepting a selection, paid attack or public action.

CampaignCombatActualMovedAssault and its codec are private Umpire modules for the
[actual moved-assault contract](docs/specs/combat-actual-moved-assault-v1.md). They join authenticated
Reaction-to-Combat entry to Selection, sealed Round, paid assault and mandatory settlement.
Reserve Release entry is their endpoint; the name does not imply public campaign activation.

CampaignCombatActualMovedContinuation and its codec are private Umpire technical modules for
[paid and armed continuation assessment](docs/specs/combat-actual-moved-continuation-v1.md). They
complete empty Reserve Release and retain prospective witness facts. The module name does not imply
a cycle-control offer, executable repeat, phase finish or public campaign activation.

CampaignCombatActualMovedCycleControl and its codec are private Umpire technical modules for
[actual moved cycle control](docs/specs/combat-actual-moved-cycle-control-v1.md). Finish denotes actual
closure of the current Movement and Combat phase with same-slot Truck Convoy entry. Pending repeat
intent denotes a source-bound non-executable request; it does not imply ordinal2 publication or
progress reset. The module name does not imply public campaign activation or executable Repeat.

`CampaignCombatActualMovedRepeatMovement` and its codec are private Umpire modules for
[authentic moved repeat Movement](docs/specs/combat-actual-moved-repeat-movement-v1.md).
Repeat publication means consuming the real pending intent once and opening ordinal2 Movement;
it does not rename or upgrade the historical pending intent into executable authority.
Movement here covers ordinary owner moves only. Stop, resolution, completion, later phases and
public campaign actions require separate lineage-aware integrations.

`CampaignCombatActualMovedRepeatMovementCompletion` and its codec name the separate private
[actual moved repeat Movement completion contract](docs/specs/combat-actual-moved-repeat-movement-completion-v1.md)
(R02); the R01 family above remains move-only. R02 authenticates 10 independent ledgers. True-zero
completion denotes one owner event; positive completion denotes owner stop, empty System
resolution and owner completion, three events. Historical ordinal1 and receipt-bound ordinal2
proofs remain distinct. Entry to Breakdown Determination does not imply Breakdown execution.
Local 325-row validation and independent implementation review at `07fac9f` are complete.
[PR #194](https://github.com/dills122/sandtable/pull/194) merged at `121baa5`;
[main CI run 38830848442](https://github.com/dills122/sandtable/actions/runs/38830848442), attempt 1,
verified all 3,716 rows across 26 execution processes. These technical module
names do not imply public activation, Runner adoption, acceptance of all 72 criteria or a first
release candidate.
