# Sandtable Technical Design

**Status:** Active architectural rationale; implemented and proposed sections are labeled below.
The [pre-alpha roadmap](docs/roadmap/pre-alpha-roadmap.md#current-delivery-status) is the canonical
current-delivery ledger. Task/checkpoint references here explain architecture and must not be read as
independent completion claims.

Sandtable uses an **authoritative simulation plane** plus a separate
**intelligence/services plane** connected through gRPC.

The shared backend remains **optional and non-authoritative**. The current gateway and Decision
Worker are scaffolds and do not yet execute live campaign decisions. When that integration is
implemented, a game must still run entirely through scripted policies when the backend—or the model
behind it—is unavailable.

The [optional code-review pilot](docs/runbooks/optional-code-review.md) is developer tooling
outside both planes. Its trusted, label-triggered workflow and tracked rules select PR changes
for additional scrutiny after a repository secret is configured. It has no gameplay integration
or merge authority.

Local test selection is also developer tooling: project/class/method filters and CI-compatible
Core chunks reuse existing tests and CI allocation without changing runtime boundaries. See
[local testing](docs/runbooks/local-testing.md). Selected local runs are not exhaustive CI proof.

`Cna.Core/Legality` holds the single-source legality tables (issue #726, slice L1) as data:
`OwnerDecisionTable` (one row per Host owner opening: stage names, opening kind, fixed element key,
accepted-step kind, draft builder and submit method), `CombatSelectionSlotTable` (no-attack
continuation and Repeat support per Combat Selection slot) and `SystemStepPositionTable` (the
position-keyed later-turn System steps with their typed address). No production code reads these
tables yet. `Cna.ArchitectureTests.OwnerDecisionTableParityTests` holds each Host copy of the same
facts equal to them, so adding an opening kind, slot or position in one place fails until the
table has the matching row; later slices make the Host copies projections of the tables.

The sequence executor in `Cna.Core/Exercises/Sequencing` derives the exercise's pending decision
from accepted history and the ordered catalog cursor, including native Reaction and later-turn
heads. `PendingFromCursor.DeriveKey` yields a typed occurrence/mechanic key.
`ExerciseSession.PendingCheckpoint` binds that key to its immediate retained predecessor;
Host adapters, observation, open-seat discovery and Core preamble/selection consumers read
this binding directly. The old `PendingDecision` projection remains only for compatibility tests
until its removal in the follow-on slice.
`QueryCheckpoint` and `ReconstructOne` select the same key; retained event/predecessor slots
supply payloads and must bind the selected history. An open native Reaction cut owns the
transition; its V44 trigger still replays the Movement payload, and a closed V60 resumes the
Movement key while replaying the retained closure. This changes no canonical event, snapshot,
or Host admission contract. `OccurrenceEventStore` now retains the preamble, boundary,
successor-turn, native Reaction, Stage 1 standalone tail and second-side payloads, and both role
payloads in Stages 2 and 3 with their exact predecessors in an immutable map, including associated World and in-memory runtime state where
needed. World lookup for a migrated Move selects only a later Reaction of the same occurrence;
shared turn dispatch addresses additionally carry the chronological turn and catalog position.
The successor-turn native Reaction overlay shares that chronological address with its trigger but
uses a distinct mechanic key. The trigger retains its own World; the closing event supplies the
resumed cut. Runner queries that cannot enumerate a valid successor opening return `UnsupportedOpening`
instead of a generic initial-snapshot fallback.
For both successor acting sides, Breakdown, Selection, Assault and Repeat entries include the turn and the accepted Reserve position.
`OccurrenceEventAddress.ForKey` selects the address for both retention and lookup.
The shared occurrence-ownership selector also supplies the Host system-command builders.
It resolves the exact current retained role even when its runtime is finished, and retains
the unfinished Repeat selection and constructor-owned legacy fallback only for null pending
bindings. Runtime successor proofs match the predecessor's owning key, without changing
command or receipt serialization. Legacy first-side storage and pending types remain separate
follow-on work.

A `DecisionCut` (`Cna.Core/Legality`, issue #726, slice L2) is the one legality predicate of a
decision at one head: its executable options are what is advertised, and `Admit` is the only way to
obtain the `AdmittedOption` a player-decision event factory takes, so a factory has no parameter
through which an unoffered choice can arrive. A source-legal option the engine does not implement
stays in the cut with `RuleNotImplemented` support and is neither advertised nor admitted. Native
Reaction is the first migrated kind: `CampaignNativeReactionDecisionCut` serves the query, the
submission and replay of the V59 move and V60 close, with unchanged action ids, option order and
event bytes.

## Proposed multi-server campaign hosting

The [architecture record](docs/design/durable-orleans-campaign-hosting.md) and
[phased plan](docs/work/plans/2026-10-24-orleans-hosting.md) describe durable campaign grains,
shared transactional storage, deadlines, migration and capacity gates. Issue #439 has since
implemented the storage and scheduling parts:

- The durable campaign journal moved off SQLite onto PostgreSQL + Marten: one event stream per
  campaign plus optimistic-concurrency documents, through `CampaignDurableAuthorityJournal`,
  `CampaignDurableAuthorityJournalStore` and `CampaignJournalWorkingSet`. The working set is a
  process-private, in-memory relational scratch copy for one unit of work; it is not a store, and
  each unit of work flushes to Postgres in one transaction. The SQLite file store remains a
  Development/test equivalence baseline and load-harness option, and is wired by the explicit
  Development-only [embedded local-play pilot](docs/work/2026-11-embedded-local-play-pilot.md).
  The [local play launcher](docs/work/embedded-local-play.md) uses that store and one HTTP origin
  for production Maproom assets and v2 owner requests. Seat setup runs under the save lock.
  PostgreSQL is the production journal backend.
  [Preview packaging](docs/work/technical-preview-bundles.md) bundles that same Host with
  a hot-seat-only Maproom build and the native SQLite library.
- Outside Development, Orleans clustering and reminders run against Postgres through AdoNet
  (PR #444), so the Host is no longer limited to a single dev machine for clustering. Development
  keeps localhost clustering.
- Round deadlines no longer use a cross-campaign sweep (`CampaignCombatTimeoutService` was retired
  in Phase C3a). Each campaign arms per-round-kind `CampaignRoundTimeoutGrain` timers, with a
  coarse Orleans reminder as a durability backstop. The embedded pilot instead uses in-memory
  reminders and reconstructs timer registrations from durable collecting rounds at silo startup.
- The [Phase D benchmark](docs/work/plans/2026-11-20-phase-d-capacity-latency-benchmark.md)
  records the supported budget: about 100 active campaigns per silo, histories under about 50
  accepted steps, Server GC, and a capped Postgres connection pool.

`Cna.Core` keeps no persistence dependency. Read the architecture record's remote-I/O policy gate
before changing how grains await storage.

## Project website

The repository root contains a dependency-free static project website under `site/`, with design
tokens in `site/tokens.css`. It explains the planned play loop, the authority boundary, current
implementation status, and the local developer workflow. The site is documentation and outreach:
it does not host a campaign, read authoritative state, call Intelligence, or stand in for the
future Maproom player interface.

`.github/workflows/pages.yml` packages only `site/` and deploys that artifact to the protected
`github-pages` environment after website changes land on `main` or a maintainer runs the workflow
manually. The workflow uses short-lived OIDC identity and the minimum Pages permissions; it does not
use a deploy branch, long-lived secret, or application build output.

Keeping this distinction explicit prevents a polished concept surface from becoming an accidental
contract. Any tactical map, Chronicle feed, or legal-action surface shown by the project website is
clearly labeled as a concept or current rules-laboratory example. Maproom must later consume typed,
side-safe application contracts and remain subordinate to the Umpire.

## Local simulation harness

`Cna.ExerciseRunner` is an in-process developer harness, separate from AppHost and Intelligence.
An Exercise creates a fresh opaque Core session, queries and submits legal actions, stops at its
manifest boundary, and checks reconstruction plus fresh-session re-adjudication. Maneuvers run an
ordered serial collection of Exercises; paired profiles compare two isolated controller runs.

Bundles retain normalized inputs, build/Git identity, seed ledger, accepted actions, canonical
history, checkpoints and proofs. They are trusted local authority artifacts, not side-safe player
exports. Manifest-last finalization and strict readback must succeed before the CLI claims success.
Deterministic fingerprints exclude timings and local paths. Compact, forensic and debug tiers add
increasing diagnostic detail without changing replay equality.

Paired evidence describes divergence and count/outcome deltas. It does not establish causality,
statistical significance, balance or synchronized trajectories after divergence. Baseline identity
fails closed on an unclean checkout; exploratory profiles record that limitation explicitly.

See the [runbook](docs/runbooks/exercise-runner.md),
[specification](docs/specs/exercise-harness-v1.md), and
[design](docs/design/exercise-harness-v1.md) for exact contracts and retained profiles. Public Rules9
profiles retain their first-side Combat-entry boundary; bounded Combat adoption (020–023) is
separate from that historical evidence and from the actual HTTP Host path.

The standalone [Cna.LoadHarness](tools/Cna.LoadHarness/README.md) exercises actual campaign
grains or the Development loopback HTTP surface with SQLite or Postgres. Its open-seat discovery
uses the current Pending occurrence without changing state; optional HTTP verification reads and
reconstructs the persisted history without grain activation or writes (#660). The current
synthetic checkpoint spans all three stages and the next-turn prelude. The in-process harness can stop at successor first-side Movement completion or at the start
of second-side Reserve after all first-side passes. A third stop verifies Stage 2 first-side Reserve after both sides finish and the five System preamble events follow the declaration. The later successor stages reuse the same Host builders and accepted-step kinds. Fleet Repair retains the stage order and settled World at the first Reserve position. The final successor Patrol pass can roll over when the scenario continues, carrying that World through the Turn 3 entry.
The Host admits Stage 1 after the second rollover when the retained V55 entries close the initial
third-stage second-side Assault and the successor terminal pass in sequence. Reserve requires
the settled World retained by the current preamble. Both acting sides reuse the successor keys
through all three stages of that turn. A further intact rollover would be the next unsupported
Reserve. There Core distinguishes unavailable rules from malformed authority, and discovery,
opening and new submissions return HTTP 409 with `rule-not-implemented` for either seat.
The scenario's final turn does not roll over. For the Wells packs the Host derives the result
from the terminal pass and its settled World through `CampaignHostAdapter.QueryTerminal`.
Both observations and discovery carry the same `terminal` object, and openings and new
submissions return HTTP 409 with `game-over`. No event records the result. Existing receipts
remain retryable. Stage and turn identity come from accepted history and stage CP accounting rolls
forward through native Reserve V58. The [roadmap](docs/roadmap/pre-alpha-roadmap.md#current-checkpoint-and-next-gates)
owns current coverage and open Reaction/executor/real-content gates. The separate
[content-pack design](docs/work/plans/2026-11-25-content-pack-separation-design.md) describes
future release without source data; it has not been implemented.

## Accepted local-server and Maproom direction

The [implementation plan](docs/design/local-game-server-maproom-plan.md) defines small,
contract-first slices for a local developer client. The stack is Angular with Material/CDK,
Tailwind, typed Reactive Forms/Formly, NgRx SignalStore, generated Angular HttpClient contracts,
SignalR notifications and an initial SVG map. Browser rendering does not require a Rust/WASM
simulation port: the existing C# Umpire remains authoritative.

One ASP.NET Core/Orleans host will own campaign lifecycle and browser ingress. Aspire currently
launches service scaffolds; the browser client runs separately until integration. Versioned,
audience-safe HTTP contracts live separately from intelligence
protobuf. SignalR carries audience-safe change hints; HTTP readback recovers after reconnect.
The server grants seats and revalidates every submitted legal action. Browser caches, drafts and
late responses are isolated by seat generation. The durable [seat observation v2 contract](docs/specs/campaign-seat-observation-v2.md)
reads a single committed head, exposes owner world rows only, and does not create openings or timers.
The [scenario UI contract](docs/design/maproom-scenario-ui-contract.md) defines optional,
revision-bound layout and preview facts exercised by a mocked provider; no new Host authority.

The first connected test uses an explicitly temporary synthetic rules-lab session. Durable
publication and restore are later contract/provider gates, with external I/O coordinated outside
authoritative grain turns. The durable campaign journal now runs on PostgreSQL + Marten
(`docs/work/plans/2026-11-18-postgres-migration-design.md`, issue #439, completed through
PRs #440–#445, #447 and #450).
This lane does not activate private Combat or satisfy six-turn MVP acceptance.

The [Proving Ground runbook](docs/runbooks/proving-ground.md) now defines a containerized
Development preview: one built Angular shell and one single-silo Orleans host, both bound to host
loopback. It deliberately omits database, gateway and worker from the minimal human-order path.
Bounded local browser bootstrap, single-fixture creation, seat grants and initial read exist.
Public action submission, receipt lookup and durable save do not. Production clustering is now
configured outside Development (Postgres AdoNet, above); durable publication/restore remains a
gate before a Kubernetes deployment can replace this profile.

The [Field Atlas design system](docs/design/maproom-design-system-v0.md) starts with minimal semantic
tokens and controls, then evolves through an operational map, order workflow and dense formation
ledger in MAP-03A/B/C. Its [portable operations preview](docs/design/maproom-style-study/index.html)
links selection and accepted example results across map, inspector, ledger and War Diary. Submitted
order identity is independent of selection; real completion must update the originating formation.
MAP-03B demonstrates this with local staged acceptance, rejection, stale and lost-reply states,
without network or authoritative adjudication. MAP-03C projects accepted fixture results into a
four-field ledger and selected/all-visible own-side War Diary, with shared selection and locate.
The synthetic operations workspace pans by pointer or touch at the selected zoom without changing
the scale; its hex overlay uses fixed-ratio screen units across normal and full-screen layouts.
It offers a full-screen map with keyboard focus containment, Escape return
and a selected-formation path back to orders. Formations and Orders own their header toggles;
the larger inspector keeps draft, review, issue and recovery controls next to selected context.
These controls alter browser presentation only and preserve the fixture authority labels.
The [MAP-04 outward contract](src/Cna.Game.Contracts/README.md) specifies development-only
browser routes, a coherent audience view, opaque action capabilities and lossless audience
revision strings. Private authority versions stay server-side. Its generated client compiles;
local bootstrap, creation and initial-view handlers exist; public action submit and receipt
lookup handlers remain pending. The Docker preview remains synthetic. The
[MAP-05 trusted host protocol](docs/specs/maproom-trusted-host-protocol-v1.md) fixes private
accepted-step/publication and restore boundaries for later host slices; no campaign grain or
durable provider is implemented by that contract. The
[MAP-06 Core adapter](src/Cna.Core/Hosting/CampaignHostAdapter.cs) now wraps admitted Rules9
creation, coherent side observation/legal cuts, System legal queries, exact accepted evidence
and private transcript re-adjudication. It does not perform seat authorization, conditional
publication or browser mapping. The
[MAP-07 temporary grain](src/Cna.OrleansHost/TemporaryCampaignGrain.cs) now owns one admitted
Rules9 fixture per local in-memory activation. Serialized grain calls install Core successors
with a process-lifetime in-memory request/receipt record that survives grain deactivation but not
host restart. The local Orleans client gateway is disabled, and an internal grain interface
requires a process-only capability before any private data or System action. Its memory commit
has no await or provider I/O, so pending is not externally observable in this slice; provider-backed
publication retains pending, fencing and reconciliation requirements. System
progression has a 1–32 step budget and explicit
human, unsupported-phase and step-limit outcomes. Its small typed side summary and canonical
legal set come from one committed MAP-06 cut. MAP-08 adds local operator and seat authorization;
MAP-09 privately binds a seat-scoped outward request to a current Core candidate and retains
exact retries. Public submission and receipt readback, coherent successor views, Core terminal
classification and durable conditional publication remain later gates. A process restart discards
this state. MAP-08A adds Development-only loopback HTTP bootstrap,
trusted-host grant storage and rotating seat sessions with same-origin and CSRF checks. Its grant
issuer now serves one admitted fixture through a Development-only creation route. Its retained
operator/request response has one grant pair; capacity is reserved before the grain commit,
inactive grants become redeemable only after committed creation, and an uncertain call retries
under the same request ID without renewing expired grants. Missing configuration identity is omitted. A
created initial fixture may return one
authorized `/view` mapped from a coherent typed cut; unsupported or successor cuts return
`503 unavailable` until a coherent public successor projection is supported; private diary
approval alone does not publish that view.
The main Angular Maproom route now offers a URL-backed `?mode=campaign` local read mode
using the same map presentation as the synthetic fixture study; `/connected` remains a
development deep link. Campaign mode uses the initial cut through a loopback-only
4300-to-5087 development proxy. It bootstraps, creates the one fixture,
redeems one grant and renders an authorized initial operations read. MAP-10 extends the bounded
read-only workspace without submitting an order or reading a later cut. A failed refresh clears
its prior audience view. The host retains one process-local creation for the exact
operator/request; a reload with the same valid seat cookie resumes through the
scoped session read, while a lost cookie or different operator conflicts until host restart.
No connected action submission, successor read, durable save or complete hot-seat
recovery is provided by this browser lane.
The [MAP-08B1 projection prerequisite](docs/specs/maproom-side-projection-prerequisites-v1.md)
first defines typed side fields, public presentation sources, diary visibility and stable opaque
action mapping; no browser view is returned until these sources are coherent.
MAP-08B2 implements a process-local private cut tracker over both committed side observations.
It binds campaign/source pins and authority version, advances contact/action identity on each
accepted transition, and fails closed on a skipped or incoherent cut. A private grain read scopes
opaque handles to the authorized session generation. Initial lab view uses a versioned,
source-pinned public layout with generic contact labels, own formation labels and reserve status.
The nine-entry en-CA copy catalog is owner-approved and the private tracker retains accepted
classified entries, but public post-step diary mapping and successor views still fail closed. MAP-09 private
ingress exists; no HTTP action submit or receipt route is enabled.
`CampaignAudienceOutcomeSource` is a private Core hosting decision proof: it recomputes an
accepted step in memory against canonical evidence and both side cuts, without a second
publication or state mutation. The temporary Orleans grain now asks for that proof before
installing an accepted successor, and its private audience tracker checks the exact prior and
successor head, canonical command/event/receipt and both side cuts in one serialized turn.
It retains approved fixed copy in private per-audience diary records with monotonic cursors and
the latest 50 entries; outward entry IDs are scoped to the seat-session generation. These private
records do not enable successor browser views or durable diary publication.
No canonical legal-action bytes or authority versions are serialized to HTTP. The
[Angular workspace](src/Cna.Maproom/README.md) provides
`projects/maproom-alpha` and the internal `@sandtable/field-atlas` library. Storybook uses the same
public component API, tokens and Material theme; feature patterns stay in the app. No shared
core/utils library exists until concrete reuse calls for it. A temporary process-lifetime campaign
host serves the admitted local fixture; durable hosting remains pending. Broad logistics
workspaces and semantic zoom await their own contracts and checks.

## Proposed intelligence/services architecture

The following diagram is the target integrated architecture. The current repository contains the
local ExerciseRunner described above and service scaffolds, but not the depicted GameGrain,
decision dispatcher, or live model-provider path.

```text
┌─────────────────────────────────────────────────────────────┐
│                    Authoritative Game Plane                 │
│                                                             │
│  Client ──► API Host ──► Orleans GameGrain ──► Cna.Core    │
│                                │                 │           │
│                                │                 ├─ rules    │
│                                │                 ├─ RNG      │
│                                │                 ├─ plans    │
│                                │                 └─ events   │
│                                │                            │
│                         Pending decision                    │
└───────────────────────────────┬─────────────────────────────┘
                                │
                        Decision dispatcher
                                │ gRPC
                                ▼
┌─────────────────────────────────────────────────────────────┐
│                  Intelligence / Services Plane              │
│                                                             │
│  Intelligence Gateway                                      │
│    ├─ model routing                                         │
│    ├─ prompt/persona assembly                               │
│    ├─ structured-output validation                          │
│    ├─ caching and deduplication                             │
│    ├─ memory / optional RAG                                 │
│    ├─ evaluation and telemetry                              │
│    └─ narrative generation                                 │
│             │                                               │
│       ┌─────┼───────────┐                                   │
│       ▼     ▼           ▼                                   │
│ llama.cpp  MLX/Ollama  hosted provider                      │
└─────────────────────────────────────────────────────────────┘
```

## The game should call an intelligence gateway, not a particular model

The Orleans/game side should know only about an interface such as:

```csharp
public interface IIntelligenceClient
{
    Task<DecisionResponse> ChoosePlanAsync(
        DecisionRequest request,
        CancellationToken cancellationToken);
}
```

It should not know whether the result came from:

- A 0.8B model on the player’s laptop
- A 2B model on a machine elsewhere on the LAN
- A shared GPU server
- A cloud model
- A deterministic scripted fallback
- A replayed historical decision

The intelligence backend then has provider adapters:

```csharp
public interface IModelProvider
{
    Task<ModelResult> GenerateAsync(
        ModelRequest request,
        CancellationToken cancellationToken);
}

public sealed class LlamaCppProvider : IModelProvider;
public sealed class OllamaProvider : IModelProvider;
public sealed class RemoteModelProvider : IModelProvider;
public sealed class ScriptedProvider : IModelProvider;
```

The gateway-to-model connection does not itself have to use gRPC. For example, the gateway can talk to `llama.cpp` through its native HTTP endpoint while exposing one clean gRPC contract to the rest of the system.

That makes the model runtime replaceable without touching Orleans or the game engine.

## Do not send the complete game state

The game engine should construct a compact, side-specific observation and a bounded set of valid
candidate plans. The canonical wire contract is
`src/Cna.Intelligence.Contracts/Protos/intelligence.proto`; the excerpt below matches its current
decision surface but does not replace that source file.

```protobuf
service IntelligenceService {
  rpc ChoosePlan(DecisionRequest) returns (DecisionResponse);
  rpc GenerateNarrative(NarrativeRequest)
      returns (stream NarrativeChunk);
  rpc GetCapabilities(CapabilitiesRequest)
      returns (CapabilitiesResponse);
}

message DecisionRequest {
  string decision_id = 1;
  string game_id = 2;
  int64 state_version = 3;
  string ruleset_hash = 4;

  CommanderProfile commander = 5;
  StrategicObservation observation = 6;
  repeated PlanCandidate candidates = 7;
}

message PlanCandidate {
  string plan_id = 1;
  string plan_type = 2;

  double objective_score = 3;
  double supply_risk = 4;
  double casualty_risk = 5;
  double expected_value = 6;

  repeated string relevant_facts = 7;
}

message DecisionResponse {
  string decision_id = 1;
  int64 based_on_state_version = 2;
  string selected_plan_id = 3;

  map<string, string> parameters = 4;
  string commander_commentary = 5;
  ModelTrace trace = 6;
  string ruleset_hash = 7;
}
```

The model should return:

> Select plan `axis_limited_counterattack_03`, retain one armored formation as reserve, and use a higher-than-normal retreat threshold.

It should not return:

> Move counter X through hexes A12, A13, and A14, subtract 37 gallons, roll on table 21.3, and attack at 4:1.

Those operational commands should be generated by the deterministic planner after the plan is selected.

## Keep the gRPC call outside the authoritative grain turn

An Orleans grain can await asynchronous library and remote calls, and Orleans explicitly supports normal `async`/`await`. Blocking synchronous remote I/O inside grain execution is what must be avoided. ([Microsoft Learn][1])

Even so, I would not have `GameGrain` sit and await model inference. Not because async gRPC blocks a .NET thread, but because it couples an authoritative grain turn to a slow and fallible external system.

Use this flow instead:

```text
1. GameGrain reaches a strategic decision barrier.

2. Cna.Core generates:
   - redacted observation
   - valid candidate plans
   - deterministic fallback selection

3. GameGrain persists:
   PendingDecision {
       decisionId,
       stateVersion,
       decisionType,
       expiresAt
   }

4. A DecisionDispatcher calls the intelligence backend.

5. The model returns a proposal.

6. DecisionDispatcher calls:
   GameGrain.SubmitDecisionProposal(...)

7. GameGrain verifies:
   - decision ID matches
   - state version matches
   - plan still exists
   - parameters are within permitted bounds
   - ruleset/configuration hash matches

8. Cna.Core converts the plan into legal commands and events.
```

That lets players continue inspecting the board while the model is working, isolates inference failures, and makes stale model responses harmless.

A response should be rejected whenever:

```text
response.based_on_state_version != game.current_state_version
```

It can then be regenerated or replaced by the scripted fallback.

## What belongs in the shared intelligence layer

### Definitely appropriate

**Model routing**

Choose the model according to decision complexity:

```text
Routine posture choice       → scripted or 0.8B
Normal strategic decision    → 2B
Major campaign decision      → optional 4B
Narrative sentence           → 0.8B
Batch simulation             → scripted only by default
```

**Persona and prompt rendering**

The backend can combine:

- Commander profile
- Side doctrine
- Current strategic posture
- Candidate plans
- Recent significant events
- Output schema

**Structured-output enforcement**

The backend should reject or repair malformed output before returning anything to the game.

**Request deduplication**

Every request gets a durable `decision_id`. A retry with the same ID should return the same stored result rather than generating a second costly answer.

**Model observability**

Record:

- Provider and model
- Quantization
- Prompt-template version
- Persona version
- Latency
- Input/output token counts
- Validation failures
- Fallback reason
- Final response hash

**Optional strategic memory**

The intelligence service can maintain compact advisory memory such as:

```text
The last two central offensives failed because armor outran water supply.
The commander has repeatedly favored mobile defense.
The Allied southern formation appears vulnerable but distant from supply.
```

This memory remains advisory. The event journal remains the actual truth.

**Narrative generation**

Commander remarks, staff briefings, after-action summaries, and replay narration are ideal jobs for this service because mistakes there cannot corrupt game state.

**Evaluation tooling**

The service can compare models against a recorded corpus of decision points:

```text
same observation
same candidate plans
different models/personas
compare selected plan and eventual result
```

That gives you a proper AI benchmark without rerunning full campaigns for every experiment.

## What must stay out of that layer

The intelligence backend should never own:

- Authoritative game state
- Legal-action generation
- Combat calculations
- Pathfinding used to execute orders
- Supply arithmetic
- Random-number generation
- Turn sequencing
- Fog-of-war enforcement
- Victory calculations
- Event persistence
- Rule interpretation at execution time

It may receive a fog-of-war-safe view. It should never have access to the opposing side’s hidden state merely because the server has it.

The game should treat the intelligence backend as an **untrusted strategic adviser**.

## gRPC integration rules

### Reuse channels

.NET’s gRPC guidance recommends reusing channels because calls can be multiplexed across the existing HTTP/2 connection; creating a fresh channel for every call adds connection setup overhead. ([Microsoft Learn][2])

Register the client once:

```csharp
services.AddGrpcClient<IntelligenceService.IntelligenceServiceClient>(
    options =>
    {
        options.Address = configuration.IntelligenceEndpoint;
    });
```

### Always set deadlines

gRPC calls have no deadline by default, so an inference request can otherwise remain outstanding indefinitely. Deadlines and cancellation should propagate all the way through the gateway to the model provider. ([Microsoft Learn][3])

For example:

```csharp
var response = await client.ChoosePlanAsync(
    request,
    deadline: DateTime.UtcNow.AddSeconds(20),
    cancellationToken: cancellationToken);
```

Decision types can have different budgets:

```text
Routine choice        3–5 seconds
Normal plan choice   10–20 seconds
Major replanning     30–45 seconds
Narrative             5–10 seconds
```

A timeout should produce a scripted decision, not a failed game turn.

### Be careful with retries

Do not blindly retry a generation request because that can perform duplicate inference and produce different decisions.

Retry only when:

- The request includes an idempotent `decision_id`
- The intelligence gateway deduplicates that ID
- No accepted answer has already been recorded
- The game state version is still current

### Use unary calls for decisions

`ChoosePlan` should normally be a unary request/response.

Streaming makes sense for:

- Visible narrative text
- Long after-action reports
- Progress from long-running Maneuver evaluations
- Administrative model download/warmup status

The player does not benefit from seeing a strategic decision token by token. The game needs only the completed structured object.

## The shared backend can support three deployment modes

### Fully local

```text
Desktop application
├── local game runtime or Orleans silo
├── intelligence gateway
└── llama.cpp model process
```

Communication uses localhost, and the game works without internet access.

### Shared LAN model host

```text
Player desktops / game server
             │
             ▼
Intelligence gateway on GPU machine
             │
             ▼
Shared local model
```

This would let multiple games share one stronger machine without embedding model runtimes in every client.

### Hosted deployment

```text
Orleans cluster
      │
Decision workers
      │
Intelligence gateway replicas
      │
Model workers / external providers
```

The same protobuf contract works in all three modes.

## Backend module boundaries

I would avoid turning the intelligence gateway into a general dumping ground. Think in terms of three service areas:

### Intelligence services

- Plan selection
- Persona handling
- Narrative generation
- Memory/RAG
- Model routing
- Evaluation

### Platform services

- Accounts and identity
- Multiplayer lobbies
- Invitations
- Matchmaking
- Cloud saves
- Notifications
- Scenario/mod distribution

### Compute services

- Batch simulations
- Bot tournaments
- Model-versus-model evaluations
- Scenario balance analysis
- Replay report generation

These can begin as one **modular ASP.NET Core backend** while retaining explicit internal boundaries:

```text
Cna.Backend
├── Intelligence
├── Platform
├── SimulationJobs
├── Content
└── Observability
```

You do not need five separately deployed microservices initially. Split them only when their scaling or deployment requirements actually diverge.

The model process probably should remain a separate process from the start because it has very different memory, lifecycle, and hardware requirements.

## Protocol boundaries

```text
Browser / desktop UI
    → HTTPS + SignalR/WebSocket
    → Game/API host

Game host / decision workers
    → gRPC
    → Intelligence backend

Intelligence backend
    → provider-specific HTTP/native protocol
    → llama.cpp, Ollama, MLX, or hosted model
```

ASP.NET Core can expose gRPC-Web or JSON-transcoded gRPC endpoints when browser compatibility is necessary, but there is little reason for the browser to call the intelligence service directly. Keeping that traffic behind the game API preserves authorization, fog of war, and decision validation. ([Microsoft Learn][4])

## The practical initial version

The target initial integration uses:

```text
Cna.Core
    pure deterministic game and planners

Cna.OrleansHost
    authoritative games

Cna.DecisionWorker
    receives pending decisions and invokes intelligence

Cna.Intelligence.Contracts
    protobuf definitions

Cna.Intelligence.Gateway
    ASP.NET Core gRPC service

llama.cpp
    separate local model process
```

And provide two implementations:

```csharp
public interface IIntelligenceClient
{
    Task<DecisionResponse> ChoosePlanAsync(...);
}

public sealed class GrpcIntelligenceClient : IIntelligenceClient;
public sealed class ScriptedIntelligenceClient : IIntelligenceClient;
```

The scripted implementation is not merely an emergency hack. It is:

- The default for headless simulation
- The deterministic test baseline
- The fallback for timeouts
- The comparison point for model evaluations
- The mode used when a player disables AI services

The shared backend selects and explains strategy while Core resolves the game:

> Orleans hosts authoritative campaigns. The deterministic core resolves the game. A gRPC intelligence gateway provides optional strategic judgment, persona, narration, memory, and model abstraction. Every response returns as a versioned proposal that the game validates before execution.

## Rules fidelity and incremental delivery

Sandtable targets a faithful digital implementation of the original 1979 SPI game rather than a
generic campaign engine. The proposed initial authority is the original rules and component data
as corrected by the September 1979 errata. Community rulebooks, trackers, and digital modules are
comparison aids, not authority.

The first delivery path follows the game's published modular structure:

```text
rules laboratory
    -> campaign world and side-safe legal actions
    -> mandatory turn preamble
    -> replayable Land movement/contact/combat skeleton
    -> Land-only Graziani's Offensive scenario
    -> detailed Air Game
    -> detailed Logistics Game
    -> later scenarios and full campaign
```

Authoritative rules, tables, rules-owned vocabulary, and adopted rulings carry stable source
references and participate in the ruleset hash. Static topology, force assignments, and scenario
declarations carry their own provenance and participate in an independent content hash. A campaign
records both exact identities. Commands produce events; events rebuild campaign state; snapshots
are replay checkpoints. Unsupported mechanics fail explicitly rather than falling through to a
plausible approximation. An internal [scheduled-arrival index](docs/specs/scheduled-arrival-index-v1.md)
validates and looks up synthetic groups; the isolated [arrival laboratory](docs/specs/scheduled-arrival-lab-v1.md)
exercises obligation resolution and replay. Neither has campaign authority or content admission.
The internal [arrival content draft analyzer](docs/specs/campaign-scheduled-arrival-content-draft-v1.md)
checks deferred references against real content definitions while retaining the unmodified legacy
validation result; it does not admit a new content format or authorize campaign creation.
The [draft identity](docs/specs/campaign-arrival-draft-identity-v1.md) binds candidate
content, schedule and rulings, and its world contribution creates synthetic deferred-unit
values only. Existing campaign identity, validation and persistence remain unchanged.
An internal [replay draft](docs/specs/campaign-arrival-replay-draft-v1.md) checks
serialized candidate events and recovered retry receipts, without admitting a campaign
event or providing durable Host storage.
The [synthetic arrival profile](docs/specs/campaign-synthetic-arrival-profile-v1.md)
restricts candidate identity resolution to one repository-owned fixture; it is not
an admitted setup or a substitute for versioned campaign creation.
The [synthetic arrival phase](docs/specs/campaign-synthetic-arrival-phase-v1.md)
exercises an exact Land-sequence cut, owner-only offers and replay-validated
checkpoints; the ordinary campaign and durable journal do not yet use it.
The separate [World6 successor cut](docs/specs/campaign-arrival-world6-successor-v1.md)
uses certified synthetic content, and its [internal durable journal path](docs/specs/campaign-scheduled-world6-durable-host-v1.md)
replays and commits its own versioned evidence. Its direct preamble computation emits native
event bytes into v2 journal envelopes, with replay support for older digest-only envelopes.
It has no public campaign route;
normal Snapshot11 and historical setup behavior remain unchanged.
The production [scenario arrival content boundary](docs/specs/campaign-scenario-arrival-content-v1.md)
adds source-linked scheduled arrivals and grouped initial counters to the in-memory model
and fail-closed legacy validation. Its versioned envelopes retain those records,
printed truck quantities, weapon-source values and combat-fact seeds, but do not implement artillery
rules or admit a historical campaign. Component-pool TOE limits are checked at
source-content validation and rejected by current runtime profiles because play-time
enforcement is not yet implemented.
The internal [World8 initial constructor](docs/specs/campaign-world-v8.md) uses this
content to create on-map component state and retain pending arrivals. It shares the
existing World6 component initialization. The normal journal's
[source-initialization contract](docs/specs/campaign-source-creation-v1.md) stores
and reconstructs that initial world from pinned source bytes, without admitting it
to the gameplay snapshot or issuing player seats. No arrival transition is enabled.
`Cna1979GrazianiCairoSourceExcerpt` makes the same incomplete Cairo artifact available
in production content; it does not certify the map or scenario for gameplay.
The [provisional Axis pre-game supply cut](docs/specs/graziani-pregame-supply-v1.md)
retains an availability roll and partial owner allocations as ordinary session and
Host journal events. A development-only, loopback, operator/Axis-seat-authenticated
API exposes these choices; it neither completes pre-start planning nor advances the clock.
The [version 4 source authority](docs/specs/graziani-source-authority-v4.md) records
the finalized convoy plan, source-linked force evidence, and private Axis and
Commonwealth setup decisions in the same journal. Replay re-adjudicates each
owner decision; the game clock stays absent while the world and setup are incomplete.
An operator can apply [versioned source-force upgrades](docs/specs/graziani-source-forces-v5.md)
through replayed system transitions. Selected historical units can enter World8,
while other formations remain grouped source evidence and the historical setup is
incomplete. Source-only Host replay validates and re-adjudicates journal steps as a
stream, preserving existing checkpoint bytes and limiting individual checkpoint size.
The source authority can additionally retain a grouped world for owner-confirmed
4th Indian, Matruh, Maletti and Libyan formations, with supported detachments and motor
reservations. Native Snapshot11 adjudicators still consume World6 and cannot execute
grouped source movement or combat.
The source setup records optional provisional September preplanning for Axis
GT3–4 October supply arrivals using the retained random stream; unmodeled
convoy cargo remains unresolved.
The Host admits proposed 62 Marmarica, 63 Cirene, 64 Catanzaro, 7th Armored and 16th Brigade
formations through versioned, replay-adjudicated source setup steps, followed by
their respective owner's confirmation.
Source setup now supports private owner finalization and reopening, with distinct
successor checkpoint schemas. A bounded source-turn authority retains that setup,
its grouped world, pending arrivals and random stream through GT1 planning,
explicit tactical-shipping declines, initiative order, stage-one weather,
selected convoy deliveries and a single-hex Polish arrival transition.
The Host re-adjudicates its versioned system steps and owner actions. It cannot
start on the current incomplete battlefield, map, control and contact coverage;
Convoy arrivals, grouped movement and full campaign play remain open. The
opening Organization completion step uses a versioned provisional ruling
that no unlisted construction was already in progress; Australian training
must be interrupted and both sides must decline voluntary work. Replay retains
the training ledger. It does not bypass start readiness.
The stage-one arrival completion step checks both retained unit schedules and
all due Axis lanes; it remains blocked for a rolled Commonwealth opening supply
plan until that side's arrival allocation is implemented.
The following GT1 stage-one fleet step advances over assignment and repair
under scenario §60.45's initial undamaged fleet and GT1 movement restriction.
The first acting owner can decline reserves and materialize its movement
segment, then explicitly finish movement to reach breakdown determination.
The supported opening move is still limited to 4th Indian and remains
behind the campaign-start readiness gate.
The breakdown successor re-derives that one move from retained source state,
or proves there was no movement, before advancing without a breakdown roll.
An embedded [historical map transcription](docs/specs/graziani-historical-map-transcription.md)
is hash-pinned and checked by the source opening-road and Polish Cairo-entry
paths. Same-sheet topology and three approved C/D crossings are queryable;
other seams and general grouped control remain excluded from authoritative gameplay.
Map-bound source contacts use known same-sheet adjacency; version 3 additionally
uses the approved crossings. Version-one turns retain their earlier contact geometry.
New source-turn checkpoints and events use version 3 to bind the historical map
and provisional C3533–D3501 and C4033–D3901 tracks and C3633–D3601 unfinished
railway. The unfinished line is not an admitted rail route. Replay retains the original
version 1 and version 2 geometry for their respective source-turn starts.
Axis garrisons, the Giarabub motor machine-gun counter and two Commonwealth
frontline counters have versioned native World8 setup and journal steps. Removed
Land-only anti-air counters remain explicit source evidence. Motorization and
frontline gameplay load consumption and detachment remain incomplete. Commonwealth
setup records the two frontline truck pools and optional initial loads through
versioned owner events. An explicit empty-load choice clears that load-specific
blocker; any carried supplies still block start until their use is implemented.
Independent-counter contacts use a separate version 2 observer identity;
the local Host checks the authenticated seat and active counter ownership before
returning its observation. Existing formation contact records retain version 1.
The opt-in compact source checkpoint binds the full replay-derived projection by hash
instead of repeating historical artifacts in each new row. It requires the retained
genesis and complete event journal; it is not a standalone recovery snapshot. Replay
still re-adjudicates the full history and hashes the full legacy projection.
The ordinary Host journal passes its configured Content 6 resolver through creation and
re-adjudication, while live sessions serialize against their retained content context.
The resolver is external to the journal and must be available again after restart. This does
not change Content 6 certification or admit source-scheduled content.
Normal World6 authority now uses the existing ZOC rules calculation rather than an
empty stub. Existing admission still excludes combat stacks; positive ZOC requires
contact-safe player projection before a broader profile may be admitted.
The normal Snapshot11 arrival action and replay also fail closed if its scenario
contains a due or overdue scheduled group; Snapshot11 has no arrival ledger.
The [Graziani setup draft](docs/specs/graziani-setup-draft.md) records the remaining gates.

The physical game's hierarchical sequence must remain visible in the model. A weekly Game Turn
contains Operation Stages, player phases, and repeatable movement/combat segments. The engine
therefore uses versioned phase/segment identifiers instead of a monolithic `AdvanceTurn` operation.
The immutable Land sequence catalog caches admitted turns independently to avoid rebuilding
positions during interleaved replay. The cache contains only rules data; campaign state, actor
resolution, and replay validation remain outside it.

The synthetic turn-boundary path retains Snapshot 11 unchanged. End of Turn (V55) carries
forward the settled world and advances to the next turn only below the scenario's declared end
and the Weather maximum (GT110). V56 determines a new contested initiative holder on the
accepted random stream; V57 explicitly passes the schedule and shipping positions only under
the opt-in version 2 synthetic opening/later-turn policy. V49–V54 continue the next stage's
prelude using accepted-history turn, holder, and cursor. The single `TurnBoundaryPending`
state owns these cuts through the read-only first-side Reserve Designation opening. No Reserve
submission or terminal scoring is included. V58 versions the shared native Reserve factory's first
post-preamble ledger rollover; the successor turn uses it only to validate the read-only opening.
The runtime World allows a coherent admitted turn/stage ledger, while Snapshot 11 certification
continues to require the scenario-start ledger with its original diagnostic. The Host uses additive accepted-step
contracts 142–149, history-derived turn identity, and the shared stage-entry owner opening names.
System-step refusal is reported rather than silently retried.

## Project responsibilities and current boundaries

| Project | Responsibility and current boundary |
| --- | --- |
| `Cna.Core` | Pure deterministic rules, authority, content/setup validation, RNG, events, replay, observations and legal actions |
| `Cna.ExerciseRunner` | Fresh local Exercises, serial Maneuvers, controller policies and trusted evidence |
| `Cna.LoadHarness` (tools) | Standalone development load driver for real Host campaign grains; seat-scoped actions and decision fingerprints, no authoritative behavior |
| `Cna.OrleansHost` | Development-only single-fixture temporary campaign grain; in-memory state survives activation churn but not host restart; no client gateway or production clustering/storage provider |
| `Cna.DecisionWorker` | Discovered gRPC client scaffold; no live campaign dispatcher or fallback executor |
| `Cna.Intelligence.Contracts` | Versioned protobuf and generated transport contracts |
| `Cna.Intelligence.Gateway` | Provider-status and gRPC scaffold; decision/narrative return `Unavailable` |
| `Cna.ServiceDefaults` | Discovery, resilience, health and telemetry defaults |
| `Cna.AppHost` | Local Aspire orchestration of the three service scaffolds |
| `site/` | Project website; future Maproom remains a separate player application |

The canonical intelligence wire contract is
[`intelligence.proto`](src/Cna.Intelligence.Contracts/Protos/intelligence.proto). Example interfaces
and deployment diagrams above describe the target integration, not registered live implementations.

Core keeps immutable Rules, Setups and Content separate from mutable Campaign World. Campaigns own
command decisions/events and reconstruction; Observations own audience-specific projection and
strict readback; Actions own current typed candidates, submission revalidation and receipts;
Exercises own fresh local capabilities and retained evidence. Raw authority and replay are not
player mutation seams. A public campaign handle is opaque; opposing state is disclosed only through
versioned allowlists, never by serializing full snapshots.

Private Combat reference readers bind replay to a complete frozen
[evidence dependency revision](docs/specs/combat-evidence-revisions-v1.md). Legacy bytes retain
legacy manifest identities; merged PR334 and Snapshot-reconciled bytes retain separate registered identities. Dependency acquisition
remains outside authoritative turns, owns caller buffers, and rejects mixed or unknown revisions
before replay/cache access. RoundEntry still rechecks physical Content at consumption,
including warm replay; owned snapshots do not waive that contract. Original P01 proof consumers and the fixed physical-import
adapter explicitly retain the original dependency archive; current R03 parity uses a
separate refreshed catalogue. This compatibility mechanism does not widen public admission.

The permanent Combat fog path now begins with Core-owned
[contact knowledge](docs/specs/combat-contact-knowledge-v1.md). Authority
transitions retain private target bindings and replay into observer-scoped current
or stale contacts; the side view and visibility-qualified target candidates
omit those bindings. Creation, ordinary Movement, and Reaction movement cuts apply the permanent
adjacency rule, with exact contact-record checks against independently replayed
authority events. The Core journal advances across accepted turns without new sight,
and an internal owner movement cut binds its contact view and visible movement offers
to the same authority version. The trusted Host adapter receives canonical owner-visible
bytes separately from the private authority fence and Core action map. The normal Host's
[durable authority journal](docs/specs/campaign-durable-authority-journal-v1.md) now retains
canonical creation and accepted-step evidence in its PostgreSQL + Marten store, commits each step with its head,
atomically retains the corresponding canonical contact records, and requires full Core replay
and contact comparison before a cold read or next append. Its durable side grants
and credentials are bound to revocable seat epochs. An internal owner-opening query stores
visible bytes and HMAC action references separately from the current private authority fence
and Core action map; equal visible cuts keep the same refs across hidden transitions. Internal
contact-derived movement submission checks those references against the current visible cut and
offers, accepts an unchanged opening across private authority advances, and retains a distinct replay kind,
with exact retry returning the retained receipt. The first internal native Combat decision
stage accepts a current-contact assault or a source-eligible voluntary no-attack choice at
Position Determination. Only selected assault stores a private defender binding; both choices
record the exact Barrage successor and verify the resulting V12 checkpoint through Exercise and
Host import replay. For an accepted voluntary finish, Core now records one V13 System event with
the five exact remaining no-attack structural successors through same-slot Reserve Release entry;
replay rejects forged or omitted positions and preserves prior World and contact records. The
normal Host commits owner decision and System completion in one journal transaction, then returns
the owner's retained receipt across restart. A selected infantry assault takes a V14 System
no-effect Barrage step to the same-slot Retreat Before Assault position. Core replay verifies
its source capability and exact route, and Host retains both steps atomically. Defender
Retreat Before Assault candidates use the bound defender's own formation, current
contacts, published map and movement costs. Hidden opposing occupancy cannot remove an
offer; an unseen encounter needs an accepted event rather than a hidden rejection.
The trusted defender draft keeps canonical visible bytes separate from private action IDs
and authority version. An explicit defender decline is a V15 owner event through the
normal durable Host seat/opening/receipt path. Schema 12 persists an RBA deadline at
Barrage entry; a background tick cancels unanswered decisions through native V33. Actual retreat
movement now uses a V16 retained Core event: the first accepted move updates World and
both contact audiences, returns to a defender RBA cut, and cold replays through the
normal durable Host seat/receipt path. Further offered moves append ordered events
through the same path; checkpoints bind their predecessor by hash without nesting each
prior World. An explicit stop from the updated cut reaches Force Assignment.
The [native RBA cancellation contract](docs/specs/native-rba-cancellation-v1.md)
binds the Barrage and latest retained retreat to an immutable deadline. Cancellation
preserves World and RNG and reaches same-slot Reserve Release without fabricating
a decline, seal, ammunition debit, or combat result. Missing timing or clock at
Barrage entry records explicit `rba-unavailable` without an invented timestamp.
The same path covers repeated assaults; accepted retreat moves retain the original deadline.
The first Force Assignment Core cut derives each owner's own full-current-TOE
infantry allocation without exposing the opposing allocation or private version.
Core V17 records two owner-only seals at Force Assignment. Core V18 System
completion then reaches Anti Armor. Normal Host retains each accepted seal
under its own seat, opaque ref and cold-replay receipt, appending V18 with the
second seal atomically. Normal campaign creation now accepts an explicit seven-window
timing configuration, serializes its exact rules/content-bound bytes into journal schema 14, and binds them in
the initial journal hash. Existing schema-5/6/7/8/9/10/11/12/13 journals remain read-only; mutation
requires schema 14. Missing configuration triggers Selection no-selection at entry;
no later Force Assignment opening or seal is offered.
The normal Host stores a shared Force Assignment round for both seats with trusted opened,
deadline and high-water times. It gates each seal, retains a Core V19 cancellation after
deadline or clock failure, and verifies round status and evidence on cold replay.
Schema 14 creates the Force round atomically with accepted RBA decline, using the
trusted timestamp from its RBA gate and the pinned Force budget. Per-campaign
`CampaignRoundTimeoutGrain` timers expire collecting rounds even when neither owner queries an opening.
Queries and restarts cannot renew the entry deadline; a missing round rejects.
Cold verification binds Force opening time to the completed RBA round’s retained
trusted high-water timestamp.
Legacy journals retain their old verification rules without invented timestamps.
Independent RBA and Force cursors prevent one decision window from starving the other. V19
preserves zero or one seal and advances to Anti Armor. Core V20 then records an
explicit no-effect Anti Armor outcome for infantry-only content, bound to that Force
event; normal Host appends it in the same transaction and verifies cold replay.
For a cancelled Force round, Core V21 completes Close Assault without a result
draw and advances to same-slot Reserve Release; normal Host retains that event in
the same transaction. If an accepted contact assault lacks a payable pinned
role pair or a timing envelope, Core and normal Host record V19 `force-unavailable` before opening a
round, with no fabricated clock or seal. Replay rechecks World, source and
ammunition eligibility. Both initial V13 voluntary finish and V21 cancellation
continue through V27 Reserve Release; V28 closes Repeat when no Combat result
cursor exists.
Required post-assault Retreat starts a durable deadline at accepted result entry.
Native V37 records System `refuse-retreat` using the existing refusal projection,
including its settlement losses; no defender choice is fabricated. Background
expiry and settlement share one transaction. Selection starts a persisted round at initial or repeated Combat entry.
Native V38 records explicit System `no-selection` and native Position
Determination progression; existing no-work continuation reaches Reserve Release
without a fabricated owner Finish, target use, resource debit or RNG draw.
When the initiative holder elects to act last, V39 owner selection and V40
timeout bind the recorded first-acting side. Replay retains the earlier V12/V38
owner policy for recorded legacy events.
World6's ZOC calculation uses current source-backed infantry, armor,
reconnaissance and anti-tank defensive ratings. This is limited to raw ZOC
qualification: conditional ratings, artillery position and contact-safe
disclosure remain unsupported, and the current combat profile does not admit
the additional historical component classes.
Native V41/V42 record explicit owner passes through first-side Truck Convoy,
Rail, Towing, Maintenance and Patrol. Core and the normal Host journal retain
each decision separately and advance to second-side Reserve Designation. The
passes do not implement those activities. V43 then lets the second side designate
eligible units in the settled World and complete Reserve Designation. V44 permits
an eligible second-side element to move one hex and stop, deriving contacts and
retaining any Reaction window. V45 records explicit completion to Breakdown
when no Reaction is pending. V59 and V60 add native Reaction movement and closure
contracts over World V6, with strict predecessor/world hash binding and the retained window.
The native pending overlay drives the existing `reaction` owner opening; only the reacting
seat has choices. The Host persists those submissions and native System closures as
`native-reaction` contract 150, distinct from legacy contract 50. Discovery previews forced
no-eligible closure without writing; timeout and unavailable remain explicit System reasons.
Native triggering moves are admitted across both roles in Stages 2 and 3; reactor-opened
chains remain unsupported. See the
[post-combat pass contract](docs/specs/native-post-combat-pass-v41.md) and
[second-side Reserve](docs/specs/native-second-reserve-v43.md) and
[Movement](docs/specs/native-second-movement-v44.md) contracts.
The deadline begins before any owner query, survives cold restart, and gates
both owner and generic submission paths. This native combined transition is
distinct from the isolated C3a closure/structural-step contract; it does not
assert original-root certification.
Pending source-supported Custody starts a durable deadline at settlement entry.
Native V36 records explicit System `leave-unguarded`, marking the captive lot
escaped and retaining existing deferred replacement eligibility without a guard
TOE debit or fabricated owner choice. Background expiry survives restart and
continues atomically through Combat successor into Reserve Release. Native
scope remains one lot with a legal leave-unguarded route; unsupported routes or
multi-lot profiles are not admitted by this fallback. See the
[native Custody timeout contract](docs/specs/native-custody-timeout-v1.md).
Reserve Release with unresolved members starts an immutable deadline at entry.
Native V35 records explicit System `convert-unresolved-i-retain-ii`: unresolved
Reserve I converts to Reserve II; unresolved Reserve II stays in reserve. Accepted
owner dispositions and movement allowances remain intact. Partial choices do not
renew the deadline, and background expiry works after cold restart without an
owner query. Empty queues complete directly. See the
[native Reserve Release timeout contract](docs/specs/native-reserve-release-timeout-v1.md).
Completed Reserve Release also starts a durable cycle-control deadline. Native
V34 `movement-combat-cycle-timeout` records an explicit System `finish-phase`
fallback into same-slot Truck Convoy Movement, preserving World, RNG and cycle
ordinal. It reuses the V28 finish projection while retaining distinct canonical
timeout evidence; owner Finish/Repeat bytes remain unchanged. Missing timing or
entry clock uses explicit unavailable evidence, without an invented timestamp.
Owner choice and timeout race through the same immediate journal transaction;
queries and restarts never renew the deadline. See the
[native cycle timeout contract](docs/specs/native-cycle-control-timeout-v1.md). Positive Close Assault uses the registered source and retained
random cursor described below.
Normal Content 6 resolves a canonical, source-indexed Combat supplement for formation
Basic Morale, offensive component ratings, and per-element initial ammunition. It is keyed to exact Content 6 bytes;
the positive event must retain its hash and revalidate it on cold replay before any
Core random draw. Defensive ratings and current TOE remain in Content 6 and World.
The normal catalog has a separate adjacent-infantry assault seed at 10 TOE per
side, so the selected procedure's committed-strength precondition can be checked
without altering historical 5-TOE campaigns.
Core seeds a canonical ammunition ledger from that exact Content supplement;
accepted Combat settlement events must apply costs in replay order, then retain
the resulting balance. Positive settlement and Host integration are still pending.
The private positive-assault input cut checks both Force seal hashes against
completion, exact Content/source/rules identities, committed TOE, morale,
offensive and defensive ratings, cohesion, capability budget, and ammunition.
It rejects a second attempt after the ledger has spent that ammunition.
The V22 positive result derives ordered chart dice only from retained Core RNG,
retains the full rejection trace and resulting cursor, and binds exact source,
rules, Force/Anti Armor, and ammunition hashes. Replay independently recomputes
the result bytes and the prior/paid normal World hashes after charging both
roles' capability points. Core and normal Host now accept the result as a versioned
System step and cold replay its event, checkpoint, and source-derived ammunition
spend. V24 now applies World loss and retreat effects; later custody choice remains pending.
Normal Combat retreat directions are a versioned exact-pack source supplement,
resolved on cold replay. The post-result defender cut uses its side anchor,
published graph, own combat occupancy and current contact targets to offer
only one-hex routes closer to supply; it always includes explicit refusal.
Core V23 binds an accepted route/refusal or System not-required choice to the
V22 result, paid World, source, and contact cut; Exercise cold replay checks
the canonical event and checkpoint. Normal Host accepts the defender's
authenticated choice with a private reference fence and cold-replay receipt;
it appends a separate System V23 for no-retreat results. Core V24 derives
TOE/cohesion losses, a moved defender's CP and representation, and pending
captives from V22 and V23. Normal Host atomically appends the System settlement
after V23; cold replay independently recomputes World, captive facts, contact
transitions, event bytes, and checkpoint. Core V25 now accepts a captor custody
choice or System no-captive disposition into an exact event, World update, and
typed guard or replacement assets. Exercise replay independently reprojects
the assets; normal Host appends and cold-replays the System no-captive case.
Its captor-only opening omits victim identity, private settlement binding,
authority version, and Core action IDs. It retains the selected action and
idempotent receipt with cold replay of V25. An internal V26 event now binds
that accepted custody event to a derived Reserve Release position, settled
World, Core RNG, and custody state. V11 snapshot admission deliberately stops
at Combat entry; V26 does not widen that historical contract. Exercise and
normal Host retain and cold-replay the V26 checkpoint. The following ordinary
action still needs a versioned path from that checkpoint.
Core Reserve Release rules now derive the acting side's due Reserve I/II queue,
apply the legal release, conversion, or retention choice to World, and retain
the next-cycle movement allowance as typed data. An internal V27 event chain
replays each ordered choice and completion against its predecessor, remaining
at Reserve Release for cycle control. V28 separately records an owner repeat
into the same-side Movement ordinal or finish into same-slot Truck Convoy.
Repeat currently requires a legal released-unit movement witness. Exercise and
normal Host cold-replay both chains. Normal
Host retains an authenticated acting-side opening, private action map, fenced
choice receipt, System completion when the queue empties, and a separate
side-safe cycle opening/receipt. Internal V29 now accepts one released-unit
repeated Movement action from the side-safe contact cut, applies its retained
release ceiling to World, updates contact evidence, and cold-replays the normal
Host opening/submission/receipt. V30 now records the cohortless Breakdown
System determination after that accepted move and advances to Combat in the
same durable transaction. Vehicle accounting, other legal continuation
witnesses, and public route remain pending.
An internal V31 owner cut derives the repeated Combat view and offers directly
from accepted World and contact authority. Exercise and the normal Host accept
its fenced choice. V32 completes a voluntary finish, and a replay reducer
enters the same ordinal's Reserve Release without reconstructing V11; a
following cycle choice and receipt survive cold restart. A selected later-cycle
assault uses a retained reducer rooted in V31's actual World, random cursor,
and same-cut contact journal. It replays V14, defender V16 move or V15 decline,
two V17 seals, V18/V20/V22,
defender V23, V24 World settlement, V25 custody, and V26/V27/V28 continuation.
The normal Host uses existing authenticated seats and journal event kinds;
historical V11 is not replaced. A registered two-attacker content regression
shows a fresh reserve unit completing the second assault while spent or damaged
first attackers remain subject to ordinary resource rules. The local HTTP owner
route and cold replay cover the selected second assault after an RBA move.
An incomplete second Force round retains trusted clock cancellation, a
cancelled-assault System event and same-slot Reserve Release without a random
result. The second Reserve Release may repeat through a retained legal
movement witness into third-cycle contact Combat; normal HTTP owner selection,
Force resolution, receipt and cold replay cover that cycle. V28 exposes Finish
at the tested third Reserve Release because no legal movement witness remains;
V28 has no fixed ordinal cutoff and rejects a forged Repeat without a same-cut
witness or retained Combat cursor. More later-cycle cases remain to verify.
The normal durable journal has an opt-in local `/api/v2/campaigns` adapter.
It authenticates operator creation and seat rotation, exposes only the
versioned side cut and public references, and maps submissions back through
the journal's private action fence. Public responses never serialize Core's
internal acceptance receipt. Deployment outside local hosting waits for the
complete Combat capability and production Host configuration.
The next internal Core cut derives guard and unguarded route candidates only
from the settled World, a current captor contact, and published map/terrain.
It keeps private target identity and authority in Core. Public routing,
broader equal-visible history coverage, and custody assets in the next
versioned campaign position remain before admission.
Source-backed disposition for
contacts lacking combat components remain before issuance. Bounded native Reserve Release,
assault adjudication and authenticated local Host owner lifecycle are implemented as described
above; broader profile certification and public admission remain unfinished. Complete detection policy,
coherent owner actions and public readers must join this path before activation.

Task019F0's private actual-selection executable contract merged in PR #161; Task019F1's
private native consumer merged in PR #165. Task019F2 defines actual prepared-round entry;
Task019F3 implements its private native consumer in PR #169, requiring two independently
trusted ledgers and reaching prepared entry or cancelled no-attack Release. Task019F4 (PR #172)
authenticates full prepared entry with an empty assault ledger and derives pure arithmetic
assessment. That predecessor performs no paid assault, cost debit, RNG advancement or settlement.
Task019F5 (PR #175) adds a separate private actual paid-assault executable reference: full actual
lineage and three independent ledgers authenticate paired debit, ordered RNG/result identity,
owned World projection, immediate settlement and one CA completion into same-cycle Reserve Release.
Four genuine ordinary histories remain distinct from isolated complete selected-outcome support.
Task019F6 (merged PR #177) adds the private native C# consumer, including native admission-only proof derivation,
complete arithmetic support before paired debit, original World projection and reference byte
parity through immediate CA completion. It accepts authentic creation context and three independently
retained ledgers; imported proof claims confer no authority. Its 64 physical dependency checks retain
the unchanged 62-path paid wire manifest, with two separate delivery pins. Focused native gates,
fresh review2 Ready and exact-head CI2803/2803 validated this merged private implementation.
PAC01 defines an additive actual-source post-assault contract: full paid replay and four independent
ledgers authenticate empty Release and guarded repeat/finish, retaining original Movement-end proof,
complete member history and actual commitment receipt/hash progress. Original World/RNG/CP remains
unchanged; CP9 is a prospective witness only. Repeat opens ordinal2Movement and finish enters
same-slotTruckConvoy; neither executes its successor. Valid inherited timing variants preserve
this bounded ordinary source profile; synthetic settled readers remain excluded authority.
PAC01 (PR #178) merged after independent Ready review and exact-head CI; its separate Python
normal passed431.075s/900. CS01 now implements the private native continuation consumer with
full native paid replay, four independent ledgers, original members/Movement/progress, owned
outputs and exact reference byte parity. Native physical acquisition verifies the unchanged
64-path wire manifest plus two PAC01 schema/oracle delivery files. CS01 merged in PR #179 after independent Ready review and exact-head CI2843/2843.
The additive [actual repeated Movement contract](docs/specs/combat-actual-repeated-movement-v1.md)
replays that repeat37 ancestry with five independent ledgers and owns up to four safe ordinary
moves. Cumulative CP5→9→11→13→15, incremental DP0/1/2/2, one Contact break-off, member spending
and actual ordinal2 move progress preserve original Movement/closure/World provenance and RNG.
Reaction-adjacent destinations reject before mutation even with empty enemy ammunition. This is a
private Python reference, with final normal344.251s/900 and unchanged frozen literals; NRM01 now implements the private native move-only consumer. Full native continuation/context replay and five
independent ledgers derive original provenance and all four safe moves with exact Source/Control/Proof/event
parity. Native physical delivery checks68 paths while preserving the wire66 manifest and two separate
reference deliveries. Deferred CS01 all-prior continuation retries are now covered for repeat/finish,
with valid changed/unavailable clocks and predecessor runtime unchanged. Actual stop/resolution/completion
now have a private [actual completion executable contract](docs/specs/combat-actual-repeated-movement-completion-v1.md).
It authenticates all five ancestor ledgers before a sixth lifecycle ledger: zero derived idle
completes37→38; positive actual tracks require owner stop/System empty resolution/owner completion
through41–44 at ordinal2 Breakdown Determination. Full parent Proof, old/current Movement proofs,
World/resources/NONE members/RNG and actual move progress persist. The reference itself executes no downstream phase. C04 now consumes it with a private native
consumer/codec: six independent ledgers authenticate the full native lineage before claims,
20traces/52events/72cuts preserve exact reference bytes and all-prior retries. The stop interrupt
requires trusted System resolution even with an empty cohort; completion derives current endpoints
and historical/current exclusion union with the actual event receipt while retaining ordinal1 proof.
70physical deliveries retain unchanged68wire pins plus2frozen reference files; native outputs are
owned bytes. Native completion still has separate fresh review/CI gates, and public/downstream
activation remains open. NRM01 merged in PR #181 after independent Ready
review and exact-head CI2879/2879; full selected-branch campaign remains a subsequent gate.
Production ingress authentication,
later-II/consumed Reserve lineage and public activation remain gated. Private settled controls
still retain synthetic earlier Movement; these checkpoints do not prove the authentic continual
cycle. The [roadmap](docs/roadmap/pre-alpha-roadmap.md) owns detailed sequencing, and the
[first-release audit](docs/research/2026-10-05-first-release-audit.md) owns release gap measurements.
The [historical ledger](docs/research/2026-10-05-project-documentation-snapshot.md) preserves former
checkpoint evidence without making it current runtime truth.

[1]: https://learn.microsoft.com/en-us/dotnet/orleans/grains/external-tasks-and-grains "External tasks and grains - .NET | Microsoft Learn"
[2]: https://learn.microsoft.com/en-us/aspnet/core/grpc/performance?view=aspnetcore-10.0 "Performance best practices with gRPC | Microsoft Learn"
[3]: https://learn.microsoft.com/en-us/aspnet/core/grpc/deadlines-cancellation?view=aspnetcore-10.0 "Reliable gRPC services with deadlines and cancellation | Microsoft Learn"
[4]: https://learn.microsoft.com/en-us/aspnet/core/grpc/json-transcoding?view=aspnetcore-10.0 "gRPC JSON transcoding in ASP.NET Core gRPC apps | Microsoft Learn"


The additive [actual ordinal2 Breakdown completion reference](docs/specs/combat-actual-repeated-breakdown-completion-v1.md)
authenticates complete RMC source and six independent inputs before its seventh Breakdown ledger.
One trusted System completion advances38/41..44 to39/42..45 at canonical Combat Position Determination.
Both Movement proofs, exclusions, World/resources/RNG/progress and active ordinal2 are preserved;
local fragment closure does not close that Combat cycle. Measured70external+2own physical acquisition
and dominating128MiB own Source/depth42 envelope preserve RMC64MiB/depth40 and earlier limits.
This reference executes no Combat step. B03 now consumes it through a private native consumer/codec:
full trusted creation context and six native ancestor ledgers precede the independent seventh ledger
and owned claims. All20 literal histories/40cuts/20exactretries preserve reference bytes. Own raw128MiB/
depth42 preparse retains inherited64MiB/depth40; physical72delivery checks preserve the70wire manifest
and two separate reference files. Warm fixture replay observed~1.06–1.10GB cumulative thread allocations
at~606–622ms, not peak/live memory or near-limit/public capacity proof. Independent review/exact-head
hostedCI/public activation remain separate gates.

The private [authentic moved-repeat Breakdown reference](docs/specs/combat-actual-moved-repeat-breakdown-completion-v1.md)
replays the original CreationRequest and ten independent R02 ledgers before its own eleventh
Breakdown input. One trusted System completion enters ordinal-two Combat Position Determination
without executing Combat or closing the active cycle. It preserves both Movement proofs and adds
one receipt to the cumulative and local Breakdown ledgers. All 300 authentic terminal replays and
the final vector audit pass, covering 36 paid and 264 armed rows. All 788 authentic nonterminal
cuts reject. The frozen schema passed exact-head replay and vector/cut audit. The additive private native R03
consumer authenticates the original CreationRequest, ten independent R02 ledgers, 108 pinned runtime
sources and the frozen schema/verifier before its own Breakdown input. All 300 frozen terminal
vectors match native Source/Event/Control/Proof hashes before and after the one System event; seven
focused acceptance/rejection tests pass. Release parity ran in 8m58s locally, with five measured
CI process groups. The private consumer merged in PR #216 after independent review and exact-head
hosted CI; no public activation follows.

The [P01 ordinal-two Combat Position design](docs/specs/combat-actual-moved-repeat-position-v1.md)
starts from that exact R03 suffix and requires CreationRequest plus all eleven independent input
ledgers before private assessment. Its 44 candidate and 256 empty shapes remain provisional; all
assessments are unsupported and zero are admitted. The 44-row classification is not a proof of 44
supported transitions. The [selected-assault successor](docs/specs/combat-p01-selected-assault-v1.md)
uses two representative positive roots, one per acting side, for bounded private transitions; its
300-root audit classifies candidate shapes. The [Force Assignment successor](docs/specs/combat-p01-force-assignment-v1.md)
continues those bounded histories to Prepared or cancellation before any debit. Separately, the
[private paid-commit reference](docs/specs/combat-p01-paid-commit-v1.md) authenticates all 300 roots,
executes one atomic preflighted cost event for each of the 44 positives, and leaves 256 candidate-absent
and zero admitted/public actions. It does not roll a result or settle a World. The
[private owner projection draft](docs/specs/combat-p01-owner-projection-v0.md) separates an owner
alias from the hidden candidate. The private owner decision codec's visible
fields are approved and implemented as an internal pure Core codec. Authenticated owner
openings and equivalent-history privacy proof are still missing. Accepted `CMB-POL-009`
excludes source-legal voluntary surrender under Land §15.88 from the initial RC, so the bounded
exercise cannot claim the full physical action surface. These private slices do not enable P02
selection, a native ordinal-two consumer or a public action. Full AC-003 action exhaustiveness,
AC-006 surrender/RBA, AC-007 outward privacy, AC-008 replay/resource caps and the P01 support
certificate remain open.
The [private Content8/Setup8 source reader](docs/specs/combat-auto-surrender-core-reader-v1.md)
pins exact asymmetric source bytes inside Core without registering a campaign creation or
predecessor-ledger issuer. The original Content7/Setup7 creation path remains separate.
The [pre-issue source seal](docs/specs/combat-auto-surrender-preissue-source-v1.md) canonically
retains all three complete artifacts and their initial closed inventory. It has no actor,
Rules/configuration selection, Created event, or authority to issue predecessor ledgers.
The [Choice L host foundation](docs/specs/p01-private-host-foundation-v1.md) is an internal,
unregistered `Cna.OrleansHost` SQLite store for durable local grant custody and fenced test
probes. The [private A1 physical import](docs/specs/p01-a1-physical-host-import-v1.md)
uses Core validation of the pinned R03 archive, then atomically binds canonical
import, checkpoint and same-cut bytes to an unissuable host campaign. It does
not publish a Chronicle game event or serve an owner opening. Core's same-cut
P01 projection and an authenticated host submission path are later gates.
The [private P01 no-attack v0 boundary](docs/specs/combat-p01-no-attack-v0.md) keeps proposed
ordinal-two System inputs disconnected until a source-backed supported-empty certificate and
authentic twelfth-ledger event/receipt replay exist; provisional physical emptiness is insufficient.
The [private explicit-RBA successor](docs/specs/combat-p01-explicit-rba-v1.md) handles a narrower
nonadjacent case: source-backed absence of an **assault** target does not erase the defender's
post-Barrage RBA decision. It retains trusted actor/deadline, explicit decline or cancellation,
and ordered no-assault step receipts in a private replay. It does not admit a public/native choice
or close the broader action, privacy, surrender and restart gates.

The additive [actual Reaction-to-Combat entry](docs/specs/combat-actual-reaction-combat-entry-v1.md)
authenticates complete direct Reaction closure with separate prefix/lifecycle/Breakdown caller ledgers.
Both owner routes and decline/unavailable/timeout reach certified positive entry18 with CP4/seed1cursor2.
Owned Control composition uses strict Reaction World plus typed suffix; frozen ordinary World writer
remains unchanged. Final Breakdown event/hash/receipt are structural. No public/host/Exercise/paid
activation; fixed-version/CP0 downstream contracts need explicit successors. This entry merged in PR #187.

The private [actual moved-assault successor](docs/specs/combat-actual-moved-assault-v1.md) independently
replays the original creation request and six caller ledgers. Its own Selection/Round/Paid source family
retains the two actual moves, MovementEnd, cycle, receipts and RNG. Commit adds five CP to the moved
attacker's four and three CP to the defender, consumes ammunition once, and draws no random bytes.
Mandatory settlement reaches Reserve Release entry; no-attack and cancelled branches preserve prior
costs. Before fresh debit, all 16,616 selected catalogue records and handler/window/projection capacities
are certified against the same cumulative World. Catalogue projections are isolated support checks.
This successor remains private and merged in PR #188 after review and hosted CI.

The additive [actual moved continuation](docs/specs/combat-actual-moved-continuation-v1.md) authenticates
paid and armed N1 terminals through seven independent ledgers, completes empty Reserve Release with
two System publications, and derives immutable assessment. Original NONE membership, current spent
CP, original MovementEnd, real progress and future duties survive. Safe prospective witnesses remain
separate from Reaction-dependent unsupported witnesses; unsupported capability is never noLegal.
The prospective nextOrdinal2 certificate has executionAvailable=false and no control window. This
private boundary does not accept Repeat/finish or execute another occurrence. It merged as PR #189
and main CI, CodeQL and links passed at 2e18cfebf33a69ea9204fccd96cf7df86a9aa26e.

The additive [actual moved cycle control](docs/specs/combat-actual-moved-cycle-control-v1.md)
uses eight independent ledgers and a current-cycle decision with configuration-bound window-local
clock recovery. Owner finish or admitted System fallback closes the actual ordinal1 occurrence and
reaches same-slot Truck Convoy entry; owner repeat-intent retains that occurrence and creates only
a source-qualified non-executable pending intent. World/RNG, member history, actual progress, target
use and future duties remain intact. N2 complete support and N3 uniform terminal retention laws
are isolated certification; they never manufacture future source ancestry. Actual repeat consumption,
ordinal2 publication/reset and public activation remain separate. N3 merged in PR #190.

The private [actual moved repeat Movement successor](docs/specs/combat-actual-moved-repeat-movement-v1.md)
authenticates the original creation request and eight N3 ancestor ledgers before reading its ninth
Movement ledger. `CampaignCombatActualMovedRepeatMovement` and its codec publish ordinal2 exactly
once from a real pending intent, retaining the old occurrence, target uses and progress as history.
Only current target uses and progress reset at publication; World, CP and RNG do not. Ordinary owner
moves use current geometry and cumulative CP15, with breakoff and incremental excess-CP DP applied
atomically. Accepted-command recovery precedes fresh movement legality checks after grammar/context
validation. The original MovementEnd remains ordinal1; no ordinal2 completion proof is manufactured.
Both paid and armed native paths have reference byte parity across 56 parents, 300 events and 356 cuts.
PR #192 merged at `3a7b626` after independent review and all 3,391 hosted test rows passed.
Post-merge [main CI run 38783352632](https://github.com/dills122/sandtable/actions/runs/38783352632)
verified all 3,391 rows at `3a7b626`, attempt 1. Stop, resolution and completion are not supplied by this
R01 move-only family. Older isolated or differently rooted contracts cannot substitute for these joins.

The separate private [actual moved repeat Movement completion contract](docs/specs/combat-actual-moved-repeat-movement-completion-v1.md)
(R02), implemented by `CampaignCombatActualMovedRepeatMovementCompletion` and its codec,
authenticates all 10 independent ledgers. A genuine zero-move occurrence completes with one owner
event. A positive occurrence requires owner stop, empty System resolution and owner completion,
three events, while preserving World, resources, RNG and history. The historical ordinal1 proof and
receipt-bound ordinal2 proof remain distinct. The terminal enters Breakdown Determination; it does
not execute Breakdown. Local validation passed 325 rows across 20 fresh class processes, and
independent implementation review is complete at `07fac9f`.
[PR #194](https://github.com/dills122/sandtable/pull/194) merged at `121baa5`;
[main CI run 38830848442](https://github.com/dills122/sandtable/actions/runs/38830848442), attempt 1,
verified all 3,716 rows across 26 execution processes. Public ingress, Runner adoption, acceptance of all 72 criteria and
the first release candidate remain open.
