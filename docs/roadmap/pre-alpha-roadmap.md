# Sandtable Pre-Alpha Roadmap

Current execution checkpoint: [RC checklist](../work/plans/2026-10-24-rc-checklist.md).
It records bounded implementation evidence and pass criteria without replacing
the canonical Combat and MVP gates below.

**Status correction, 2026-11-26:** Current checkpoint below supersedes the November 21
readiness finding and older task-status prose. Tasks 020–021 and bounded Exercise/Runner
adoption 022–023 landed; the Development HTTP path and Runner remain distinct. Original P01
certification and release acceptance remain separate from the synthetic checkpoint.

**Status:** Active

**Rules target:** `cna-1979.1`

**First playable scenario:** Land-only `Graziani's Offensive`

## Outcome

Deliver a visible, deterministic skeleton quickly, then expand it into a faithful implementation
of the shortest published scenario. Future architecture is protected through typed contracts,
versioned rule data, replay, source provenance, and explicit extension points. Unsupported rules
remain unsupported; they are never replaced with invented approximations.

Sprints below are capability increments rather than calendar promises. The first five are planned
in implementation-sized tasks. Later work remains milestone-level until the skeleton exposes the
real transcription and integration cost.

## Status model and document ownership

Sandtable uses four distinct delivery states. A narrower state never implies a later one:

| State | Meaning | Evidence required |
| --- | --- | --- |
| Researched | Sources, ambiguities, and a bounded direction are recorded | Source inventory, ruling or decision record, and explicit unknowns |
| Contract-frozen | Versioned shapes, invariants, transitions, and negative cases are executable as retained contract evidence | Spec/schema/fixtures plus failure-sensitive oracle; no production capability claim |
| Implemented | The Umpire can execute and replay the capability through typed runtime code | Focused C# tests, compatibility/recovery checks, and build/format evidence |
| Activated and witnessed | Side-safe public actions and strict Exercise/Runner evidence use the capability end to end | Disclosure negatives, admission tests, reconstruction/readjudication, and retained deterministic runs |

This roadmap is the canonical source for current capability and cross-package sequencing. The
[Combat plan](../design/combat-cycle-implementation-plan.md) owns Combat task dependencies and
checkpoint evidence. `README.md` summarizes the executable product; `tech-design.md` owns stable
architecture; `naming-overview.md` owns vocabulary. Research and review files are dated evidence,
not live status ledgers. When those files disagree, correct this roadmap first and update summaries
in the same change.

## Current checkpoint and next gates

As of 2026-11-28, the real Development/loopback HTTP Host can
create a fresh synthetic campaign, discover openings for both seats, traverse all 112
Turn 1 catalog positions across Operation Stages 1–3, and cross End of Turn through
Turn 2 initiative declaration and weather to the **open, unaccepted** Reserve Designation.
The completion/pass checkpoint proof (#646, #651, #652) compares cold replay with live state
at each stage/turn boundary and repeats identical seeded canonical event bytes. The additive
GT12→13 fixture also crosses the season boundary. Current turn is derived from accepted history,
with the initial setup stamp as the starting value, never treated as the current turn. Stage 2/3 Movement has stage-local CP accounting (native Reserve
V58, #654); occurrence-scoped HTTP owner and System continuations (#640, #645, #648–#650)
and bounded real Combat owner rounds (#658) have separate replay tests. The combat-capable
GT1 fixture (#669) additionally proves selected owner outcomes and seeded full-turn replay.

This is a synthetic engine checkpoint, not a complete scenario, not exhaustive legal-branch
coverage, and not an end-user release. Native Reaction resolution and closure (#655) admit triggering moves through
both roles in Stages 2 and 3, using native V59/V60 and Host contract 150. The reacting
seat has the opening, the moving seat waits, and closure resumes the suspended Movement.
Empty windows (including the retained #661 seed-6 prefix) close automatically; reactor-opened
chains remain unsupported. A1 adds the successor-turn first-side Reserve and Movement owner
routes through Movement completion. Successor-turn Reaction, Breakdown onward, and Turns 3–6 remain open,
as do source-backed campaign admission, supply/victory rulings, executor migration, release
packaging and Maproom play. The intended distribution excludes source-derived data; the
[content-pack separation design](../work/plans/2026-11-25-content-pack-separation-design.md)
is not yet implemented, and source-derived research/data remain in the repository.

The [RC checklist](../work/plans/2026-10-24-rc-checklist.md) and
[load harness](../../tools/Cna.LoadHarness/README.md) distinguish remaining release gates from
this proof. Original P01 retains its separate provisional certification lineage; the October 24
[baseline evidence matrix](../work/reviews/2026-10-24-rc-baseline-evidence.md) is historical.
The engine-only RC requires further native progression and is distinct from first playable MVP.

| Next gate | Concrete outcome |
| --- | --- |
| Contract checkpoint B | Parent003 authority composition and exact 003-to-004 handoff are complete. Task004A/B side and private Exercise contracts, round-v2, result-v2 and native cycle-finish composition are accepted under [strict clock privacy](../design/combat-cycle-policy-reconciliation.md#clock-privacy-correction--owner-decision-2026-09-15). Task004C integrated readback and all72 AC reconciliation are accepted; checkpoint B is complete. |
| Dormant Core,005–019 | Foundations, creation and selected inherited adapters are implemented. [Initial H](../design/combat-cycle-implementation-plan.md#task008-execution-index) is accepted with 368 exact restore roots across 286 retained histories; actual-publication evidence remains open. Tasks009–016 are accepted: identity, selection, private orders, atomic costs, deterministic results, losses, retreat, custody, relationships and round closure. Isolated Release base validation017A1 is also accepted; isolated lifecycle017A2 is accepted with timed choices, fallback, replay and explicit completion. Task017B connects settled Combat to empty Release. The held-I no-move predecessor now replays actual first opening through empty Combat without releasing the unit. Task017C connects that history to native release-I and deterministic conversion fallback. Task018A adds relationship-aware costs;018B adds isolated atomic ordinary Movement/replay. Task019A adds pure trusted-boundary Movement witnesses. Task019B authenticates inherited released-I progress/armed continuation. Task019C adds authenticated guarded repeat/finish for that path. Task018C admits one actual released-I ordinal2 move. Task018D completes that Movement at authority31 and expires the receipt-bound exception. Task019D1 supplies native Result2 settled evidence with synthetic earlier Movement. Task019D2 freezes the separate [settled-control executable contract](../specs/combat-settled-control-v1.md); Task019D3 implements private native settled control. Task019E0/019E1 admit two actual opening histories through a supported candidate before selection; the subsequent019F0–019F6 sequence now provides actual selection, round entry, assault admission and native paid assault through immediate closure into Reserve Release. PAC01 freezes the next actual empty Release and repeat/finish contract, now consumed by private native continuation. The actual repeated-Movement reference contract now defines up to four safe ordinary moves from the authentic repeat terminal. NRM01 implements private native consumption of those moves; C02 adds the private actual completion executable contract and C04 implements its private native consumer; later-II/consumed lineage remains a separate gate; [bounded delivery plan](../history/combat-delivery.md "archived: docs/design/combat-cycle-movement-delivery-plan.md"). Every state-changing family retains cumulative replay and recovery obligations. |
| Public Core,020–021 | Merged bounded audience-safe Combat actions and capability admission; continue to reject unsupported profiles. Development HTTP support does not establish public release certification. |
| Exercise and Runner,022–024 | Bounded adoption 022–023 merged; remaining evidence and complete continual-cycle Runner support are separate from HTTP checkpoint proof. |
| Skeleton closeout,025 | Reconcile all Combat ACs and remaining Contact/Engaged gaps, run the full gate, and demonstrate one authentic start-to-repeat-or-finish loop before declaring the working skeleton reached. |
| MVP expansion | The [six-turn source-surface inventory](../history/scenario-data-and-rulings.md "archived: docs/research/2026-10-18-graziani-six-turn-surface-inventory.md"), [working release inventory](../work/plans/2026-11-12-graziani-playable-rc-inventory.md), [source register](../history/scenario-data-and-rulings.md "archived: docs/work/plans/2026-11-12-graziani-source-register.md") and [next work order](../history/scenario-data-and-rulings.md "archived: docs/work/plans/2026-11-12-graziani-rc-work-order.md") are retained; reconcile their gaps and measure exact exercised rules/data before freezing implementation slices. Source-verified content, remaining Land rules/victory, durable save/resume, hot-seat privacy, and minimal Maproom retain separate exit gates below. |

The [first-release audit](../research/2026-10-05-first-release-audit.md) checks this entire route
against current runtime, tests, services, content and build configuration. It separates researched,
contract-frozen, private native and public capabilities, and defines dependency packets
`REL-AUD-01` through `12`. Those packets do not replace Combat task contracts. Complete scenario
size and effort remain unknown until `MVP-GATE-01`; the audit uses observed session history for
bounded estimates and makes no calendar or percentage-complete promise. Distribution additionally
requires the proposed local packaging/support/rights gate `MVP-GATE-07` below. This delivery hygiene
addition does not expand gameplay scope.

The [current simulator checkpoint](../history/foundation-capabilities.md "archived: docs/research/simulator-post-merge-checkin.md")
repeats the existing Truck study. Broader Combat seed/branch coverage belongs after022–024; dormant
Core integration evidence is required earlier at E/G/H. Balance
claims and model-backed commander evaluation remain separate future studies.

The earlier temporary Rules9 grain remains a separate fixture path. The normal local Host uses the PostgreSQL/Marten journal (SQLite remains a Development/test baseline), authenticated owner submissions/receipts and cold replay for bounded synthetic Combat and the Turn 2 first-side Movement completion checkpoint. Its opt-in Development loopback routes do not certify production hosting, public Combat or the complete user-facing save/resume lifecycle.
DecisionWorker registers its client but does not dispatch campaign decisions. The earlier planning
direction after `b8be39a` has been executed through checkpoint B and the bounded Orleans probe;
the inherited-path handoff and progressive Core evidence remain implementation gates.
The [creation publication evidence gate `HOST-PUB-001`](../specs/combat-authority-envelope-v1.md#runtime-evidence-ownership)
retains Task008's actual-persistence obligation after020–021 and one verified023 trace. A2/H can
close their Core codec/replay scope while publication evidence stays open; production hosting and
durable save/resume cannot inherit a passing claim from memory CAS or creation-only readback.

### Bounded hosting investigation — HOST-RSH-001

**Status:** [Research complete](../research/orleans-publication-feasibility.md) at input `6852088`;
production publication/storage proposal awaits owner acceptance. One isolated Rules9 probe matched12
accepted commands,13 writes and12 same-process reactivations, with duplicate/stale and write/reply
failure checks. Memory-backed recovery does not prove durable process restart. Scope stayed within
three primary files. The investigation remains independent of Combat checkpoint B; current Combat
status is recorded above rather than duplicated in this hosting history.

The completed investigation used this accepted scope:

- Use one current synthetic Rules9 campaign in an isolated test host. Inventory creation, query,
  submission and checkpoint seams; compare a direct-Core accepted trace with hosted execution.
- Test duplicate/stale submissions, lost reply after write, write failure and reactivation. Record
  provider/test-double semantics; memory-backed reactivation is not proof of durable process restart.
- Retain commands, source identity, canonical outcomes and failures in a research packet. Compare an
  atomic record with a journal/reconstructable checkpoint and recommend the event/checkpoint/receipt
  publication contract, audience mapping, recovery behavior and bounded implementation tasks.

The [accepted probe scope](../history/combat-delivery.md "archived: docs/reviews/combat-delivery-plan-author-review.md")
excludes shared authority registration changes, cloud deployment and model-backed dispatch. No
production provider is selected. The experiment closed with the linked decision-ready report,
including failure outcomes and unexercised cases; it does not close a durable-host acceptance gate.

Production hosting remains a separately approved contract-first increment. The planning target is
public Core activation020–021 plus one verified Combat Runner trace at023 and acceptance of the
host contract/storage decision.024's regression matrix remains mandatory for Combat closeout.
Broad balance/performance studies and025 documentation closeout are not technical prerequisites
for hosting design. Sprint8 still owns complete scenario lifecycle and Maproom; the early bounded
host does not claim those product milestones. Exact host implementation scheduling follows the
probe. Model-backed dispatch requires its own durable pending-decision/off-turn I/O contracts.

### Local Maproom developer lane — MAP-00–17

**Status:** Stack and local-first direction accepted on 2026-10-16; delivery plan and standalone
Field Atlas operations preview recorded. The accepted design review refines MAP-02 to a minimal
theme/control foundation and splits MAP-03 into operational map, order workflow, and ledger/diary
fixtures. MAP-01 Angular workspace, MAP-02 foundation and MAP-03A/B/C operational map, order and
records fixtures are implemented in [src/Cna.Maproom](../../src/Cna.Maproom/README.md), with Field
Atlas components and Storybook. MAP-03C's searchable four-field ledger and War Diary show synthetic
own-side accepted examples only. MAP-04 outward OpenAPI schema, fixture and generated client are
implemented for the bounded local route; the connected MAP-10 workspace reads the initial
authorized fixture cut. Its later-phase read and order controls still fail closed.
The [MAP-05 trusted host protocol](../specs/maproom-trusted-host-protocol-v1.md)
now records private byte ownership, creation/action retry identity, bounded fenced pending
reconciliation, restore provenance, fixed direct-Core vectors and the failure matrix. The MAP-06
Core adapter supplies admitted creation, coherent side cuts, accepted evidence and verified
private transcript replay. MAP-07 retains a temporary single-fixture Orleans grain across grain
reactivation, with in-memory request dedupe, bounded System progression and in-process Core parity.
MAP-08 adds guarded loopback bootstrap, creation/seat grants and a side-safe initial view. MAP-09
privately binds outward requests to the active seat and retains process-lifetime retry identity;
there is no public submit or receipt route. The [approved fixed diary copy](../specs/maproom-lab-presentation-catalog-v2.md)
and [private paired tracker](../specs/maproom-audience-diary-source-v1.md) now follow committed
accepted steps, including a narrow suppressed-own-row Reaction binding, but the browser projector
still admits only state version 1 with an empty diary. In-process two-seat Reaction proof,
coherent successor projection and public submit/receipt remain gates for connected orders.
The synchronous memory path does not relax pending/fencing requirements for MAP-14/15 or prove
process durability.
The [implementation plan](../design/local-game-server-maproom-plan.md) owns slice dependencies
and acceptance checks; the [design system](../design/maproom-design-system-v0.md) owns visual rules.

Bring forward Angular scaffolding, tokens and representative workspace fixtures, browser/host
contracts and a temporary in-memory Rules9 test host. This explicitly labeled developer lane can
exercise admitted Development actions. It must stop at unsupported phases
and cannot claim persistence, complete scenario play or a passed MVP gate. Design work precedes
live screens so forms, map/list selection and order states share one baseline.

Durable production integration still requires020–021, one verified023 trace, accepted host/storage
contracts and real provider restart/failure evidence. Sprint8 retains complete scenario lifecycle,
save/resume and product hot-seat acceptance. MAP-17's temporary launcher does not close those gates.

## Product boundaries

### Working pre-alpha skeleton

The pre-alpha skeleton is complete when a developer can start Sandtable, load a small original
rules-laboratory theater, play one authentic movement/contact/combat loop through the authoritative
Umpire, inspect the resulting Chronicle, and replay to an identical state.

It is explicitly not yet a playable copy of the published scenario.

### First playable MVP

The first MVP is complete when two local players can finish the six-turn Land-only
`Graziani's Offensive` scenario using every rule required by that mode, save and resume, receive
legal-action guidance without hidden-state leakage, and reproduce the campaign from its seed and
event stream.

### Non-goals before MVP

- Detailed Air Game or detailed Logistics Game.
- Model-backed commanders, generated narrative, multiplayer, matchmaking, or cloud saves.
- The 111-turn campaign or later scenario groups.
- Copied original map/counter art or rules prose.
- A reusable engine for unrelated board games.
- Silent balance fixes or speculative interpretations of ambiguous rules.

## Governing requirements

| ID | Requirement |
|----|-------------|
| FID-001 | Adjudication follows the adopted original rule, errata, or recorded ruling. |
| FID-002 | Unsupported mechanics fail explicitly and cannot produce an authoritative event. |
| SRC-001 | Each normalized rule/table/scenario datum carries a stable source reference. |
| DET-001 | A seed plus accepted command stream reproduces the same events and state. |
| DET-002 | Clock, identifiers, and randomness are injectable and deterministic in tests. |
| FOW-001 | Legal actions and observations expose only information available to the acting side. |
| EVT-001 | Authoritative changes occur only through versioned commands and emitted events. |
| REL-001 | Snapshots are replay checkpoints; Chronicle events remain the authoritative history. |
| UX-001 | Automation removes bookkeeping without removing an original decision point. |
| IPR-001 | Copyrighted scans and original artwork remain outside Git unless permission is recorded. |

## Delivery graph

```text
Source baseline and rulings
           |
           v
Replayable Umpire spine
           |
           v
Rules-laboratory content -----> Content/rights gate
           |                           |
           v                           |
World + side-safe actions               |
           |                           |
           v                           |
Mandatory turn preamble                |
           |                           v
           v                  Scenario data ingestion
Movement/Breakdown/Reaction boundary   |
           |                           |
           v                           |
Combat/Contact continual-cycle loop <--+
           |
           v
Working pre-alpha skeleton
           |\
           | +----> Select representative Command intent
           |             |
           |             v
           |       No-model intent prototype
           |             |
           v             v
Remaining Land systems + deterministic minimal Maproom
           |
           v
Six-turn playable MVP
           |
           v
Optional parser evidence gate
```

## Current delivery status

| Capability area | Contract evidence | Executable today | Next gate |
| --- | --- | --- | --- |
| Foundations | Versioned provenance, content, world, commands/events, deterministic RNG, replay, observation, and action contracts | Implemented and activated for the admitted Rules9 synthetic profile | Extend compatibility, replay, and fog tests with each admitted mechanic |
| Mandatory preamble | Current runtime contracts through Reserve Designation | Implemented and publicly exercised for the admitted no-obligation profile | Add only scenario-required positive obligation families |
| Movement, Reaction, Breakdown | Versioned native stage ledger (V58); native Reaction (V59/V60) and bounded Breakdown | Both acting sides at Stages 1–3 have bounded Movement/Reaction/Breakdown paths | Later-turn Reaction proof, Turn 2 acceptance, broader admitted mechanics |
| Combat and continual cycle | Bounded native round contracts, separate original P01 evidence lineage | Selected real HTTP owner rounds across all three stages; #658 covers both roles of Stages 2/3 | Broaden legal-branch coverage, retain original P01 certification gates and complete remaining Runner evidence |
| Working pre-alpha skeleton | Acceptance boundary defined | Synthetic Turn 1 through Turn 2 first-side Movement completion, not six-turn engine RC | Continue successor Breakdown and later turns; prove later-turn Reaction and remaining release/fidelity gates |
| Six-turn scenario and remaining Land rules | Initial source-surface inventory merged in PR #254; exact exercised-rule/data reconciliation remains open | No complete six-turn scenario implementation | Measure and freeze source/content scope, then split implementation-sized tasks |
| Campaign lifecycle and Maproom | Angular workspace, Field Atlas library/Storybook, MAP-04–08 initial host contracts and private MAP-09/diary tracker | Temporary Rules9 grain and initial authorized connected read; synthetic fixture workflow remains separate | Two-seat successor/diary projection, public submit/receipt and MAP-11 order flow; product acceptance additionally requires durable save/resume, hot-seat isolation and complete scenario path |
| Exercise Harness | Evidence contracts and historical Rules9 profiles established | Single Exercise, serial Maneuver, paired comparisons; bounded Combat adoption 022–023 | Complete remaining Runner evidence independently of HTTP |
| Load harness | Standalone development tool outside solution | In-process/HTTP, SQLite/Postgres, checkpoint and full legal-choice policy, optional state verification | Fix Reaction gap and extend supported engine horizon before claiming six-turn load completion |

The roadmap deliberately distinguishes foundation maturity from playable breadth. The bounded
synthetic HTTP checkpoint is not first playable MVP: real content, Reaction, Turn 2 onward,
remaining Land rules, victory, content-pack separation, Maproom and product lifecycle remain open.
Historical sprint demonstrations below describe the evidence at their original checkpoint, not
independent present-day limits.

### Sprint status summary

| Sprint | Delivery status | Exit boundary / next gate |
| --- | --- | --- |
| 0 — Source and fidelity baseline | Complete | Preserve the approved source hierarchy, rights posture, and recorded rulings |
| 1 — Replayable Umpire spine | Complete for the admitted synthetic path | Extend versioned authority, event, replay, and deterministic-random contracts with each mechanic |
| 2 — Rules laboratory and legal-action boundary | Complete for the admitted synthetic path | Keep outward actions observation-derived and revalidate exact membership at submission |
| 3 — Mandatory turn preamble | Complete for admitted synthetic no-obligation path through Turn 2 prelude | Positive scenario obligations and later-turn acceptance remain open |
| 4 — Movement, Breakdown, and Reaction boundary | Bounded Movement/Breakdown across Stages 1–3; native Reaction gap open | Resolve #655 and validate later-turn ledger continuation; broader mechanics remain extensions |
| 5 — Combat and continual-cycle loop | Bounded native real HTTP rounds at Stages 1–3 and complete synthetic Turn 1 checkpoint; original P01 certification remains separate | Broaden branch evidence, finish later-turn progression and remaining Runner/RC gates |
| 6 — Scenario Group One content | Partial source-backed setup and internal authority, no playable source campaign | Finish source/rights/rulings and content-pack separation |
| 7 — Remaining required Land systems | Partial bounded mechanics; supply and victory rulings open | Implement measured scenario surface with authority/replay/fog gates |
| 8 — Minimal Maproom and campaign lifecycle | Development-only Maproom fixtures, temporary Rules9 host and initial connected read are active; product milestone remains open | Prove successor views, public orders and local two-seat flow, then durable save/resume, hot-seat privacy and complete no-model scenario lifecycle |

Sprint numbers describe dependency order, not equal effort or a project-completion percentage.

## Sprint 0: Source and fidelity baseline

**Goal:** Decide what Sandtable is implementing and how conflicting sources are resolved.

**Deliverables:**

- Source-material spike and classified source index.
- Proposed authority order and `cna-1979.1` identifier.
- Pre-alpha/MVP boundary and sprint roadmap.
- Rights and missing-source gates.

**Acceptance criteria:**

- [x] The first scenario target is supported by primary source evidence.
- [x] Rules, errata, community aids, and the current redesign are not conflated.
- [x] No copyrighted source asset is committed.
- [x] Project owner approves the source baseline, first scenario, and asset posture.

**Verification:** Documentation review and link check.

## Sprint 1: Replayable Umpire spine

**Goal:** Establish an authentic phase hierarchy and an authoritative campaign history that can be
reconstructed exactly without skipping unimplemented mechanics.

**Status:** Replayable foundation and the admitted mandatory preamble through Reserve Designation
are delivered; Movement rules/content/world prerequisites are also merged.
Campaign creation, Initiative, the admitted empty convoy checkpoints, Operation Stage 1 Initiative
Declaration, Weather Determination, the four admitted empty stage-entry obligations, canonical event
serialization, replay, Reserve Designation completion, and internal non-contact Movement
adjudication are authoritative. Public Movement membership and completion remain the next mandatory
unimplemented mechanic.

### Task 1.1 - Ruleset provenance contracts

Define `RulesetManifest`, `RuleReference`, `Ruling`, and stable Land phase/segment identifiers.

**Acceptance criteria:**

- [x] A ruleset hash changes when authoritative normalized data or adopted rulings change.
- [x] Every sequence position is serializable, versioned, and source-cited.
- [x] No contract contains copied rules prose.

**Likely scope:** `src/Cna.Core/Rules`, `tests/Cna.Core.Tests/Rules` (medium).

### Task 1.2 - Campaign commands, events, and snapshots

Define the smallest campaign state with game turn, operation stage, active side, phase, state
version, seed, and ruleset hash. Implement campaign creation and typed advancement rejection
through the first unsupported mandatory mechanic.

**Acceptance criteria:**

- [x] State cannot mutate without an accepted command and event.
- [x] Illegal phase transitions return a typed rejection without changing state.
- [x] Snapshot serialization preserves every authoritative field.

**Likely scope:** `src/Cna.Core/Campaigns`, `tests/Cna.Core.Tests/Campaigns` (medium).

### Task 1.3 - Deterministic replay harness

Rebuild campaign state from events and make every ambient dependency explicit when a rule first
requires it.

**Acceptance criteria:**

- [x] Replaying an event stream produces byte-equivalent canonical state.
- [x] The same seed and commands produce the same event sequence.
- [x] Campaign creation records the declared seed deterministically; no clock or generated
  identifier exists in accepted history.
- [x] Initiative Determination consumes the first versioned random stream and proves different
  seeds affect only its declared random outcomes.

**Verification:** Focused Core tests, full solution build, and full test suite.

### Sprint 1 demonstration

Create a campaign from either recognized synthetic setup, display canonical creation and
Initiative events as Chronicle input, replay them to identical canonical state, and prove the
original Initiative slice stops at Naval Convoy. The contested fixture derives published Initiative Ratings, rolls
Axis then Commonwealth through the versioned SHA-256 counter stream, records complete tie rerolls,
and retains exact source provenance. The predetermined fixture consumes no draw.

The executable Core tests distinguish authoritative adjudication from catalog inspection. Generic
sequence advancement and legacy contract-v1 history cannot cross Initiative Determination;
`ResolveInitiative` is the sole accepted command at that checkpoint and its event is recomputed
during projection. Legal Actions v1 adds only mechanic-specific successors; a human-facing
Chronicle display belongs to the later Maproom slice.

Implementation and acceptance evidence are tracked in the
[Initiative Determination specification](../specs/initiative-determination.md) and
[technical design](../history/foundation-capabilities.md "archived: docs/design/initiative-determination.md").

## Cross-cutting developer instrumentation: Exercise Harness v1

**Capability:** `EXERCISE-001`

**Status:** Task 016 implementation and repository gates are complete, including the
single-Exercise, serial-unpaired Task 014, controller-matrix Task 014J, and optional serial-paired
Task 015 paths to first-side Movement. Final delivery status is established by the required
fresh-context review recorded in PR evidence

**Goal:** Run a freshly created bounded rules-laboratory campaign through the authoritative legal
action path, retain deterministic trusted evidence, and prove both event-history reconstruction and
fresh-session re-adjudication before using multi-run evidence for regression or controller
comparison.

**Acceptance boundary:** The first Exercise still stops successfully at the Operation Stage 1
Organization checkpoint. Separate checked Exercises preserve the Reserve boundary and traverse
Reserve Designation to Movement; a two-setup serial Maneuver proves the 12-step Movement-terminal
path for both admitted setups, and a six-child controller matrix proves `act-first`/`act-last`
crossed with Reserve `none`/`one`/`all`. The runnable single-Exercise and serial-Maneuver
CLIs include
fail-closed transactional artifacts, explicit build/run identity, stable failure categories, and
validated aggregate reports. The optional paired fixture runs isolated baseline and candidate arms
sequentially from equal declared inputs and initial random streams. Its report is descriptive and
makes no causal, statistical-significance, gameplay-balance, recommendation, or
synchronized-post-divergence claim. Task 016 re-runs every checked CLI example, strict readback,
the full repository gate, and an independent review. Trusted bundles are not side-safe output, and
this capability does not imply full victory play, model controllers, parallel/distributed
execution, balance conclusions, or production campaign activation.

The contract, research decisions, implementation tasks, and acceptance evidence are in
the [Exercise Harness v1 specification](../specs/exercise-harness-v1.md) and
[technical design](../design/exercise-harness-v1.md).

Tasks 014, 014J, 015, and the Task 016 repository-close implementation are instrumentation work, not
additional gameplay. The Harness v1 implementation boundary is complete; final delivery requires
the independent-review gate recorded in PR evidence. Any side-safe export, model controller,
persistence index, or parallel/distributed scheduler requires separate authorization and does not
block the authoritative gameplay dependency graph. The implemented engine work retains the
[Operation-Stage Entry research](../history/foundation-capabilities.md "archived: docs/research/operation-stage-entry-spike.md"),
[specification](../specs/operation-stage-entry-v1.md), and
[technical design](../history/foundation-capabilities.md "archived: docs/design/operation-stage-entry-v1.md"), followed by the implemented
[Reserve Designation package](../history/foundation-capabilities.md "archived: docs/design/reserve-designation-v1.md"). Public observation-derived
non-contact Movement and completion to Breakdown Determination are implemented in `MOV-TASK-008`;
checked Harness adoption is merged in `MOV-TASK-009`, and `MOV-TASK-010` closeout is merged in PR
#79.

## Cross-cutting future player interaction: Player Intent Composer v1

**Capability:** `INTENT-001`

**Status:** Product direction and delivery plan independently reviewed; implementation not
authorized and not part of the current sprint

**Goal:** Let a player express bounded, combinatorial Command intent through contextual suggested
approaches, short language, map/list interaction, or structured fields that all edit one visible
private typed draft. Deterministic validation may surface at most two automatic clarification
questions. The player confirms intent before deterministic Staff planning and separately confirms a
current legal order before Umpire adjudication.

This track attaches to demonstrated gameplay decisions rather than preceding them:

1. **After the Sprint 5 skeleton:** select one representative multi-field decision and classify each
   field as Command intent, Staff planning choice, or Umpire rule. Resolve starter source/precedence
   and the future plan-to-Legal-Action binding before production contracts.
2. **Between Sprint 5 and Sprint 8:** run an isolated no-model rules-lab prototype with synthetic
   Staff-plan fixtures. Prove starters are understood as non-exhaustive, the typed interpretation is
   correctable, every task works through deterministic controls, and local hot-seat transitions
   isolate outgoing strategic data.
3. **During Sprint 8:** integrate one deterministic vertical slice through authorized observation,
   intent opportunity, private draft, validation, Staff plan, final review, and current legal-action
   revalidation. The first playable MVP cannot depend on a model.
4. **After the deterministic MVP path works:** build the retained corpus and deterministic baseline,
   then evaluate Needle behind the replaceable parser adapter. Parser adoption or production rollout
   requires the separate evidence gate below and must not block rules, campaign, or Maproom delivery.

The reviewed [research](../history/engine-release-and-executor.md "archived: docs/research/player-intent-input-and-needle-feasibility.md"),
[specification](../specs/player-intent-composer-v1.md), and
[technical delivery plan](../history/maproom-and-product.md "archived: docs/design/player-intent-composer-v1.md") govern this future track. Its
private drafts and parser are not Core authority, autonomous commander `DecisionProposal` values, or
an alternate Intelligence submission path.

## Sprint 2: Rules laboratory and legal-action boundary

**Goal:** Load an original, license-safe test theater and expose only legal, side-safe actions.

Content Pack v1 is governed by the
[research packet](../history/foundation-capabilities.md "archived: docs/research/content-pack-v1-spike.md"),
[specification](../specs/content-pack-v1.md), and
[technical design](../history/foundation-capabilities.md "archived: docs/design/content-pack-v1.md"). The owner-approved Content Pack v1, original rules
laboratory, campaign admission, side-safe observation boundary, and Legal Actions v1 are delivered.
Sprint 2 is complete for the current synthetic path; later mechanics must extend the same boundaries
rather than create alternate player or Intelligence mutation seams.

### Task 2.1 - Versioned content schemas

Define schemas for hexes/hexsides, terrain, sides, formations, combat elements, placements, and
scenario metadata. Each record carries provenance or is marked as a synthetic test fixture.

**Acceptance criteria:**

- [x] Invalid coordinates, references, duplicate IDs, and impossible placements fail at load time.
- [x] Canonical serialization produces a stable content hash.
- [x] Schema evolution is versioned independently from scenario content.

### Task 2.2 - Rules-laboratory fixture

Create a small original hex theater containing only the terrain and units needed to exercise the
first vertical slice. It must be visibly labeled nonhistorical and not presented as a CNA scenario.

**Acceptance criteria:**

- [x] The fixture uses original placeholder names and visuals.
- [x] It loads through the same path intended for published-scenario data.
- [x] No test depends on original map or counter artwork.

### Task 2.3 - Content admission and initial campaign world

Bind the exact content ID/hash and selected scenario to a versioned campaign world and project its
initial entity positions through authoritative creation history.

**Status:** Implemented; independent implementation review passed.

**Acceptance criteria:**

- Missing or mismatched historical content rejects before campaign creation and replay never
  resolves a mutable “latest” catalog entry.
- Creation records exact ruleset/content identities and replay recreates byte-identical initial
  world state using the matching historical executable and content bytes.

Requirements, contract migration, implementation checkpoints, and acceptance evidence are defined
in the [Campaign World v1 specification](../specs/campaign-world-v1.md) and
[technical design](../history/foundation-capabilities.md "archived: docs/design/campaign-world-v1.md").

### Task 2.4 - Side-safe observation projection

Project the authoritative content/world for one acting side without mutating state.

**Status:** Implemented; independent implementation review passed.

**Acceptance criteria:**

- Hidden opposing details never appear in an observation.
- Full Content Pack/world values never appear in a player or Intelligence DTO.
- Equal state and side produce byte-equivalent observations.

Requirements, privacy decisions, executable checkpoints, and deferrals are defined in the
[Campaign Observation v1 specification](../specs/campaign-observation-v1.md) and
[technical design](../history/foundation-capabilities.md "archived: docs/design/campaign-observation-v1.md"). Future opposing-contact work is separated
in the [reconnaissance/contact research](../history/foundation-capabilities.md "archived: docs/research/recon-contact-knowledge-spike.md").

### Task 2.5 - Legal-action generation and enforcement

Generate typed current system and side actions, derive side candidates from the side-safe
observation boundary, and enforce optimistic concurrency and exact-audience membership. The first
non-empty side set reaches Operation Stage 1 Initiative Declaration through explicit
no-obligation resolutions for both mandatory Naval Convoy checkpoints and stops at Weather.

**Status:** Implemented; verification and independent implementation review passed.

**Acceptance criteria:**

- Hidden opposing details never appear in a candidate action.
- Every accepted outward player or Intelligence action submission was present in that exact
  audience's current legal-action set; raw player-command decision is not a public adapter seam.
- The initiative holder receives a non-empty first-or-last choice whose complete set is unchanged
  by valid opponent-only authority mutations.
- Stale actions are rejected by state version.
- Querying legal actions does not mutate state or consume randomness.

**Verification:** Schema validation tests, fog-of-war negative tests, full repository gate.

The source boundary, synthetic no-obligation ruling, and explicit deferrals are defined in the
[turn-preamble action research](../history/foundation-capabilities.md "archived: docs/research/turn-preamble-action-boundary-spike.md"). The corrected
behavioral contract is in the [Legal Actions v1 specification](../specs/legal-actions-v1.md).

### Sprint 2 demonstration

Load the rules laboratory, inspect one side's redacted state, and select an action from the legal
set while the opposing hidden state remains absent from logs and responses.

The current checkpoint loads, validates, hashes, resolves, and round-trips the complete synthetic
rules laboratory, projects the implemented side-safe observation, exposes the current exact-audience
action set, and accepts the holder's first-or-last choice without exposing opposing authority. The
Sprint 2 demonstration is executable in Core tests; a human-facing Maproom remains future work.

## Sprint 3: Mandatory turn preamble

**Goal:** Advance from Naval Convoy to the first player-execution phase without skipping a
mandatory rule or deleting the initiative holder's choices.

**Status:** Complete for the admitted synthetic Operation Stage 1 no-obligation path through
Reserve Designation. Positive convoy/Organization/fleet cases and later-stage declarations remain
explicit Sprint 7/scenario-driven work before any content that exercises them is admitted.

### Task 3.1 - Turn-preamble source and contract spike

Determine the smallest source-faithful Naval Convoy, Initiative Declaration, and Weather
Determination capability exercised by the rules laboratory. Define commands, events, normalized
tables, required content/world facts, and explicit unsupported cases before implementation.

The `ACTION-001` research resolved the opening sequence and first side-choice boundary. Weather's
table/random contract is now implemented. General convoy obligations and every-stage Initiative
Declaration coverage remain deferred requirements before a future checkpoint or scenario may
depend on them; they do not reopen the completed admitted synthetic path.

**Status:** Decision package approved 2026-08-19; Weather implementation complete.

The [Operation-Stage Preamble spike](../history/foundation-capabilities.md "archived: docs/research/operation-stage-preamble-spike.md") found that the
earlier stage-entry wording compressed mandatory source boundaries. Weather has immediate
fuel/water, well, and grounded-aircraft consequences; Organization permits player-selected segment
order; Fleet Assignment and Reserve Designation are side decisions. The implemented
[Weather Determination v1 specification](../specs/weather-determination-v1.md) and
[technical design](../history/foundation-capabilities.md "archived: docs/design/weather-determination-v1.md") established the Task 3.3-3.5 split
below. The project owner approved `TURN-DEC-001` through `TURN-DEC-006` on 2026-08-19, activating
the replacement tasks. The decision also covers
pair-keyed `(GameTurn, OperationStage)` history and explicit rejection of the source chart's omitted
Game Turn 111 rather than silent extrapolation.

### Task 3.2 - Naval Convoy and Initiative Declaration

Complete the required Naval Convoy decision/resolution beyond `ACTION-001`'s admitted synthetic
no-obligation case and support the initiative holder's separate first-or-last declaration for every
reachable Operation Stage. No generic sequence command may bypass either mechanic.

**Dependency status:** Deferred and non-blocking for Task 3.3. `ACTION-001` already supplies the two
exact admitted synthetic Weather checkpoints, including the resolved opening convoy cases and
retained Operation Stage 1 initiative order required by `WEATHER-001`. General convoy obligations
and every-stage declaration coverage resume before any later-stage checkpoint depends on them;
they were not prerequisites to Weather v1 or the exact admitted empty Operation Stage 1 path.

### Task 3.3 - Weather Determination v1 (implemented)

Implement `WEATHER-001`: resolve the source-cited Weather procedure through the versioned random
stream, publish the exact public Weather value, and stop at the same Operation Stage's Organization
barrier. Do not complete Organization, Fleet, Reserve, or Movement.

**Status:** Implemented and verified 2026-08-19. Exact repository-gate evidence is recorded in the
Weather specification.

### Task 3.4 - Organization and stage entry (implemented explicit-empty slice)

`STAGE-ENTRY-001` resolves the exactly admitted empty Organization, Naval Convoy Arrival, Fleet
Assignment, and Fleet Repair obligations through four mechanic-specific legal actions and four
distinct authoritative event types. It stops at the first-acting side's Reserve Designation
decision; the authoritative `ActiveSide` remains unset and the side audience is derived from the
recorded Operation Stage order. Positive obligations remain unsupported and cannot use this path.

**Status:** Implemented and verified 2026-08-24. The retained source/ruling decisions, governing
specification, technical design, task ledger, review reconciliation, and acceptance evidence define
the exact delivered boundary.

### Task 3.5 - Reserve Designation (implemented)

Implement `RESERVE-001`: let the first-acting side designate and complete its reserves through the
legal-action boundary. Stop at Movement; do not begin Movement as part of Reserve completion.

The implemented interaction generates one current legal candidate per eligible own element, accepts
zero or more incremental Reserve I designations, and requires an explicit completion action. Each
designation remains at the Reserve position; completion advances once to Movement. Reserve Release,
Reserve II production, movement restrictions, and Movement behavior remain separate capabilities.

**Delivery status:** Complete. Ruleset/world/snapshot/observation/action contracts, finite Reserve
and Movement validation, designation/completion events, replay, v2 Exercise/Maneuver identities,
checked standalone/two-setup 12-step evidence, the final repository gate, and independent
implementation review are implemented through `RES-TASK-016`.

**Acceptance criteria:**

- Every accepted transition is produced by a mechanic-specific command/event and replays exactly.
- Unsupported Naval Convoy, Weather, Organization, Fleet, or Reserve cases stop with typed
  rejection and zero events.
- Initiative holder, first-acting side, and second-acting side remain separate authoritative facts.
- A side-safe legal-action query exposes only the decisions available at the current preamble step.
- The campaign reaches a movement-capable player phase only after all required preamble mechanics
  are complete.

**Verification:** Source/table boundary tests, forged-history negatives, deterministic replay, and
checked Exercise/Maneuver runs through the ordinary legal-action path, and the full repository gate.

The implemented boundary is documented in the
[research packet](../history/foundation-capabilities.md "archived: docs/research/reserve-designation-spike.md"),
[specification](../specs/reserve-designation-v1.md), and
[technical design](../history/foundation-capabilities.md "archived: docs/design/reserve-designation-v1.md").

### Sprint 3 demonstration

Continue the synthetic campaign from Naval Convoy, make the available preamble decisions, resolve
Weather, Organization/stage-entry obligations, and Reserve in their separately gated capabilities,
then stop at Movement with a replay-identical Chronicle. Task 3.3 independently stops at
Organization; the implemented Task 3.4 explicit-empty checkpoint independently stops at Reserve;
Task 3.5 reaches Movement. Sprint 4 subsequently completed the certified synthetic path through
Movement, ZOC/Reaction and Breakdown to first-side Combat entry, with public Runner and transcript
evidence. Sprint 5 remains active; later source-required preamble obligations remain scenario work.

## Sprint 4: Movement, Breakdown, and Reaction boundary

**Goal:** Complete replayable Movement plus its immediate Breakdown and enemy-ZOC/Reaction
boundaries without inventing the later Movement-Segment-start Contact or Close-Assault-result
Engaged state.

Sprint 4 is complete for the certified synthetic profile. Its first bounded package has an approved source inventory,
exact command/event/state contracts, and task-sized implementation plan in the Movement Foundation
[research](../history/foundation-capabilities.md "archived: docs/research/movement-foundation-spike.md"),
[specification](../specs/movement-foundation-v1.md), and
[technical design](../history/foundation-capabilities.md "archived: docs/design/movement-foundation-v1.md"). The project owner approved the
apparent-presence visibility ruling, exact CP representation, non-contact boundary, Breakdown
terminal, and task graph on 2026-08-25. The source/ruling lock, exact amount/table foundation, and
Content Pack mobility and replay-complete internal world/representation work in `MOV-TASK-001`
through `MOV-TASK-004` are complete. The owner approved sequential-d6 coordinates,
continuity-now, and the Table 21.38 Sandstorm BP basis on 2026-08-29. `MOV-TASK-004B` implements
the exact BP/cohort/world seam and has passed its repository and independent-review gates.
`MOV-TASK-005` implements side-safe own operational state, apparent opposing presence, and strict
canonical readback. `MOV-TASK-006` freezes the dormant move/completion, action-ID, cost, derivation,
and strict action/submission/receipt readback contracts without making Movement public or
executable. `MOV-TASK-007` implements internal adjudication, canonical events, atomic projection,
and deterministic replay. `MOV-TASK-008` atomically publishes observation-derived move and
completion membership, exact submission mapping, canonical completion to Breakdown Determination,
fog equivalence, and zero/one/many-move replay; `MOV-TASK-009` checked evidence is merged in PR #78,
and `MOV-TASK-010` synchronization/review is merged in PR #79. The next authority package is the
approved ZOC/Reaction [specification](../specs/zoc-reaction-v1.md) and
[technical design](../design/zoc-reaction-v1.md); checkpoints `ZOR-TASK-002A`-`006C` are
implemented; `007A` adds bounded Runner adoption and `007B` completes strict evidence/review.

The approved delivery sequence adds a necessary fog-safety gate before the original task list:

1. lock the digital apparent-presence/ZOC visibility ruling and initial map representation
   (**complete**);
2. normalize exact CP, mobility, terrain, edge, and stacking contracts (**complete**);
3. implement approved minimum Breakdown continuity and replay-complete observation contracts
   (**Tasks 004B and 005 complete**);
4. freeze dormant typed Movement candidates, exact costs, identity, pure derivation, and strict
   action/submission/receipt readback (**Task 006 complete; public membership remains empty**);
5. implement and atomically publish repeatable non-contact Movement plus explicit completion to
   Breakdown Determination (**Tasks 007-008**); and
6. use the existing Reserve `none`/`one`/`all` matrix for checked Movement evidence.

Enemy-ZOC entry, Reaction, Contact, Engaged, break-off, Breakdown adjudication, and Combat remain
later Sprint 4/5 slices rather than hidden additions to the first Movement resolver.

### Sprint 4 delivery checkpoints

| Checkpoint | Tasks | Repository boundary | Review/merge gate |
| --- | --- | --- | --- |
| 4A — Movement authority foundation | `MOV-TASK-001`-`004` | Exact rules/content/world contracts exist; no public Movement action | Complete and merged in PR #29 |
| 4A.5 — Breakdown continuity | `BREAKDOWN-001`, `MOV-TASK-004B` | Approved sequential d6, continuity-now, and Table 21.38 Sandstorm BP basis; Rules/Content/World migration implemented | Complete; repository gate and two fresh-context review instances passed |
| 4B — Side-safe outward contract | `MOV-TASK-005` | Own mobility/ledger and apparent opposing presence plus own BP/cohort risk project without hidden leakage | Complete; repository and independent-review gates passed |
| 4C — Atomic non-contact Movement vertical | `MOV-TASK-006`-`008` | Dormant contracts, internal adjudication, and atomic public move/completion publication through Breakdown Determination are complete | Complete; focused/full gates and independent implementation review passed |
| 4D — Checked evidence and closeout | `MOV-TASK-009`-`010` | Reserve policy matrix executes supported Movement to Breakdown with strict readback and synchronized evidence | Complete; Task 009 merged in PR #78 and Task 010 in PR #79 |
| 4E — ZOC/Reaction interruption | accepted `CONTACT-001` and approved `ZOR-TASK-002A`-`007B` plan | Adjacency-triggered phasing Movement opens an opponent decision, exact Reaction/decline resolves, and Movement resumes deterministically | `ZOR-TASK-002A`-`006C` implement and activate the Core Rules/Content/Campaign/Observation/action/replay vertical; `007A` checked Runner adoption is implemented; `007B` verification and independent review are complete; Contact/Engaged remain Sprint 5 |

Owner accepted `BRK-DEC-004`–`007` after [BRK-RSH-002](../history/foundation-capabilities.md "archived: docs/research/breakdown-adjudication-spike.md").
[BRK-TASK-001](../specs/breakdown-adjudication-v1.md) freezes exact contracts, finite continuations
and fixture migration. [Task 002 dormant outcomes](../history/foundation-capabilities.md "archived: docs/research/breakdown-outcome-rules.md") are implemented
with a passing full gate and independent review Ready. [Task 003 campaign contracts and certified Truck fixture](../history/foundation-capabilities.md "archived: docs/research/breakdown-campaign-contracts.md")
are implemented. [Task 004 move accounting/replay](../history/foundation-capabilities.md "archived: docs/research/breakdown-move-accounting.md") is implemented. [Task 005 stop/check authority](../history/foundation-capabilities.md "archived: docs/research/breakdown-stop-adjudication.md") is implemented. Task 006 activates certified public authority; [Task 007](../history/foundation-capabilities.md "archived: docs/research/breakdown-runner-closeout.md") implements checked successors and strict evidence, with [review 5](../history/foundation-capabilities.md "archived: docs/reviews/brk-followup-review-5.md") accepting the AC-009 transcript follow-up and completing bounded Tasks 006–007.
Certified unladen Trucks and battalion combat limits defer public positive ZOC and motorized-infantry
losses. Historical artifacts stay intact; 13 Reaction children have bounded successors and two
positive-ZOC children remain deferred. No runtime identity changed in this freeze.

### Retained contract execution checkpoint

The following notes and lane table record the pre-runtime contract checkpoint. The [current
checkpoint](#current-checkpoint-and-next-gates) and [current delivery status](#current-delivery-status)
supersede their then-next statements.

[D2c.1](../specs/combat-inherited-successors-v1.md) freezes20 inherited successor declarations
and isolated first opening:4 traces/8 cuts,216 mutations/32 raw rejects/88 boundary checks.
[D2c.2a](../specs/combat-opening-preamble-v1.md) now reaches Weather entry from validated
Created11:6traces/30cuts,1050event and3348state mutations. [D2c.2b Weather](../specs/combat-weather-v1.md)
now reaches Organization entry with34traces/68cuts. [D2c.2c stage entry](../specs/combat-stage-entry-v1.md)
reaches Reserve entry with12traces/60cuts. [D2c.2d Reserve designation/completion](../specs/combat-reserve-designation-v1.md)
composes actual first opening for both acting sides and empty/I selection.
[Movement preparation](../history/combat-delivery.md "archived: docs/design/combat-inherited-movement-preparation.md") maps legacy fields and
provenance requirements. [D2c.3a inherited Movement](../specs/combat-inherited-movement-v1.md)
now supplies real ordinary Move4 history through CP14/DP4 for both sides.
[D2c.3b route lifecycle](../specs/combat-inherited-movement-lifecycle-v1.md) now derives owner stop2,
System empty-cohort stop-resolved2 and owner Movement-completion3/end proof:8 traces/24 events,
including distance2/3 exclusions from actual final locations. It stops at Breakdown Determination;
[D2c.3c Breakdown completion](../specs/combat-inherited-breakdown-completion-v1.md) now adds one
System event to reach actual Combat entry. [D2c.3d actual-entry selection](../specs/combat-inherited-selection-v1.md)
admits that moved state and closes zero-candidate selection in two System events.
[D2c.3e no-attack traversal](../specs/combat-inherited-no-attack-v1.md) adds six System structural
completions to same-slot Reserve Release;
[D2c.3f Reaction trigger](../specs/combat-inherited-reaction-trigger-v1.md) replays one actual Move4
prefix for each owner, freezes one eligible opposing opportunity and enters Reaction. Participant
lifecycle continues through [D2c.3g](../specs/combat-inherited-reaction-lifecycle-v1.md): one reactor
move, explicit completion, required empty-stop resolution and no-eligible closure resume phasing.
[D2c.3n direct Reaction closure](../specs/combat-inherited-reaction-closure-v1.md) instead adds owner
decline and distinct System unavailable/timeout exits from each exact trigger, closing the sole
unresolved opportunity and resuming phasing without material effects.
[D2c.3o active Reaction fallback](../specs/combat-inherited-reaction-active-fallback-v1.md) instead
starts from each exact post-first-move state, closes active authority into a reason-specific
`reactor-stop-closed`, resolves that mandatory empty stop, and then resumes exact phasing.
[D2c.3p active Reaction second move](../specs/combat-inherited-reaction-second-move-v1.md) instead
advances the same active participant from rear to supply at cumulative CP2→4, retaining route
identity, active opportunity, and the suspended phasing continuation.
[D2c.3q Reaction movement completion](../specs/combat-inherited-reaction-movement-completion-v1.md)
then completes that exact participant, resolves its mandatory empty stop, closes the exhausted
window, and resumes the suspended phasing route at authority18.
[D2c.3h Reserve cycle entry](../specs/combat-inherited-reserve-cycle-v1.md) instead retains actual
Reserve I through an idle first cycle to same-slot Release; [D2c.3i inherited Reserve Release](../specs/combat-inherited-reserve-release-v1.md)
records owner release-I, completion, material progress, and the pending ordinal-2 Movement
exception. [D2c.3j armed continuation](../specs/combat-inherited-armed-continuation-v1.md) proves
one exact ammunition10 next-cycle candidate per owner and pins full-result support without emitting
authority. Guarded repeat, positive released-Reserve Movement/expiry, broader Reaction and vehicle
families remained open at that child boundary; later children and D2c.4 close selected composition.

[D2c.3k guarded cycle control](../specs/combat-inherited-cycle-control-v1.md) now composes those exact
proofs with inherited Release state. Four System-open/owner-close traces prove repeat into ordinal-2
Movement or finish into same-slot Truck Convoy for both owners, with deterministic deadline,
clock-loss, controller-unavailable and overflow handling. Positive ordinal-2 released-Reserve
Movement/exception expiry and D2c.4 were still follow-ons at that child boundary; broader Reaction
and vehicle families remain extensions.

[D2c.3l released-I Movement](../specs/combat-inherited-reserve-movement-v1.md) consumes each exact
repeat terminal and records one Clear move from assault to own rear at CP0→2 under ceiling10 while
retaining armed resources and the pending exception.

[D2c.3m released-I Movement completion](../specs/combat-inherited-reserve-movement-completion-v1.md)
replays those exact terminals through deliberate stop, empty resolution and accepted completion at
authority31. Its ordinal-2 proof covers current World locations, and unchanged D2b.2 expiry binds
the released member's exception to the actual completion receipt.

[D2c.3n direct Reaction closure](../specs/combat-inherited-reaction-closure-v1.md) replays both exact
3f terminals through six one-event forks: reacting-owner decline plus System unavailable/timeout.
All close the sole unresolved opportunity and restore the exact suspended phasing route with
unchanged World/RNG/progress; Core does not own timeout scheduling.

[D2c.3o active Reaction fallback](../specs/combat-inherited-reaction-active-fallback-v1.md) replays
both exact 3g post-first-move states through four two-event forks. System unavailable/timeout closes
the active opportunity into a reason-specific mandatory stop; System resolution then restores exact
phasing with unchanged World/RNG/progress.

[D2c.3p active Reaction second move](../specs/combat-inherited-reaction-second-move-v1.md) replays
those same two fork states through one owner-authored event each. Participant moves rear→supply at
CP2→4 while original route identity and active opportunity remain open for later completion.

[D2c.3q Reaction movement completion](../specs/combat-inherited-reaction-movement-completion-v1.md)
replays both exact3p terminals through owner completion, System empty-stop resolution and System
no-eligible closure. Supply/CP4 World and the three-location reactor track remain exact while the
original suspended phasing route resumes.

[D2c.4 authority composition](../specs/combat-authority-composition-v1.md) integrates 28 selected
creation-rooted traces, full World/Snapshot/history/obligation projections, capacity and exact
CON-002–004 versions. Its Task004 handoff closes parent003 and leaves Task004/checkpoint B open.

[Review9](../history/combat-delivery.md "archived: docs/reviews/combat-progress-review-9.md") returned Ready with non-blocking follow-ups at
`a96d2a1`; its sole P3 status correction is applied. [Review10](../history/combat-delivery.md "archived: docs/reviews/combat-progress-review-10.md") assessed subsequent D2b.2/D2c.1 progress:
Ready with non-blocking follow-ups. Both findings are corrected. Review11 of mergedPR95–98
returned Ready with no findings at its11of11 checkpoint. Owner then authorized review12: Ready
for Reserve/opening and Movement preparation at `01ded95`, plus offline-link maintenance at
`0e815b2`, with no actionable findings. Owner then authorized a separate review chat for3a at
`d76ac3f`: review13 Ready, no actionable findings. At that checkpoint,3b/3c/3d/3e had author checks
only. Review14 then assessed3d/3e at `db75340` and
returned Not ready:3e lacked a history-rooted command boundary and review summaries omitted3e. Both
accepted findings are corrected after that review with author evidence only. Budget14of14 is
exhausted; review14 is not a Ready verdict for3d/3e. [Review15](../history/combat-delivery.md "archived: docs/reviews/combat-inherited-reserve-release-review-15.md") later assessed3i as Ready with one
non-blocking retained-coverage finding, corrected before `719ea0d`; the explicitly extended15of15
sequence is now exhausted. Unreviewed intervening children retain author verification only.
The
[D2b.2 cycle control](../specs/combat-cycle-control-v1.md) has author evidence:19 cases/64 traces,164
cuts,1748 mutations and700 raw rejects. D2c authenticates actual ordinal-2 Movement completion,
exception expiry, active Reaction fallback, and active participant second movement through explicit
completion/closure. [D2c.4 authority composition](../specs/combat-authority-composition-v1.md)
supplies full World/Snapshot composition and exact Task004 handoff, closing parent003 while
checkpoint B remains open for Task004.

Movement, bounded ZOC/Reaction, and Breakdown are complete within their certified runtime profiles.
Combat inherited contract work through `003D2c.3q` includes creation-rooted ordinary Movement, stop and
Breakdown completion, empty Combat traversal, one Reaction participant episode, retained Reserve-I
cycle entry, inherited Reserve Release, armed-continuation admission, guarded repeat/finish, and one
released-I ordinal-2 move plus accepted completion/exception expiry, with direct Reaction decline
and active System fallback through mandatory stop resolution, plus one retained-route second
participant step and its explicit completion/closure. This is executable
contract evidence, not Combat runtime. D2c.4 composes 28 selected traces, reconciles CON-002–004
and closes parent003. Multiple-opportunity Reaction, vehicle families, Task004, and checkpoint B
remain open. Completed
research below remains evidence; it is not an instruction to restart those investigations.

| Lane | Current priority and boundary |
| --- | --- |
| Combat critical path | Historical dependency order: dormant authority through015 →016–019 →020–021 → Runner022–024 →025. Bounded 020–023 and later HTTP rounds landed; full publication/closeout evidence remains open. |
| Product critical path | Sprint5 authentic loop → measured six-turn scenario inventory → source/content and remaining Land/victory work → durable save/resume → minimal Maproom/hot-seat privacy → two complete deterministic playthroughs. |
| Orleans feasibility / `HOST-RSH-001` | Research/probe complete; atomic commit-batch and derived-checkpoint proposal awaits owner acceptance. Production work waits for public Core activation, one verified Runner trace, and an approved storage contract. |
| Completed foundations | Movement/ZOC/Breakdown and Combat research remain regression/source evidence. Reopen only for a concrete failure, new source evidence, or approved capability expansion. |

Complete Maproom product acceptance and model-backed dispatch retain their roadmap triggers.
The bounded MAP developer lane above brings forward visual design and temporary rules-lab
integration; starting a development silo does not establish campaign persistence or reliable dispatch.

Movement Tasks 005-010 are complete. The owner approved the bounded Rules/Content/World BP
continuity lane as Task 004B before Task 005 and subsequently approved the ZOC/Reaction governing
package. Its dependency-ordered Core implementation is complete through `ZOR-TASK-006C`.

The [Sprint 4-5 research-gate audit](../history/foundation-capabilities.md "archived: docs/research/sprint-4-5-research-gates.md") opens three bounded
packets without authorizing their implementations:

| Research gate | Status | Decision/implementation dependency |
| --- | --- | --- |
| `BREAKDOWN-001` | Approved and completed in `MOV-TASK-004B` | Exact BP, synthetic Truck cohort, Sandstorm-attributed world continuity, identity migration, and review are closed; Task 005 projects the approved owner subset |
| `CONTACT-001` | Decision-complete; all five rulings accepted in PR #71; ZOC/Reaction spec/design approved after PR #80 merged | Core implementation is activated through `ZOR-TASK-006C`; `007A` Runner adoption is implemented; `007B` verification and independent review are complete; Contact/Engaged remain Sprint 5 |
| `COMBAT-CYCLE-001` | Source inventory, TASK-001/002 and parent003 CON-002–004 authority freeze complete; D2c.4 reconciles 28 creation-rooted traces and supplies exact Task004 handoff | Task004 freezes CON-005/006 and expands all 72 ACs before checkpoint B and dormant runtime |

### Task 4.1 - Capability Points and the initial cohesion ledger

**Status:** Foundation partially implemented. Exact amounts/tables and initial replayable
expenditure/Cohesion state are complete in `MOV-TASK-002` and `MOV-TASK-004`; accepted Movement
ledger mutation and authority-side over-CPA rejection are complete in `MOV-TASK-007`; public
Movement membership and completion to Breakdown Determination are complete in `MOV-TASK-008`.
Approved BP
continuity is implemented and independently reviewed in `MOV-TASK-004B`; Task 005 freezes outward
observation and Task 006 freezes dormant action contracts.

Implement source-cited exact Capability Point expenditure and the replay-complete Operation-Stage
cohesion ledger for the approved at-or-below-CPA Movement Foundation boundary. Every move whose
resulting cumulative expenditure would exceed base CPA remains unavailable and rejects with zero
events; over-CPA Disorganization conversion and end-stage reorganization remain later Sprint 4
capabilities after their source contract and Breakdown adjudication are designed.

**Acceptance criteria:**

- CP cost and the unchanged initial Cohesion value can be explained from emitted ledger entries.
- Rejected expenditure emits no authoritative event.
- Replaying the ledger recreates the same remaining capability and cohesion.
- Integral or fractional over-CPA expenditure, Disorganization conversion, and reorganization
  reject or remain unavailable rather than entering the first Movement resolver implicitly.

### Task 4.2 - Terrain, stacking, and zones of control

**Status:** Normalized supported terrain/edge/stacking tables are implemented in `MOV-TASK-002`.
Dormant candidate contracts (`MOV-TASK-006`), internal command/event/adjudication/replay
(`MOV-TASK-007`), public legal-action membership/completion (`MOV-TASK-008`), and checked Harness
adoption (`MOV-TASK-009`) are complete, and Task 010 closeout is merged. Enemy-ZOC behavior is
outside Movement Foundation v1 and proceeds only through the approved ZOC/Reaction task sequence.

Implement only the terrain and unit categories present in the rules laboratory, using normalized
tables rather than resolver constants.

**Acceptance criteria:**

- Terrain and hexside costs are table-driven and source-cited.
- Stacking and ZOC violations are rejected before movement.
- Adding an unsupported terrain/unit category fails explicitly.

### Task 4.3 - ZOC and Reaction interruption

**Status:** Decision-complete research exists and all five owner rulings are accepted in PR #71.
The [ZOC/Reaction specification](../specs/zoc-reaction-v1.md) and
[technical design](../design/zoc-reaction-v1.md) are approved; `ZOR-TASK-002A`-`006C` implement and
activate Ruleset 8, Land sequence 3, Content 5, World 5, CampaignCreated 9, Snapshot 10,
`ElementMoved` 2, Observation 6/policy/history, topology-local action/readback/mapping, exact
Reaction participant/closure authority, current replay, and the user-space manifest/transcript
boundary. `007A` Runner adoption is implemented; `007B` verification and independent review are complete.

Allow enemy-ZOC entry to end the mover, open a persisted non-phasing Reaction window, accept
side-safe Reaction or deterministic decline, and resume the phasing Movement position. Use the
accepted research task graph in the
[ZOC/Reaction ruling lock](../history/foundation-capabilities.md "archived: docs/research/contact-reaction-zoc-source-ruling-lock.md") as its source
input. The approved dependency-ordered `ZOR-TASK-002A`-`007B` plan does not authorize collapsing
those slices or bypassing their individual proof gates.

**Acceptance criteria:**

- A triggering move commits before any opponent choice; no authoritative turn waits on external I/O.
- Every Reaction/decline increments state and regenerates exact-side candidates without leaking
  hidden eligibility.
- Reaction reuses approved CP/BP accounting and resumes phasing Movement deterministically.

V1 owns the deterministic Core system-close action and its exact unavailable/timeout reason, but no
clock or scheduler. OrleansHost/DecisionWorker pending-decision activation, deadlines, and automatic
submission remain a separately approved hosting/dispatch task; callers may already submit the
current system action without holding an Umpire transition open.

**Verification:** Table-driven deterministic tests for legal, illegal, boundary, and replay cases.

### Task 4.4 - Contact/Engaged and continual-cycle handoff

**Status:** Moved to the Sprint 5 Combat-cycle package. Immediate enemy-ZOC entry creates neither
relationship: Contact is derived from enemy-ZOC presence at the beginning of a Movement Segment,
while Engaged is a Close Assault result. Neither is a field in the current non-contact Movement
resolver.

### Sprint 4 demonstration

The Movement Foundation demonstration moves supported non-contact elements, spends exact
capability, replays the resulting world/ledger, and stops honestly at unsupported Breakdown. The
complete Sprint 4 demonstration additionally enters enemy ZOC, resolves the resulting Reaction
window and Breakdown through approved packages, resumes the phasing side, and stops before the
later Movement-Segment-start Contact and Close-Assault-result Engaged handling while showing the
resulting state and Chronicle explanation.

## Sprint 5: Combat and continual-cycle loop

**Goal:** Resolve a representative combat through Reserve Release, then explicitly repeat or finish
the Movement/Breakdown/Combat/Reserve Release cycle.

**Status:** Contract checkpoint B is complete; Combat gameplay remains dormant. Initial H Core
codec/replay gate and dormant Tasks009–015 are accepted in merged PR136. Task015 custody completed
three fresh independent reviews on2026-09-20; [acceptance evidence](../../.planning/combat-task008-delivery/task015-evidence.md)
retains exact checks and limits. Task016 relationship/round closure is accepted at `d480556` after full2,331/Boundary81, clean build/format, three Ready reviews and exact-candidate CI; [closure evidence](../../.planning/combat-task008-delivery/task016-evidence.md) records scope. Task017A1 isolated base validation is accepted at `77ef166` after full2,337/Boundary81, clean build/format, three Ready reviews and exact CI; [A1 evidence](../../.planning/combat-task008-delivery/task017a1-evidence.md) records44base hashes and explicit exclusions. Native isolated Release lifecycle017A2 is accepted at `a4b4f63` after full2,347/Boundary81, clean build/format, three Ready reviews (third full rebuild) and exact CI; [A2 evidence](../../.planning/combat-task008-delivery/task017a2-evidence.md) records44isolated traces/132event hashes/176state cuts/two terminal literals. Task017B native settled-empty adapter is accepted at `3c9aad3` after full2,354/Boundary81, clean build/format, three Ready reviews (third full rebuild) and exact CI; [B evidence](../../.planning/combat-task008-delivery/task017b-evidence.md) records32 native source contexts preserving settled World through Release opening/completion. Task017C now implements first positive release-I from actual held-I history. Parent017 remains open for later-II/consumed campaign lineage. HOST-PUB-001 publication evidence remains open. D2c.4 contract evidence covers28creation-rooted
traces; this is not a claim all28later runtime traces are implemented. The
[combined plan](../design/combat-cycle-implementation-plan.md) owns exact current dependencies;
the [source inventory](../history/scenario-data-and-rulings.md "archived: docs/research/combat-cycle-source-inventory.md") retains research lineage.
The paragraphs below describe those historical inputs and review scopes, not new approval gates.

`CMB-RSH-001` is complete in the
[Combat rules and result surface spike](../history/combat-delivery.md "archived: docs/research/combat-rules-result-surface-spike.md").
`CMB-RSH-002` [static Content](../history/combat-delivery.md "archived: docs/research/combat-content-static-schema-spike.md") and `CMB-RSH-003`
[mutable state](../history/combat-delivery.md "archived: docs/research/combat-mutable-state-spike.md"), plus `CMB-RSH-004`
[RNG/goldens](../history/combat-delivery.md "archived: docs/research/combat-rng-golden-spike.md"), are decision-ready; their recommendations
do not freeze production contracts. `CYCLE-RSH-001` identity/history research is complete.
`RESREL-RSH-001` [release eligibility/history](../history/combat-delivery.md "archived: docs/research/reserve-release-history-spike.md") is
decision-ready. [Independent review 2](../history/combat-delivery.md "archived: docs/reviews/combat-reserve-research-review-2.md") is Ready for
owner decisions. `CMB-DES-001` [identity design](../design/combat-opportunity-identity-v1.md) is
complete for review, using merged research as design inputs without blanket approval of pending
rulings. It separates unit history from target-hex use, voluntary adjacency from Contact, and
internal authority from outward references. `CMB-DES-002`
[sealed protocol](../design/combat-sealed-decision-protocol-v1.md) is complete for review: two private
slots share one base, incomplete voluntary rounds cancel without invented choices, and prepared or
committed rounds recover without controllers. `CMB-DES-003`
[Combat-step transitions](../design/combat-step-transitions-v1.md) is complete for review: explicit
selection/decline, six ordered step closures, exact prepared-round advance and cancellation/settlement
handoffs. `CMB-DES-004` [cost/resolution ordering](../design/combat-cost-resolution-order-v1.md)
is complete for review: atomic commitment/costs, role-ordered results and simultaneous-stage
extension boundaries. `CMB-DES-005` [settlement/disclosure](../design/combat-settlement-disclosure-v1.md)
defines losses, retreat/refusal, custody/escape, deterministic fallback and side projections.
[CYCLE-DES-001 composition](../design/continual-cycle-reserve-composition-v1.md) now defines cycle
identity, release windows, repeat/finish, carried obligations and Exercise/Maneuver proof boundaries.
The [policy register](../design/combat-cycle-policy-reconciliation.md) now consolidates eight owner
choices; the [combined contract/implementation plan](../design/combat-cycle-implementation-plan.md)
defines 25 staged tasks and evidence requirements. [Review4](../history/combat-delivery.md "archived: docs/reviews/combat-cycle-plan-review-4.md")
assessed cycle/combined planning at9f683d1: Not ready with one ordinary break-off handoff gap.
Author correction assigns source/contract/movement/witness coverage to TASK-001/003/018/019; no
independent reassessment is claimed. Owner accepted POL-001–008 and the corrected plan at a10a588
on2026-09-06. [TASK-001 source evidence](../research/combat-source-freeze-v1.md) is complete in
`635d95a`: 357 defined loss values preserved and three missing defender +2 cells assigned10% by
accepted `CMB-SRC-RUL-001`. Research supports the amendment; historical intent remains unproved.
Calendar/break-off findings constrain subsequent contracts and future maturity execution remains
explicitly gated. [TASK-002 Content7 contract](../specs/combat-content-v7.md) is frozen in `c465a0f`,
with canonical bytes/hash,70 rejection vectors and eight initial custody/escape geometry probes.
[Checkpoint A author check](../history/combat-delivery.md "archived: docs/reviews/combat-checkpoint-a-author-check.md") is recorded at `4303004`;
[TASK-003A Setup/initial-ledger contract](../specs/combat-creation-ledger-v1.md) is frozen at `23c3fff`
with63 rejection vectors. Parent003 is split into bounded A–D slices;003B durable World/settlement
contracts are complete as a contract slice. [Review5](../history/combat-delivery.md "archived: docs/reviews/combat-progress-review-5.md") covers
progress through003B: Ready with non-blocking follow-ups, status correction applied.
[003C1 rules inputs/timing](../specs/combat-rules-inputs-v1.md) is complete;
[review6](../history/combat-delivery.md "archived: docs/reviews/combat-inputs-review-6.md") returned Ready, no actionable findings.
[003D1 sequence/cycle contracts](../specs/combat-cycle-sequence-v1.md) are complete;
[review7](../history/combat-delivery.md "archived: docs/reviews/combat-sequence-review-7.md") returned Ready, no actionable findings.
[003C2 Rules10/creation envelopes](../specs/combat-authority-envelope-v1.md) are complete for the creation
cut. [003C3a selection/step control](../specs/combat-selection-steps-v1.md) is complete with author checks;
[003C3b sealed round/commitment](../specs/combat-sealed-round-v1.md) is complete as a bounded
private authority fragment with author checks. Subsequent bounded contract packets reach Reaction
completion after second movement through `003D2c.3q`; D2c.4 integrates the selected authority and
closes parent003D2c/003. The combined plan's current status table is authoritative for that detailed
chain. Task004, checkpoint B, and all production implementation remain gated.
Actual RBA movement and broader combat categories remain outside the selected fixture.
[Independent design review 2](../history/combat-delivery.md "archived: docs/reviews/combat-design-review-2.md") returned Ready for
DES-001/DES-002/DES-003 with no actionable findings; it does not cover subsequent DES-004/005 or
approve production. [Independent design review 3](../history/combat-delivery.md "archived: docs/reviews/combat-settlement-review-3.md")
returned Ready for DES-004/DES-005, with no actionable findings; it does not cover subsequent
CYCLE-DES-001. Review4 exhausted its then-authorized4-of-4 budget. User subsequently authorized
three more passes; review7 brings cumulative use to7of7, exhausting the current independent-review
budget at that checkpoint. Owner later authorized review8 for003C2; it returned Ready with no
actionable findings (report retained locally). Owner then authorized [review9](../history/combat-delivery.md "archived: docs/reviews/combat-progress-review-9.md")
for the full unmerged checkpoint throughD2b.1: Ready with non-blocking follow-ups; its sole status
finding is corrected. [Review10](../history/combat-delivery.md "archived: docs/reviews/combat-progress-review-10.md") returned Ready with
non-blocking follow-ups for D2b.2/D2c.1; both findings are corrected. Owner then authorized review11
acrossPR95–98 throughD2c.2a: Ready, no findings. Owner subsequently authorized review12 for
Reserve/opening plus Movement preparation at `01ded95` and maintenance at `0e815b2`: Ready,
no findings. Its independent checks included Reserve and two direct predecessor oracles; it was
not a full historical-oracle rerun. Owner then authorized review13 in a separate chat for3a at
`d76ac3f`: Ready, no actionable findings, three relevant oracles plus independent source/plan and
public-boundary probes. At that checkpoint, budget13of13 was exhausted and3b/3c/3d/3e had author
verification only.
Owner then authorized review14 for3d/3e at `db75340`; it returned Not ready on the3e command authority
boundary and incomplete review accounting. Both accepted findings are corrected after review with
author verification only. Owner later authorized [review15](../history/combat-delivery.md "archived: docs/reviews/combat-inherited-reserve-release-review-15.md") for3i; it returned Ready with a
non-blocking retained-coverage finding corrected before `719ea0d`. The15of15 sequence is exhausted;
another review requires explicit owner authorization. Remaining contract gates stay open.
Later contracts and implementation must settle every reachable loss, capture/custody, retreat,
ammunition, and Cohesion obligation before claiming the repeating skeleton is complete.

The bounded designs specify Contact-derived opportunity identity, trusted-Umpire sealed choices,
resolution and settlement ordering, and Reserve Release repeat/finish authority. The combined plan
implements the accepted policy direction through staged tasks; task completion does not itself
register production schema versions. Initial contract checkpoint B is complete; later bounded
contracts/native consumers and authentic full-cycle/public evidence retain separate open gates.
Bounded simulator evidence ends at Truck Convoy entry with future obligations retained; full
repeating-skeleton acceptance must still account for every required continuation dependency.

**Planning acceptance gate:** every reachable random result for an admitted table coordinate is
implemented or the campaign rejects before mutation under an approved bounded rule; legality never
depends on a favorable future seed.

### Sprint 5 demonstration and pre-alpha checkpoint

Complete movement, contact, combat, loss application, and reserve release in the rules laboratory;
restart from the seed/event log and obtain the same result. This is the working pre-alpha skeleton.

At this checkpoint, execute Player Intent Composer Phase 0: select the representative multi-field
decision, classify its Command/Staff/Umpire ownership, and revalidate the intent plan against the
proven action vocabulary. This is a planning gate, not permission to delay or couple Sprint 5 to UI
or model work.

## Post-skeleton milestones toward the first playable MVP

The post-skeleton route defines complete release outcomes. The
[first-release audit](../research/2026-10-05-first-release-audit.md#dependency-ordered-release-work)
organizes them into dependency packets with acceptance, verification and qualified effort ranges.
The first gate measures the actual six-turn surface; each later packet must then be decomposed
into bounded implementation tasks with owners, source inputs, compatibility impact and focused
tests before coding begins. Source/rights and packaging research may begin independently; that
preparation does not complete the scenario inventory or activate gameplay.

| Gate | Required output | Exit evidence | Blocks |
| --- | --- | --- | --- |
| `MVP-GATE-01` scenario-surface freeze | Exact six-turn sequence positions, decisions, rules/tables, map/content records, setup, arrivals, supply/repair, termination, victory, source/rights status, and known rulings | Requirement-to-source matrix; unsupported-item count is explicit; implementation task graph and size review accepted | Scenario content and remaining Land implementation |
| `MVP-GATE-02` content admission | Versioned `Graziani's Offensive` content with stable IDs/hash and no dangling references; copyrighted assets excluded or permitted | Canonical readback, reference validation, independent setup cross-check, provenance/rights audit, historical compatibility | Scenario execution |
| `MVP-GATE-03` six-turn authority | Every mechanic and victory rule reachable in the admitted scenario executes through Umpire commands/events with deterministic fallback and explicit unsupported rejection | Focused branch tests, replay cuts, all reachable table coordinates, obligation/conservation checks, no silent approximation | Campaign lifecycle and UI completion |
| `MVP-GATE-04` durable local lifecycle | Create, checkpoint, stop, resume, and recover without holding authoritative turns over remote/model I/O; new admission can be disabled without losing recovery | Process-restart recovery, atomic publication/failure tests, schema/version readback, operational diagnostics and documented recovery procedure | Playtest release |
| `MVP-GATE-05` Maproom/hot-seat path | Two local seats can inspect side-safe state, compose/confirm a legal action without a model, submit it, hand off privately, and inspect Chronicle explanations | End-to-end accessibility path, stale-action rejection, storage/DOM/log privacy negatives, offline/no-model run | Complete MVP playthrough |
| `MVP-GATE-06` playable MVP | Two complete six-turn games from clean setup, including save/resume, finish with correct victory and reproduce from seed/events | Independent setup/result cross-check, identical replay, fog/privacy gate, zero reachable unsupported mechanics, retained test/build/content hashes | MVP declaration |
| `MVP-GATE-07` local release delivery | Approved distribution/rights/license posture, supported platform/runtime/browser matrix, versioned local package and launch/recovery instructions | CI-built package with exact hashes and notices; fresh-machine create/play/save/quit/resume smoke; documented save location, backup, historical compatibility and known limitations | First distributed playable release |

Rollback before a public release means disabling new campaign admission while preserving read/replay
and recovery for already-admitted versions. Any migration that changes historical bytes, source
identity, or authoritative meaning requires a separate contract and recovery plan; it cannot be
hidden inside a milestone implementation.

### Sprint 6 - Scenario Group One content

- Establish the approved local/external content-pack workflow.
- Normalize and independently verify the required map topology, terrain, order of battle, initial
  placements, supplies, trucks, arrivals, and victory data.
- Load `Graziani's Offensive` with no dangling references and a reproducible content hash.
- Cross-check setup against original sources, September errata, and the VASSAL/community aids.

### Sprint 7 - Remaining required Land systems

- Any initiative, convoy, or weather cases not exercised by the pre-alpha rules laboratory.
- Organization/reorganization, reserve, breakdown/repair, patrol, and construction cases exercised
  by the first scenario.
- Published abstract Air/Logistics behavior required for Land-only play, with known uncertainty
  labeled and covered by adopted rulings.
- Scenario termination and all published victory levels.

This sprint should be split after the scenario's exercised-rule inventory is measured; it is not a
commitment to force every subsystem into one oversized change.

### Sprint 8 - Minimal Maproom and campaign lifecycle

The early [MAP developer slices](../design/local-game-server-maproom-plan.md) establish the client,
design system and bounded local integration. They are inputs to this sprint, not evidence that its
complete-scenario and persistence requirements have passed.

- Start or resume the first scenario through the authoritative host.
- Render an original schematic map, selectable formations, legal actions, phase status, and
  Chronicle explanations.
- For one representative strategic decision, provide contextual non-exhaustive suggested
  approaches, a custom language path, direct map/list/form editing, and one synchronized private
  typed intent draft.
- Use deterministic validation and at most two automatically surfaced clarification questions;
  keep every task complete through structured controls when no parser exists.
- Keep intent confirmation, deterministic Staff-plan review, and final current legal-action
  submission as distinct state-bound steps. Do not invent a plan/batch authority shape inside
  Maproom; integrate only after the governing Legal Actions extension is approved.
- Support local hot-seat play, save/checkpoint, restart, and deterministic replay.
- Treat every local seat handoff as a privacy boundary: invalidate prior-seat work and isolate
  drafts, utterances, parser/worker state, late responses, DOM/live-region content, and browser
  storage before the incoming seat can interact.
- Instrument or record decision cadence, consecutive interaction bursts, pauses, and routine versus
  meaningful player choices needed by `WEB-PACE-EVAL-001`; this evidence is product research, not
  authority inside the game.
- Keep model-backed Intelligence disabled; a deterministic scripted policy may be added only after
  the legal-action surface and fallback behavior are complete. Needle is not required for Sprint 8
  or the first playable MVP.

### MVP fidelity gate

- Every rule exercised by the six-turn scenario is implemented, cited, and tested.
- Known ambiguities have adopted rulings; unsupported mechanics are zero.
- Setup and victory outputs have been independently cross-checked.
- Two local players can complete all six turns through Maproom.
- Every decision, including the representative intent-composer slice, remains completable without a
  model; the next hot-seat player cannot recover the prior player's private composition state.
- Save/resume and seed/event replay reproduce the same campaign.
- Fog-of-war and hidden choices pass negative disclosure tests.
- Rights-sensitive assets have documented permission or original replacements.

### Post-MVP optional parser evidence gate (`INTENT-PARSER-EVAL-001`)

This gate does not block the six-turn deterministic MVP. It blocks adding Needle or another parser
to production Maproom after the no-model composer is complete.

- Retain a consent-safe, versioned corpus covering explicit, ambiguous, contradictory, unsupported,
  typo/speech-like, and adversarial orders for the representative schemas.
- Compare manual structured entry, contextual starters, deterministic aliases, base Needle, and a
  larger constrained model only when needed to diagnose a size-versus-interaction failure.
- Require the semantic, refusal, correction, privacy, accessibility, offline, latency, memory, and
  upgrade thresholds in the Player Intent Composer v1 specification.
- Pin provider/model/schema versions and prove unavailable or disabled parsing leaves the complete
  deterministic composer and campaign path unchanged.
- Produce a decision record that adopts, narrows, or rejects each deployment target. Failure keeps
  the hybrid composer and removes the parser from the release plan without changing authority.

### Post-MVP web-play pacing evidence gate (`WEB-PACE-EVAL-001`)

This gate does not block calling the local six-turn scenario playable. It blocks generalizing the
Campaign Cruise and Engagement Session hypothesis to longer scenarios or starting hosted timing,
delegation, and notification implementation without evidence.

- Record every human decision barrier in at least two complete six-turn playthroughs, including
  elapsed response rhythm, consecutive high-interaction bursts, safe decision boundaries, and
  decisions that players judge routine enough for optional deterministic Staff.
- Determine whether the scenario actually exercises Cruise-like gaps, Engagement-like bursts,
  human/Staff handoff, timeout/pause pressure, and fog-sensitive workflow metadata.
- If it does not, retain the evidence gap and add a bounded rules-laboratory rehearsal or a longer
  scenario study. Do not infer 111-turn campaign behavior from six turns merely because the MVP
  completed.
- Review proposed numeric Cruise deadlines, Engagement duration, invitation response window,
  reminder/grace sequence, quiet hours, and digest behavior with players before selecting defaults.
- Produce a decision record that accepts, revises, or rejects the pacing hypothesis and links its
  evidence. Only an accepted result may unblock `WEB-PACE-001` implementation planning.

## Risks and mitigations

| Risk | Impact | Mitigation |
|------|--------|------------|
| Rules contradictions and omissions | Incorrect authoritative behavior | Versioned ruling ledger, source precedence, golden cases |
| Full scenario data transcription dominates delivery | Delayed MVP and silent data errors | Prove schemas first, validate references, double-entry/cross-check critical data |
| Abstract-mode rules are untested | Scenario imbalance or dead ends | Preserve published behavior, label uncertainty, record only necessary rulings |
| Map/counter/rule-text rights are unclear | Distribution or rework risk | External source pack, original visuals, early rights decision |
| Premature generic architecture | Complexity without product value | Build for CNA; extract reuse only from demonstrated duplication |
| Large mutable campaign state | Replay and concurrency defects | Events as authority, snapshots as checkpoints, state-version validation |
| Hidden-state leakage | Invalid game and security failure | Side-specific observations, negative tests, no provider access to hidden state |
| UI arrives before rules stabilize | Polished but incorrect demo | Early MAP client uses labeled synthetic fixtures/current public actions and explicit unsupported stops; complete Maproom acceptance follows the combat skeleton and durable-host gates |
| Parser work starts before the interaction is proven | Provider-driven UI, rework, and MVP delay | No-model prototype after Sprint 5; deterministic MVP first; `INTENT-PARSER-EVAL-001` afterward |

## Decision checkpoints

1. **Before Sprint 1:** approve the source baseline, first scenario, and asset posture.
2. **After Sprint 2:** review schemas and legal-action/fog boundary before mechanics expand.
3. **Before Sprint 4:** verify the turn preamble reaches a legal player phase without a generic
   sequence bypass.
4. **After Sprint 5:** review the working skeleton and re-estimate scenario ingestion.
5. **After Sprint 5:** select the representative Player Intent Composer decision and approve its
   Command/Staff/Umpire classification before experimental contracts.
6. **Before Sprint 6:** approve the published content-pack and rights workflow.
7. **Before Sprint 8:** pass the no-model intent-composer interaction and hot-seat isolation gate;
   unresolved plan-to-Legal-Action binding blocks the real Staff slice, not deterministic Maproom.
8. **At MVP:** perform rules-fidelity, security, and code-quality reviews before calling it playable.
9. **After MVP, before parser integration:** execute `INTENT-PARSER-EVAL-001`; an insufficient result
   leaves the deterministic composer intact and blocks model/runtime adoption.
10. **After MVP, before hosted lifecycle work:** execute `WEB-PACE-EVAL-001`; insufficient coverage
   remains a recorded gap and cannot silently approve Cruise/Engagement timing for long campaigns.

## Traceability

The evidence and source classifications behind this roadmap are retained in the
[source-material spike](../history/scenario-data-and-rulings.md "archived: docs/research/cna-source-material-spike.md"). Each implementation sprint must
link its tests and adopted rulings back to the governing requirement IDs above. Content Pack v1
requirements and deferrals are traced in its
[specification](../specs/content-pack-v1.md) and
[technical design](../history/foundation-capabilities.md "archived: docs/design/content-pack-v1.md").
The accepted web-play decisions, independent-review reconciliation, and `WEB-017` through
`WEB-022` consequences are retained in the
[persona/web-play synthesis](../history/maproom-and-product.md "archived: docs/research/persona-models-and-web-play-synthesis.md") and
[web-play shape spike](../history/maproom-and-product.md "archived: docs/research/sandtable-web-play-shape-spike.md"). `WEB-PACE-EVAL-001` is the
roadmap evidence gate for `WEB-022`.
The reviewed Player Intent Composer direction, requirement/acceptance IDs, staged tasks, and parser
gates are retained in its [research](../history/engine-release-and-executor.md "archived: docs/research/player-intent-input-and-needle-feasibility.md"),
[specification](../specs/player-intent-composer-v1.md), and
[technical design](../history/maproom-and-product.md "archived: docs/design/player-intent-composer-v1.md"). `INTENT-PARSER-EVAL-001` maps to the
specification's parser-adoption thresholds and begins only after deterministic Maproom play.
The accepted `CONTACT-001` rulings are retained in the
[ZOC/Reaction ruling lock](../history/foundation-capabilities.md "archived: docs/research/contact-reaction-zoc-source-ruling-lock.md"). Their stable
`ZOR-REQ-*`, `ZOR-AC-*`, and dependency-ordered `ZOR-TASK-002A`-`007B` production plan is in the
[ZOC/Reaction specification](../specs/zoc-reaction-v1.md) and
[technical design](../design/zoc-reaction-v1.md); the package is implemented and verified through
`007B`. Next is the [Breakdown decision packet](../history/foundation-capabilities.md "archived: docs/research/breakdown-adjudication-spike.md") and
[governing specification](../specs/breakdown-adjudication-v1.md): decisions accepted and Task 001
contract freeze complete; Task 002 dormant outcome rules implemented with a passing full gate, independent review
Ready. Tasks 003–005 dormant campaign contracts, certified Truck fixture, shared move accounting/replay,
stop/check authority and exact RNG replay are implemented. [Task 006 public activation](../history/foundation-capabilities.md "archived: docs/research/breakdown-public-activation.md")
activates certified authority, privacy and strict readback through first-side Combat entry. [Task 007 closeout](../history/foundation-capabilities.md "archived: docs/research/breakdown-runner-closeout.md") records checked Runner migration and verification; [review 5](../history/foundation-capabilities.md "archived: docs/reviews/brk-followup-review-5.md") accepts AC-009 transcript evidence and completes bounded Tasks 006–007.


Task019E1 implements private native [actual positive entry](../specs/combat-positive-entry-v1.md)
through Position Determination with a supported candidate before selection, both exact owners.
N3 independent pass2 returned Ready with non-blocking follow-ups; all required CI passed at
final head `1fbc4ced8377155f327b4ab27b36bc1a88e7abbe`. [PR156](https://github.com/dills122/sandtable/pull/156)
merged at `e90eef556bde6bbde4fd6b3e17064ba613868ee6`. N4 integrated handoff passed fresh
set1/pass1 review at36df75b, Ready with non-blocking follow-ups accepted by author/coordinator;
publication completed in PR157. This does not close parent017–019;
C3a/Result2 consumption, later-II/consumed lineage, repeat and public activation remain open.


Task019F0 freezes the private [actual-selection executable contract](../specs/combat-actual-selection-v1.md)
for both actual opening owners: defender decline followed by Force Assignment without completion,
and seven no-attack Reserve Release fallbacks per owner. Replay requires a separately trusted
input ledger; event bytes do not authenticate production actors, clocks or stores.
[PR161](https://github.com/dills122/sandtable/pull/161) merged at
`2143e25a553bc927b0fe4bd504379df54828babb` after fresh independent Ready review and all
exact-head CI checks passed. Native consumption is next; actual round/result/repeat, later-II/
consumed lineage and public/full-cycle activation remain open. The separately reviewed
[pin-maintenance inventory](../research/combat-verification-pin-maintenance.md) records a
20-file repair closure; original pin/admission failures and historical unverified timeouts remain
limitations, not repaired or waived by this contract.


Task019F1 / REL-AUD-01 merged in [PR165](https://github.com/dills122/sandtable/pull/165)
at `2326df419e2f7e60e5c02e59164aa16797fa6d69`. Fresh independent review returned Ready;
PR checks and post-merge CI, CodeQL and documentation checks passed. Retained author gates
record 60 focused, 81 Boundary and 2,593 full-solution tests passing. Positive selection stops
at Force Assignment20 after defender decline19; seven fallback variants per owner reach
Reserve Release. This supersedes the earlier native-consumption-next status above.
At that historical checkpoint, REL-AUD-02 began with bounded research for actual Force Assignment
completion and first-round entry. The checkpoint below supersedes that rounds/results-next status;
predecessor pin failures remain recorded against their original evidence.


### Actual paid assault and post-assault continuation checkpoint

[PR177](https://github.com/dills122/sandtable/pull/177) merged native actual paid assault at
`4a6cc395acc6c2e3795cf1b01edca9c75b436816` after author self-review, fresh independent
review and passing CI. [PR178](https://github.com/dills122/sandtable/pull/178) then froze
[PAC01](../specs/combat-actual-post-assault-continuation-v1.md) at
`44cf98656350b29e2f1074f2a9a1b1e634234faa`, with eight retained traces, 40 control frames
and 32 events. Independent review and exact-head CI passed; post-merge main CI, CodeQL and
documentation checks also passed. The reference contract retains original Movement provenance,
independent input ledgers, resources and RNG while opening repeated Movement or Truck Convoy.

The private native PAC01 consumer reproduces all eight retained traces, 40 control frames and
32 events, including final source and proof bytes, through full native paid replay and four
independent input ledgers. It preserves original Movement provenance, resources and RNG, and
validates timing, recovery, grammar and dependency boundaries. This implementation adds no public
action or execution of the newly opened phase.

[PR179](https://github.com/dills122/sandtable/pull/179) merged the native continuation at
`6ed3846387fd787692971c9926a76663bf9368da` after independent review and exact-head CI.
All 2,843 expected test rows passed; post-merge main CI, CodeQL and documentation checks passed.

The [actual repeated-Movement reference contract](../specs/combat-actual-repeated-movement-v1.md)
now defines the next bounded join: replay authentic PAC01 repeat37 with five independent input
ledgers, then admit up to four safe ordinary moves through versions38–41. It carries current member
spending and new ordinal2 move progress while preserving original Movement provenance and RNG.
Contact breakoff and cumulative CP/DP costs apply without a renewed allowance. Destinations
adjacent to opposing combat representations remain unsupported because they require Reaction
discovery; exhausted enemy ammunition does not waive that boundary.

NRM01 now consumes this reference through a private native move-only engine/codec with full native
ancestor replay, five independent ledgers and byte parity. It includes previously deferred CS01
older-command retry tests for repeat/finish without changing that runtime. Native reference delivery
checks68 physical paths, retaining wire66 plus two separate own reference deliveries. Fresh
NRM01 merged in PR #181 with independent Ready review and exact-head CI2879/2879.
C02 now defines the private authentic completion lifecycle for20actual move cuts, preserving
old/current Movement proofs and requiring System resolution for positive tracks. Its final
author verifier, independent review and exact-head CI remain separately recorded gates;
C04 implements private native completion with fresh review/CI gates; later phases remain open.
The next gate is actual ordinal2 Breakdown Determination execution and remaining lineage.
C02 and C04 emit a new receipt-bound ordinal2 MovementEndProof while retaining the original
proof; they enter Breakdown without executing it, later Combat or Convoy. Existing isolated
Movement or synthetic earlier-history adapters do not establish those remaining paths.
Public Combat actions, Exercise/Runner adoption, remaining lineage and the skeleton closeout
remain open. These private milestones do not close the six-turn scenario, durable campaign
lifecycle, hot-seat UI or first-release gates.

### Authentic moved repeat follow-on (R01, October 15)

[PR #192](https://github.com/dills122/sandtable/pull/192) adds the private
[actual moved repeat Movement contract and native consumer](../specs/combat-actual-moved-repeat-movement-v1.md)
after the N3 cycle-control boundary merged in PR #190. It merged at `3a7b626` after independent review and exact SHA/attempt/process reconciliation
of all 3,391 passing hosted rows. Post-merge [main CI run 38783352632](https://github.com/dills122/sandtable/actions/runs/38783352632)
verified the same 3,391 rows at `3a7b626`, attempt 1. Genuine reference/native RED preceded
implementation; focused native evidence covers 71 cases, including 56 authentic paid/armed parents,
300 events and 356 reconstruction cuts. These focused checks do not replace the full hosted gate.

The bounded behavior is System ordinal2 publication followed by ordinary owner Movement with
cumulative costs, original history and exactly-once recovery. It does not supply the new lineage's
stop/System-resolution/owner-completion lifecycle or Breakdown join. Those successors precede later
Combat and public integration. Public Tasks020–021, Runner022–024 and full72 closeout025 remain open;
this milestone does not establish the six-turn scenario or first release candidate.

### Private moved repeat Movement completion (R02, October 15)

The separate [R02 contract and native implementation](../specs/combat-actual-moved-repeat-movement-completion-v1.md)
authenticate 10 independent ledgers from real R01 ancestry. R01 remains move-only. R02 closes
true-zero Movement with one owner event, or positive Movement with owner stop, empty System
resolution and owner completion, three events. It preserves both historical ordinal1 and
receipt-bound ordinal2 proofs and stops at Breakdown Determination entry. Breakdown execution
for this lineage remains a successor gate.

Local validation passed 325 rows in 20 fresh class processes: 300 exhaustive parity rows covering
788 events, 1,088 cuts and 1,520 prior retries, plus 25 focused/behavior rows. Independent implementation
review is complete at `07fac9f`; parser-only corrections revalidated the retained native evidence
from `a78a8c1`. [PR #194](https://github.com/dills122/sandtable/pull/194) merged at `121baa5`.
[Main CI run 38830848442](https://github.com/dills122/sandtable/actions/runs/38830848442), attempt 1,
verified all 3,716 rows across 26 execution processes on hosted Linux. Public Tasks020–021,
Runner022–024, full72 closeout025, the six-turn scenario and the first release candidate remain open.
