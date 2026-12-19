# Exercise Harness v1 Specification

**Status:** `EXR-TASK-016` remains complete; merged `MOV-TASK-009` extends the compatible Harness v1
contracts through checked non-contact Movement to exact first-side Breakdown Determination. A
post-adoption paired lowest-cost controller instrument is implemented and verified locally.
`ZOR-TASK-006C` activates Reaction in Core; `ZOR-TASK-007A` adds explicit bounded Reaction policies and a 15-child checked Maneuver.
`007B` closes strict Reaction evidence, clean-run equality, and independent review.

**Date:** 2026-08-20

**Roadmap capability:** `EXERCISE-001`

**Rules target:** `cna-1979.1`

**Predecessors:** [Legal Actions v1](legal-actions-v1.md),
[Weather Determination v1](weather-determination-v1.md)

**Technical design:** [Exercise Harness v1](../design/exercise-harness-v1.md)

**Harness v1 boundary:** implementation is complete through `EXR-TASK-016`; final delivery requires
the independent-review gate recorded in PR evidence. Future side-safe export, model controller,
persistence/index, or parallel/distributed work requires separate authorization and does not block
gameplay-engine work

**Delivered engine track:** [Operation-Stage Entry research](../history/foundation-capabilities.md "archived: docs/research/operation-stage-entry-spike.md"),
[specification](operation-stage-entry-v1.md), and
[technical design](../history/foundation-capabilities.md "archived: docs/design/operation-stage-entry-v1.md"), followed by the
[Reserve Designation specification](reserve-designation-v1.md) and
[technical design](../history/foundation-capabilities.md "archived: docs/design/reserve-designation-v1.md"). Movement Foundation Tasks 001-008 provide
the merged authoritative non-contact Movement vertical. Merged `MOV-TASK-009` adopts that public
vertical into checked Exercise/Maneuver evidence without changing Core semantics or existing
Harness contract identities

**Research decisions:**
[capability and replay](../history/foundation-capabilities.md "archived: docs/research/exercise-capability-and-replay-spike.md"),
[evidence artifacts](../history/foundation-capabilities.md "archived: docs/research/exercise-evidence-artifact-spike.md"), and
[reproducibility and pairing](../history/foundation-capabilities.md "archived: docs/research/exercise-reproducibility-and-pairing-spike.md")

## Objective

Create a deterministic local simulation harness that makes one bounded campaign run observable,
reproducible, and diagnosable without creating a second Umpire or weakening fog-of-war boundaries.
One **Exercise** is one run. **Maneuvers** is an ordered collection of Exercises, optionally arranged
as paired variant comparisons.

Version 1 is trusted developer instrumentation. It runs only freshly created synthetic campaigns,
uses the same public legal-action identities and the same internal authoritative execution primitive
as ordinary campaign play, and retains canonical evidence plus separate diagnostics. The original
fixture stops at Organization, the retained Stage Entry fixture stops at Reserve, and the Reserve
Designation fixture accepts 12 actions through two element designations plus completion to
Movement. Under current successor authority, four checked Movement children accept 13 actions and
reach exact first-side Breakdown Determination after zero or one non-triggering moves. Two
Reserve-none children accept one triggering move, open Reaction, and fail closed after 11 actions
until Runner Reaction selection is implemented. Breakdown adjudication and full victory remain
unsupported.

## User-visible demonstration

1. Run the checked-in rules-laboratory Exercise manifest with a declared root seed and artifact root.
2. Receive the finalized bundle path on standard output; failures use stable nonzero exits and
   standard error without exposing secret-bearing authority values.
3. Receive a finalized trusted artifact bundle containing the complete accepted action transcript,
   canonical events, initial/final snapshots, seed ledger, build identity, checks, and summary.
4. See both replay proofs pass: canonical events reconstruct the final snapshot byte-for-byte, and a
   fresh Exercise session re-adjudicates accepted audience/action identities to the same transcript,
   events, and final snapshot.
5. Select compact, forensic, or debug detail without changing accepted actions or canonical
   simulation evidence. Forensic records query/controller/check/proof evidence; debug additionally
   records noncanonical monotonic timings and post-readback artifact trace data.
6. Run a small serial Maneuver and receive deterministic per-Exercise results plus aggregate counts.
7. Run a paired Maneuver whose variants share declared initial conditions and role-specific initial
   random streams, with reporting that makes no claim that streams remain synchronized after paths
   diverge.
8. Introduce an invalid manifest, replay mismatch, invariant failure, interruption, step limit, or
   artifact fault and receive a nonzero process exit. A failed bundle is retained whenever staging
   and safe finalization remain possible; otherwise stderr explicitly reports that no completed
   bundle exists. No expected-failure field can convert such a failure into success.

## Scope and accepted boundary

- V1 is an in-process local developer tool. It adds no HTTP, gRPC, Orleans, Intelligence, model,
  database, or distributed-execution path.
- `Cna.Core` remains the sole owner of authoritative state, validation, rules, RNG, legal actions,
  adjudication, projection, events, and replay semantics.
- An Exercise starts only from Core-owned campaign creation inputs. It cannot attach to, unwrap,
  convert from, or convert into an ordinary `CampaignAuthorityHandle`.
- The Exercise capability is opaque, sealed, non-record, nonserializable, and scoped to fresh
  simulation. It does not authorize resume, activation, arbitrary snapshot import, or production
  campaign export.
- Core owns trusted domain evidence contracts. The runner owns manifests, controller policies,
  orchestration, filesystem artifacts, reports, process exits, and diagnostic telemetry.
- V1 bundles are classified `trusted-authority`. Side-safe export is a later milestone requiring
  physically independent bundles and whole-tree noninterference tests.
- Canonical evidence is byte-stable and clock-free. Human-readable logs, durations, machine facts,
  and stack traces are diagnostics and never participate in replay equality or result identity.
- Exercise artifacts live beneath `artifacts/exercises/`, which the repository already ignores.

## Commands

> **Runnable fixtures after the Breakdown migration.** The `*.v2.json` fixtures and the
> non-Breakdown `*.paired.v1.json` fixtures named in the prose below are frozen historical inputs:
> they are retained byte-for-byte for identity history, and admission now rejects them with
> `manifest-invalid` (exit 2) before any campaign is created
> (`FrozenHistoricalFixtureIsRejectedBeforeCurrentExecution`). The command blocks in this section
> use their current `*.breakdown.v1.json` counterparts, which run against the
> `rules-lab.breakdown.*` setups. Every other `<name>.v2.json` maps to `<name>.breakdown.v1.json`,
> and every `<name>.paired.v1.json` maps to `<name>.paired.breakdown.v1.json`, in the same
> directory. Accepted-action and check counts quoted below describe the historical v2 runs.

The implemented single-Exercise command is:

```text
dotnet run --project src/Cna.ExerciseRunner/Cna.ExerciseRunner.csproj -- \
  exercise run --manifest scenarios/exercises/rules-lab.organization.breakdown.v1.json \
  --artifact-root artifacts/exercises
```

That fixture is explicitly exploratory. A second checked fixture requests the same bounded run as
a clean baseline and therefore fails closed unless the checkout has no tracked or untracked changes:

```text
dotnet run --project src/Cna.ExerciseRunner/Cna.ExerciseRunner.csproj -- \
  exercise run --manifest scenarios/exercises/rules-lab.organization.baseline.breakdown.v1.json \
  --artifact-root artifacts/exercises
```

The checked Stage Entry Exercise and its clean-checkout baseline twin use
`scenarios/exercises/rules-lab.reserve.v2.json` and
`scenarios/exercises/rules-lab.reserve.baseline.v2.json`. They retain the same artifact contract
while accepting nine actions through the explicit-empty Stage Entry path to Reserve.

The checked Reserve Designation Exercise and baseline twin use
`scenarios/exercises/rules-lab.reserve-designation.v2.json` and
`scenarios/exercises/rules-lab.reserve-designation.baseline.v2.json`. The stateless semantic
controller designates both currently eligible elements in ordinal element-ID order, completes
Reserve, and reaches first-side Movement in exactly 12 accepted actions. Both reconstruction and
fresh-session re-adjudication are required to verify.

The controller-policy matrix extends the same closed v2 controller-token field without adding
authority or changing the manifest shape. Its six deterministic policies cross initiative
declaration `act-first`/`act-last` with Reserve selection `none`/`one`/`all`, then fall back to the
stable first-by-action-ID rule at other checkpoints. Initiative selection requires the exact two
declaration candidates. Reserve selection requires one completion candidate and zero or more
designation candidates; designation order is element ID then action ID. `none` completes
immediately, `one` designates exactly once when its accepted-designation count is zero and then
completes, and `all` designates until no candidate remains and then completes.

The runner supplies each pure controller call with only the count of that audience's previously
accepted Reserve-designation actions in the current Exercise. That count is deterministic
controller history, not authoritative campaign state, is incremented only after an accepted
designation, is never serialized into campaign evidence, and cannot bypass legal-action
membership or submission. A checked six-child serial Maneuver must prove every policy reaches the
exact first-side Movement boundary with strict bundle/report readback.

Movement adoption keeps Exercise manifest, `sandtable.maneuver-manifest.v2`, and
`sandtable.exercise-controller-configuration.v2` identities. It adds six tokens:
`act-{first,last}-reserve-{none,one,all}-move-each-once-then-complete`. The Runner-local controller
candidate advanced to v2 for that merge: Reserve designation retained its existing own `elementId`,
and move candidates required own `elementId`, `originLocationId`, and `destinationLocationId`.
The post-adoption cost-sensitivity instrument advances the current trusted candidate to v3: every
move also requires the exact positive public `CostBreakdown.TotalCost`, and non-Movement candidates
cannot carry a cost. Existing v1/v2 candidates reject. Runner-local history records an element only
after its move is accepted; the controller then excludes that element, chooses the declared stable
route or lowest-cost route, and eventually selects the exact advertised completion. The additive
lowest-cost token is
`act-first-reserve-none-move-each-once-by-lowest-cost-then-complete`; it preserves element order,
compares exact rational cost next, and uses destination, origin, then action ID as stable
tie-breakers. Existing controller tokens remain byte- and behavior-compatible, and Core retains its
repeat-move semantics and all authority.

The checked command is:

```text
dotnet run --project src/Cna.ExerciseRunner/Cna.ExerciseRunner.csproj --no-build -- \
  maneuver run --manifest scenarios/maneuvers/rules-lab.movement.serial.breakdown.v1.json \
  --artifact-root artifacts/exercises
```

All six children use public observation-derived actions and ordinary submission. Reserve-one/all
children retain 13 accepted actions/events and 94 passed checks at exact first-side Breakdown
Determination. Reserve-none children retain 11 accepted actions/events, including the first
triggering move, then fail closed when Reaction exposes simultaneous reacting-player and System
audiences. Their failed bundles retain exact partial evidence without claiming replay proofs or a
terminal boundary. Strict semantic readback validates both complete and fail-closed Movement facts
rather than relying only on the aggregate fingerprint.

The manifest's `detail` value is `compact`, `forensic`, or `debug`. Compact retains accepted-step
and completion records. Forensic adds deterministic query candidate counts, controller selection,
ordered checks, proof results/hashes, payload sizing, and progressively assembled context for every
failed in-execution decision. Debug is a strict superset with
noncanonical monotonic operation/phase timings; after manifest-last write and mandatory reader
validation it also prints a structured `trace=` record for artifact finalization/readback timing.
Failed debug runs retain every timing measured before the failure.
No detail tier changes the simulation-evidence subset named by `EXR-022`.

The implemented serial-Maneuver command uses the checked Task 014 serial fixture:

```text
dotnet run --project src/Cna.ExerciseRunner/Cna.ExerciseRunner.csproj -- \
  maneuver run --manifest scenarios/maneuvers/rules-lab.serial.breakdown.v1.json \
  --artifact-root artifacts/exercises
```

The checked `scenarios/maneuvers/rules-lab.stage-entry.serial.v2.json` fixture runs both admitted
synthetic setups through Stage Entry to Reserve and aggregates their reader-validated bundles under
the unchanged `serial-unpaired` report contract.

The optional paired command uses the same CLI grammar with its separate manifest contract:

```text
dotnet run --project src/Cna.ExerciseRunner/Cna.ExerciseRunner.csproj -- \
  maneuver run --manifest scenarios/maneuvers/rules-lab.reserve-policy.paired.breakdown.v1.json \
  --artifact-root artifacts/exercises
```

That checked pair compares `act-first` Reserve `none` and `all` policies from equal declared inputs,
pair identity, initial seed ledger, campaign creation request, build cohort, and canonical initial
snapshot. The arms remain isolated and run baseline then candidate, synchronously and sequentially.

Unknown commands/options, missing values, invalid paths, invalid manifests, and unsupported contract
versions fail before campaign creation with a nonzero exit. CLI spelling may change only before its
golden contract test is accepted; afterward it is versioned user-visible behavior.

### Current serial-Maneuver contract

The current clean-cut identity is `sandtable.maneuver-manifest.v2` in mode `serial-unpaired`. A manifest has this
exact canonical property order and shape; the child objects deliberately match the existing
Exercise manifest except that only the Maneuver owns `rootSeed`:

```json
{"contractVersion":2,"schemeId":"sandtable.maneuver-manifest.v2","maneuverId":"rules-lab.serial","mode":"serial-unpaired","rootSeed":0,"report":{"profile":"trusted-authority"},"exercises":[{"contractVersion":2,"exerciseId":"organization-boundary.first","setupId":"rules-lab.initiative.predetermined","setupHash":"sha256:48ad98fd232f7c7c50d4f925dd83e3de97f2eb48cc6929a17aa1fb172cdbd394","contentPackId":"rules-lab.content.movement-contact.v1","contentHash":"sha256:20cf54f25d752253105877c6139d8db86549759f9dbb80fad873686498f26f5f","scenarioId":"movement-contact-lab","rulesetHash":"0e80a8ba917113b401ea709f9f2a6cd7fb7cfec03b8adbdae978f1b219e141e0","terminalBoundary":"land.position.operation-1.organization","maximumSteps":8,"buildMode":"exploratory","confidentiality":"trusted-authority","detail":"forensic","controllers":{"system":"first-by-action-id","axis":"first-by-action-id","commonwealth":"first-by-action-id"},"assertFailureCategory":null}]}
```

The example uses the current admitted repository identities; implementation updates it if those
versioned identities change. The codec rejects unknown versions/schemes/modes/profiles,
missing/extra/duplicate/out-of-order properties, an empty Exercise list, duplicate Exercise IDs,
any Maneuver ID beginning with reserved synthetic namespace `standalone.`, child `rootSeed` or
`campaignId`, and every shape rejected by the standalone Exercise contract. Array order is
semantic. After full Maneuver admission, entry `N` is materialized as the existing normalized
Exercise manifest with the
Maneuver root seed and receives identity `(maneuverId, exerciseOrdinal=N, pairKey=null,
variant=unpaired)`. Paired keys, variants, and repetitions use the separate Task 015 contract below
rather than permissive v2 fields; neither contract permits child seed overrides.

Admission is all-or-nothing and occurs before the first child starts. Execution then runs exactly
one admitted child at a time in manifest order. A valid identity-matched failed Exercise bundle is
counted as that Exercise's failure and does not stop later entries. Identity matching requires a
seed ledger whose root seed, Maneuver ID, ordinal, and null pair key equal the admitted entry;
only `succeeded`, `failed-executed`, `failed-reconstructed`, and `failed-readjudicated` profiles are
aggregate-eligible. `failed-pre-admission`, `failed-admitted`, and `failed-identified` contain no
ledger and cannot be attributed to a Maneuver child; `failed-summarized` is also ineligible even
when it retains a ledger. These unsupported profiles stop aggregation as an identity failure. The
one non-attribution exception is cancellation observed after the scheduler check but before Core
begin: a successfully reopened `failed-identified` bundle with coordinator exit `cancelled`, exact
admitted manifest/build identity, a cancelled run result, and no ledger makes the current entry and
tail `not-run/cancelled`; it does not fabricate a child outcome. Reader corruption still takes
precedence and stops as `bundle-invalid`. Cancellation stops before the next entry. Any other
missing, invalid, or identity-mismatched completed bundle stops execution because no trusted
aggregate fact exists for that entry; remaining entries are retained as explicit `not-run` records
rather than omitted.

### Task 014 report and completion protocol

One canonical `maneuver-report.json` is the completed Maneuver artifact. It is staged beneath
`<artifact-root>/maneuvers/.partial/<unique-id>/`, durably flushed, moved to exactly one
`succeeded/<unique-id>/` or `failed/<unique-id>/` directory, and strictly reopened before the CLI
prints its path. A completed report directory contains that one regular file and no links,
subdirectories, or unlisted files. Partial and corrupt reports are never claimed as completed and
are not automatically deleted. Child Exercise bundles remain independently finalized evidence.

The report's exact top-level order is `contractVersion`, `schemeId`, `deterministic`,
`reportFingerprint`, `diagnostics`. `schemeId` is `sandtable.maneuver-report.v1` and
`reportFingerprint` is `sha256:` plus lowercase SHA-256 of the exact canonical bytes produced by
serializing the typed `deterministic` object alone. The strict reader reconstructs those bytes,
verifies the fingerprint, rejects noncanonical input, and verifies that directory placement agrees
with deterministic status. Diagnostics are visible and validated but never fingerprint input.

The deterministic object's exact property order is `manifest`, `status`, `counts`,
`terminalCounts`, `failureCounts`, `aggregationFailureCounts`, `entries`. It contains:

- the complete normalized Maneuver manifest;
- overall status: `succeeded`, `exercise-failed`, `aggregation-failed`, or `cancelled`;
- a `counts` object with exact property order `requestedExerciseCount`, `attemptedExerciseCount`,
  `validatedExerciseCount`, `succeededExerciseCount`, `failedExerciseCount`,
  `aggregationFailedExerciseCount`, `notRunExerciseCount`;
- terminal-count entries with exact order `kind`, `positionId`, `victor`, `count`, aggregated and
  ordered by terminal kind then the populated ordinal value;
- Exercise failure-count entries with exact order `category`, `count`, containing every closed
  `ExerciseFailureCategory` in catalog order, including zeros;
- all aggregation categories in fixed order: `completed-bundle-missing`, `bundle-invalid`, and
  `bundle-identity-mismatch`, as `category`, `count` entries including zeros; and
- one entry per manifest ordinal, never fewer, with exact property order `ordinal`, `exerciseId`,
  `variant`, `status`, `terminalOutcome`, `failureCategory`, `aggregationFailureCategory`,
  `notRunReason`, `acceptedStepCount`, `passedCheckCount`, `failedCheckCount`,
  `normalizedManifestSha256`, `seedLedgerSha256`; `variant` is always `unpaired` and status is
  `succeeded`/`failed`/`aggregation-failed`/`not-run`. Terminal outcomes use the existing exact
  `kind`, `positionId`, `victor` shape.

The entry state matrix is normative; `required` hashes use canonical lowercase `sha256:` values and
`count` means a nonnegative JSON integer:

| Entry status | `terminalOutcome` | `failureCategory` | `aggregationFailureCategory` | `notRunReason` | accepted/passed/failed counts | manifest/ledger hashes |
| --- | --- | --- | --- | --- | --- | --- |
| `succeeded` | required | null | null | null | required; failed checks must be zero | both required |
| `failed` | null | required | null | null | all required | both required |
| `aggregation-failed` | null | null | required | null | all null | both null |
| `not-run` | null | null | null | `cancelled` or `aggregation-stopped` | all null | both null |

Only seed-ledger-bearing, semantically validated executed-or-later profiles can produce
`succeeded` or `failed` entries. Terminal-count kind catalog order is exactly `boundary-reached`,
then reserved `victory-reached`; within one kind entries sort by `positionId` or `victor` using
ordinal string order. A `boundary-reached` count requires `positionId` and null `victor`.
Task 014 permits only `boundary-reached`: every successful child outcome and terminal-count entry
must carry the exact admitted child `terminalBoundary`. `victory-reached` is rejected during
semantic bundle readback and cannot appear in a Task 014 entry or terminal count; enabling it
requires the existing reviewed victory-semantics contract gate.

Count invariants are exact: requested equals entry count, attempted plus not-run, and succeeded plus
failed plus aggregation-failed plus not-run; attempted equals validated plus aggregation-failed;
validated equals succeeded plus failed. Terminal counts sum to succeeded, Exercise failure counts
sum to failed, and aggregation-failure counts sum to aggregation-failed. For identity-matched
executed profiles, `acceptedStepCount` is the validated `accepted-actions.jsonl` record count
retained during bundle readback; aggregate-eligible failures before any accepted step use zero,
while aggregation-failed and not-run entries use null.

Every terminal, failure, check, manifest-hash, and seed-ledger fact comes from defensive typed values
or semantically validated record counts retained by one successful `ExerciseBundleReader` call.
The aggregator does not trust its in-memory execution result and does not reread child files after
validation. It requires the retained normalized child manifest to equal the expected materialized
bytes, an exact seed-ledger identity match, and the available build-identity manifest/ruleset/
configuration hashes to match the expected entry before accepting it.
Intended manifest identity may label a missing/corrupt entry, but no unverified bundle outcome is
attributed to that Exercise.

For every aggregate-eligible executed-or-later bundle, reader validation is semantic and
cross-artifact, not merely hash/JSON-shape validation:

- accepted-action and step-evidence records use strict canonical codecs with exact
  version/scheme/property order/types, contiguous zero-based ordinals, stable audience/action/
  campaign values, and one-version receipt continuity;
- accepted-action, canonical-event, and step-evidence record counts are equal; corresponding
  action/step records agree on ordinal, campaign, audience, action, committed state, and position;
  each step event hash matches its canonical event record and the final step snapshot hash matches
  `final-snapshot.json`;
- reconstruction/readjudication expected event, transcript, and final-snapshot hashes recompute
  from retained canonical evidence; `succeeded` requires both proofs verified and terminal,
  reconstruction, and readjudication checks passed;
- for `succeeded`, the run-result outcome must be `BoundaryReached` with `positionId` exactly equal
  to the expected materialized manifest's `terminalBoundary`; canonical deserialization of
  `final-snapshot.json` must yield that same position. With accepted steps, the final step receipt,
  step evidence, and snapshot checkpoint must also yield that position. With zero accepted steps,
  initial and final canonical snapshot bytes must be identical and decode to that position. A
  `VictoryReached` outcome is non-aggregate-eligible in Task 014 even though the shared result codec
  can parse the reserved type;
- aggregate eligibility is closed to `succeeded`, `failed-executed`, `failed-reconstructed`, and
  `failed-readjudicated`. Every completed accepted step has the full passed step-check catalog.
  `failed-executed` has no replay proof, ends with failed check `terminal-boundary` /
  `terminal-boundary-not-reached`, and permits only the following preceding category/check/failure
  combinations: `controller-failed` with `selected-action-membership` /
  `selected-action-not-current`; `no-unique-legal-action` with `active-audience-cardinality` /
  `no-active-audience`; `illegal-action` with `accepted-event-cardinality` / `action-rejected`;
  `invariant-failed` with `authority-query-valid` / (`authority-query-rejected` or
  `authority-query-coordinate-mismatch`), `active-audience-cardinality` /
  `multiple-active-audiences`, `accepted-event-cardinality` / `event-cardinality-mismatch`, or
  `checkpoint-continuity` / (`campaign-mismatch`, `ruleset-mismatch`,
  `state-version-discontinuity`, or `position-mismatch`); and `step-limit-exceeded` or `cancelled`
  with no preceding failed step check. `failed-reconstructed` requires category
  `reconstruction-mismatch`, terminal passed, `history-reconstruction` /
  `reconstruction-mismatch` failed, and one unverified reconstruction proof.
  `failed-readjudicated` requires category `readjudication-mismatch`, terminal and history passed,
  a verified reconstruction proof, `readjudication` / `readjudication-mismatch` failed, and one
  unverified readjudication proof. `succeeded` requires terminal, history, and readjudication passed
  plus verified reconstruction and readjudication proofs. `manifest-invalid` from rejected Core
  begin remains `failed-identified` because no initial snapshot exists, so it has no serialized seed
  ledger and is non-attributable. Every other profile is non-attributable or
  non-aggregate-eligible in Task 014; and
- tests alter each trusted fact, regenerate sizes/hashes and `artifact-manifest.json`, and require
  readback rejection, including changing a successful boundary outcome and fabricating a victory
  outcome, so a rehashed internally contradictory tree cannot become aggregate input.

These checks prove canonical internal consistency under the trusted-developer artifact model; v1
does not claim cryptographic origin/authenticity against an actor who can coherently rewrite every
payload and hash. Signing, remote attestation, and hostile artifact ingestion remain out of scope.

The diagnostics object's exact property order is `elapsedMicroseconds`, `throughput`, `entries`.
Throughput contains `validatedExerciseCount`, then `elapsedMicroseconds`, rather than a floating
value. Each diagnostic entry contains `ordinal`, nullable `elapsedMicroseconds`, nullable
`observedBundlePath`, and nullable `artifactManifestSha256` in that order. An observed path may be
retained for corrupt or mismatched evidence but is never presented as trusted child outcome.
`elapsedMicroseconds` measures admitted Maneuver scheduling through aggregate construction; report
write/readback timing is emitted only in the post-readback command trace to avoid self-rewrite.
Durations, throughput, local paths, staging/final GUIDs, machine/runtime identity, and
artifact-manifest hashes are excluded from `reportFingerprint`.

Overall status precedence is aggregation failure, cancellation, ordinary Exercise failure, then
success. A valid cancelled child is a validated Exercise failure, selects overall `cancelled`, and
marks later entries `not-run` with reason `cancelled`. Aggregation stop marks later entries
`not-run` with reason `aggregation-stopped`. Invalid Maneuver admission creates no child and no
completed Maneuver report. Report-finalization failure creates no completed-report claim; already
finalized child bundles remain available. Cancellation observed after admission but before the next
child starts also writes a cancelled report with that child and its tail marked not-run; it does not
synthesize a cancelled Exercise bundle.

The Maneuver command uses stable process exits: `0` success, `2` manifest/usage invalid, `13` one
or more ordinary Exercise failures, `14` aggregate evidence failure, `11` report artifact failure,
`12` unexpected command failure, and `130` cancellation. Attributable child failure categories stay
lossless in the report rather than being collapsed into more process exit codes. On completion the
CLI prints `exerciseBundle[N]=<path>` in ordinal order for each identity-matched finalized child,
then `report=<path>` and `reportFingerprint=<sha256>`. Failure detail goes to stderr; it never
prints a report or bundle path that did not pass readback.

### Task 015 paired-Maneuver contract and report

Task 015 adds, rather than relaxes, a separate manifest identity:
`sandtable.paired-maneuver-manifest.v1` with mode `serial-paired`. The frozen serial-unpaired v2
codec still rejects every pair, repetition, and variant field. The paired manifest has exact
top-level property order `contractVersion`, `schemeId`, `maneuverId`, `mode`, `rootSeed`, `report`,
`pairs`. Each pair has exact property order `contractVersion`, `pairKey`, `repetition`, `baseline`,
`candidate`; both arm objects use the existing Maneuver child Exercise shape without `rootSeed`,
`campaignId`, `pairKey`, or `variant`.

Pair keys are stable IDs. Repetitions for one key are zero-based, contiguous, and appear in
manifest order. Pair-key/repetition identity and all Exercise IDs are unambiguous; Exercise IDs are
globally unique. The two arms must be identical in contract version, setup/content/scenario/ruleset
identity, terminal boundary, maximum steps, build mode, confidentiality, detail, and failure
assertion. Only Exercise identity and the three closed controller policies may differ. The parent
owns the sole explicit root seed.

For pair repetition `N`, both arms receive exactly
`ExerciseRunIdentity(rootSeed, maneuverId, N, pairKey)`. Baseline runs first and finalizes its own
bundle; only after strict one-read validation does candidate start with a new coordinator request,
new telemetry boundary, and fresh Core Exercise session. No session, controller history, mutable
collection, or telemetry object crosses arms. After candidate readback, aggregation requires:

- byte-identical canonical seed ledgers, including Umpire, every controller role, artifact sampling,
  and diagnostic sampling;
- byte-identical canonical initial snapshots;
- byte-identical canonical `sandtable.exercise-pairing-inputs.v1` creation material containing
  campaign ID, ruleset hash, Umpire seed, setup/content hashes and IDs, and scenario ID; and
- one build cohort: build mode, Git commit/tree/dirty identity, runtime/architecture, ruleset and
  seed scheme, eligibility flags, and ordered executed-artifact identities. Per-arm normalized
  manifest and controller-configuration hashes are intentionally different pair dimensions and
  remain separately validated.

Any mismatch is an aggregate identity failure, never a partial comparison. Cancellation and
ordinary eligible Exercise failures retain the serial scheduler semantics. A comparison is emitted
only when both arm bundles are aggregate-eligible; otherwise the pair record is `incomplete` with
all comparison evidence null.

The paired completed artifact is `paired-maneuver-report.json`, finalized beneath the existing
`maneuvers/.partial|succeeded|failed` transaction tree and strictly reopened before its path is
printed. Its scheme is `sandtable.paired-maneuver-report.v1`. Top-level order remains
`contractVersion`, `schemeId`, `deterministic`, `reportFingerprint`, `diagnostics`; diagnostics are
excluded from the fingerprint. Deterministic order is `manifest`, `status`, `counts`,
`terminalCounts`, `failureCounts`, `aggregationFailureCounts`, `entries`, `comparisons`,
`interpretation`. Entries flatten each pair as baseline then candidate and retain the Task 014
status/nullability matrix with explicit `baseline`/`candidate` variant.

The child Exercise summary and diagnostics `variant` field remains an execution-mode token:
`unpaired` for serial-unpaired children and `paired` for either paired arm. It does not enter
`ExerciseRunIdentity` and does not name the controlled arm. Globally unique child `exerciseId`
values distinguish the bundles; only the parent paired report entry is authoritative for
`baseline` versus `candidate` arm designation.

Each comparison has exact property order `pairKey`, `repetition`, `baselineEntryOrdinal`,
`candidateEntryOrdinal`, `status`, `creationInputsSha256`,
`baselineInitialSnapshotSha256`, `candidateInitialSnapshotSha256`, `seedLedgerSha256`,
`baselineControllerConfigurationSha256`, `candidateControllerConfigurationSha256`,
`baselineAcceptedActions`, `candidateAcceptedActions`, `firstDivergence`,
`acceptedStepCountDelta`, `terminalOutcomeEqual`, `failureCategoryEqual`. A `compared` record
requires every field after `status`; an `incomplete` record requires them all null. Each retained
accepted-action identity has exact property order `stepOrdinal`, `audience`, `actionId`, is
zero-based and contiguous, and reconciles with its arm entry count. First divergence is recomputed
on strict readback as the lowest retained transcript ordinal whose audience/action ID differs,
including one arm ending before the other; it is `none` only when both complete retained
accepted-action transcripts match. The creation-input hash is recomputed from the embedded paired
manifest, the two initial-snapshot commitments must be equal, and the delta is candidate accepted
steps minus baseline accepted steps.

Every paired report carries this fixed interpretation:

> Paired by identical declared initial conditions and initial RNG streams. Action trajectories and
> subsequent random consumption may diverge after the first differing choice. This report is
> descriptive only and makes no causal, statistical-significance, gameplay-balance, or
> synchronized-post-divergence claim.

The paired reader rejects missing, extra, duplicate, reordered, contradictory,
fingerprint-mismatched, noncanonical, misplaced, linked, or extra-file artifacts. It does not make
a causal, statistical, balance, confidence, common-random-number-after-divergence, or gameplay
recommendation claim.

## Functional requirements

| ID | Requirement |
| --- | --- |
| `EXR-001` | One Exercise is one deterministic, bounded simulation from fresh Core creation inputs to one declared successful domain terminal outcome or one unconditional failure. One Maneuver is an ordered collection of Exercise specifications. |
| `EXR-002` | Core exposes a dedicated Exercise-only session in a clearly isolated public namespace. The session is minted only from admitted creation inputs, is non-convertible to ordinary authority handles, and exposes no general snapshot import/export or resume capability. |
| `EXR-003` | Ordinary campaign creation and Exercise start share one internal creation primitive. Ordinary action submission and Exercise action submission share one internal membership-validation, command-mapping, adjudication, exact-one-event v1 validation, and projection primitive. The primitive checks event cardinality and never truncates an unchecked collection. No runner code reimplements rules or mutates authority. |
| `EXR-004` | Exercise query uses the existing legal-action generation semantics. Submission identifies the exact current audience and action ID; Core re-derives current membership before executing it. Rejected probes create no event, no successor session, and no random/state change. |
| `EXR-005` | An accepted Exercise step returns a successor Exercise session and defensive-copy canonical evidence sufficient to retain the accepted action identity, emitted event bytes, and resulting checkpoint. No runner-facing type exposes mutable Core authority. |
| `EXR-006` | The checked-in first Exercise uses an admitted rules-laboratory setup and succeeds only on exact boundary `land.position.operation-1.organization`. Future full-game success uses a distinct `VictoryReached` outcome only after Core implements victory. |
| `EXR-007` | Successful domain outcomes are a closed type containing only `BoundaryReached(positionId)` and the future `VictoryReached(victor)` shape. Invalid manifests, illegal/no actions, invariant failures, replay mismatches, step limits, cancellation/interruption, artifact failures, controller failures, and unexpected exceptions are closed failure categories and always fail the Exercise and process. |
| `EXR-008` | The manifest cannot declare any failure category as expected success. Negative testing asserts an exact failure category while the containing Exercise remains failed and the command remains nonzero. |
| `EXR-009` | Every completed successful Exercise proves history reconstruction by replaying its canonical events inside Core and comparing the reconstructed final canonical snapshot bytes with the recorded final snapshot bytes. |
| `EXR-010` | Every completed successful Exercise proves re-adjudication by starting a second fresh Exercise session with identical creation inputs and seed ledger, then submitting the recorded accepted audience/action IDs. Canonical accepted-action transcript, events, and final snapshot bytes must all match. |
| `EXR-011` | Canonical evidence uses explicit versioned `Utf8JsonWriter` codecs, fixed property ordering, ordinal collection ordering, UTF-8 without BOM, and LF framing. JSONL files contain one canonical JSON value followed by one LF per record. Canonical bytes contain no timestamps, elapsed time, local paths, machine identity, stack traces, or locale-sensitive values. |
| `EXR-012` | A successful trusted v1 bundle contains the admitted normalized manifest, build identity, run result, accepted actions, canonical events, step evidence, initial/final snapshots, both replay proofs, invariant/check results, seed ledger, machine and Markdown summaries, optional diagnostics, and an `artifact-manifest.json` written last. A failed-bundle profile requires the failed run result, checks, and every stage artifact safely available; the normalized manifest exists only after admission and execution/replay artifacts only after those stages. |
| `EXR-013` | Bundle writing is path-confined and rejects absolute paths, traversal, symlink escapes, and duplicate normalized paths. It stages on the destination volume under `.partial`, durably flushes payloads and `run-result.json` before writing/flushing the manifest last, then moves to `succeeded` or `failed`. `run-result.status` is the sole bundle-state authority. A reader trusts only final-directory bundles whose status, manifest profile, schemas, sizes, and hashes all validate. Rename alone is not proof of success. |
| `EXR-014` | Interrupted/incomplete `.partial` bundles are never reported as completed and are not deleted automatically in v1. A failed final bundle is retained when safe finalization succeeds. Failure before staging, or an artifact fault that prevents safe finalization, returns nonzero plus explicit stderr and makes no completed-bundle claim. |
| `EXR-015` | Confidentiality and detail are separate closed axes. V1 supports `trusted-authority` confidentiality with `compact`, `forensic`, or `debug` diagnostics. Classification is derived across every file, error, report, manifest, filename, count, and hash; callers cannot downgrade it. |
| `EXR-016` | Side-safe export is deferred until Axis and Commonwealth bundles are physically independent, have independent manifests, and pass whole-tree opponent-change noninterference tests. V1 exposes no flag whose name implies public or side-safe trusted bundles. |
| `EXR-017` | Seed derivation contract `sandtable.exercise-seeds.v1` hashes fixed canonical material in this order: `contractVersion`, `schemeId`, numeric unsigned-64 `rootSeed`, `maneuverId`, nonnegative `exerciseOrdinal`, nullable `pairKey`, `domain`, and nullable `role`; the derived seed is the first eight digest bytes interpreted unsigned big-endian. Standalone runs use canonical Maneuver ID `standalone.<exercise-id>` and ordinal 0. In a Maneuver, its root seed is authoritative and child entries cannot override it. Paired variants share pair key and pair-local exercise ordinal. Every derivation is recorded in a seed ledger. |
| `EXR-018` | Campaign ID is deterministically derived by versioned canonical SHA-256 material from Maneuver/standalone ID, pair key, and pair-local exercise ordinal, excluding variant/controller identity. Paired variants therefore use byte-identical creation inputs and identical initial role/domain streams. Reports state that trajectories and random consumption may diverge and make no causal, balance, significance, or synchronized-stream claim. |
| `EXR-019` | A baseline-eligible run requires empty `git status --porcelain=v1 -z --untracked-files=all`, resolved HEAD commit/tree identity, executed assembly hashes, ruleset/configuration hashes, runtime identity, manifest hash, and seed ledger. Detached HEAD is valid when commit/tree resolve exactly. If any required identity cannot be captured or verified, a requested baseline run fails before simulation. |
| `EXR-020` | Dirty worktrees may run only as explicit exploratory runs. They record HEAD, dirty status, a hash of the raw NUL-delimited porcelain bytes, and executed assembly hashes, and are labeled nonbaseline and nonreproducible. The harness never automatically captures patch content or untracked files. |
| `EXR-021` | V1 Maneuvers execute serially in manifest order. Aggregate reports derive only from validated per-Exercise bundles, separate deterministic counts/outcomes from nondeterministic duration data, and preserve individual failure categories. |
| `EXR-022` | Structured diagnostics correlate Maneuver ID, Exercise ID, variant, step ordinal, campaign/state/position, audience, action ID, and check name. Secret-bearing authority values are not written to console by default. Changing diagnostic detail changes its normalized manifest/build/artifact identity by design, but cannot alter action selection or the simulation-evidence subset: accepted actions, events, step evidence, snapshots, seeds, checks, and replay proofs. |
| `EXR-023` | Manifests, results, evidence, seeds, proofs, and artifact manifests carry explicit contract/scheme versions. Readers reject unknown versions, missing/duplicate/extra required properties, invalid enum values, noncanonical paths, hash mismatches, and contradictory status/outcome combinations. |
| `EXR-024` | The checked-in fixture and all examples are repository-synthetic, deterministic, bounded by an explicit maximum step count, and contain no remote dependency. No unspecified legal-action selection is permitted: a controller policy must select a unique current action or fail. |
| `EXR-025` | At each nonterminal step the runner queries `system`, `axis`, and `commonwealth` in that fixed order and requires all queries to succeed. Ordinary policies require exactly one audience with a nonempty set; zero is `NoUniqueLegalAction` and multiple is `InvariantFailed`. Explicit ZOR `reaction-*` policies additionally admit exactly one reacting player alongside the exact System unavailable/timeout pair, or a sole System no-eligible-reactor close. The player set contains only Reaction moves and exactly one decline or participant completion. Named System policy selects its reason-specific close when applicable; otherwise the reacting policy selects one current player action. Malformed Reaction shapes fail closed. This bounded arbitration does not add simultaneous-action scheduling. |
| `EXR-026` | Check contract `sandtable.exercise-checks.v1` is an ordered closed catalog: authority-query validity, active-audience cardinality, selected-action membership, accepted-event cardinality, checkpoint continuity, exact terminal boundary, history reconstruction, and re-adjudication. Each result records contract version, check ID, scope/step, and pass/fail; required failures cannot be waived. |
| `EXR-027` | Movement policies may retain only Runner-local accepted own-element IDs needed for bounded selection; explicit Reaction policies additionally retain accepted move counts for the current episode and completion counts for the current window. Every selected move and completion must be a current observation-derived public candidate submitted through the ordinary membership-checked path. Successful Movement evidence must bind exact event, Reserve, move, CP/ledger, terminal, reconstruction, and re-adjudication semantics; aggregate counts or fingerprints alone are insufficient. |

## Non-functional requirements

| ID | Requirement |
| --- | --- |
| `EXR-NFR-001` | Repeating a clean baseline Exercise with the same executable identities, manifest, and root seed produces byte-identical canonical evidence and proof files. Diagnostics and wall-clock timing are excluded from that equality. |
| `EXR-NFR-002` | The runner propagates cancellation, returns stable nonzero exits for all failure categories, and retains the most complete safely finalized failure evidence available. |
| `EXR-NFR-003` | Core capability/type-graph tests prove the Exercise session cannot expose or convert to ordinary authority, mutable snapshots, commands, contexts, random state, or unrestricted replay APIs. |
| `EXR-NFR-004` | New serializers have golden-byte, strict-reader, culture, collection-order, and round-trip tests. Artifact tests cover traversal, symlinks where supported, corruption, partial bundles, failure finalization, and manifest-last validation. |
| `EXR-NFR-005` | New code passes repository analyzers, formatting, Release build, and the complete Microsoft.Testing.Platform suite with no warnings or skipped acceptance tests. |

## Contract and compatibility policy

Exercise contracts begin at version 1 and do not change existing campaign event, snapshot, action,
observation, or ruleset versions merely to expose evidence. The implementation extends existing
internal canonical writers or adds dedicated wrapper codecs without changing their established
bytes. If sharing the creation/action primitive reveals an unavoidable existing-contract change,
implementation stops for a reviewed spec amendment before changing bytes or versions.

Within Exercise v1, adding a required property, changing canonical order/framing, seed material,
path semantics, terminal classification, or equality definition requires a new contract or scheme
version and golden fixtures. Readers reject unknown future versions rather than guessing.

## Project structure

```text
src/Cna.Core/
  Exercises/                  # capability, trusted evidence, Core replay proofs
src/Cna.ExerciseRunner/
  Commands/                   # CLI parsing and exit mapping
  Controllers/                # deterministic action selection policies
  Execution/                  # Exercise/Maneuver orchestration
  Artifacts/                  # transactional writer/reader and reports
tests/Cna.Core.Tests/
  Exercises/                  # authority parity, capability, evidence, replay
tests/Cna.ExerciseRunner.Tests/
  Commands/ Execution/ Artifacts/
scenarios/exercises/          # checked-in single-run manifests
scenarios/maneuvers/          # checked-in serial-unpaired and serial-paired manifests
artifacts/exercises/          # ignored generated output
```

The exact file split follows the small delivery tasks in the technical design. New projects are
added to `Sandtable.slnx`; the runner is not added to AppHost and no production service references it.

## Code-style exemplar

Closed results make success and failure impossible to conflate:

```csharp
public abstract record ExerciseCompletion;

public sealed record ExerciseSucceeded(ExerciseTerminalOutcome Outcome) : ExerciseCompletion;

public sealed record ExerciseFailed(ExerciseFailure Failure) : ExerciseCompletion;
```

Concrete terminal and failure types are closed, validated values; they are not caller-provided
strings or a boolean plus optional reason. Production names may vary, but the type separation and
exhaustive exit mapping are required.

## Testing strategy

- Write focused failing tests before each behavior change.
- Prove ordinary creation/submission and Exercise creation/submission produce the same canonical
  event and successor checkpoint through one shared internal primitive.
- Use seeded RNG, fake diagnostic clocks where needed, temporary directories, and in-process Core.
- Use golden canonical bytes and corrupt-one-field tables for strict contracts.
- Test history reconstruction and re-adjudication independently; neither proof substitutes for the
  other.
- Test failure categories as failures, including negative-test manifests.
- Test artifact crash states through writer failpoints around payload, status, manifest, flush, and
  move boundaries; readers must reject every incomplete/corrupt state.
- Test repeated clean runs after normalizing only explicitly diagnostic files.
- Defer side-safe claims until whole-bundle noninterference tests vary opponent-only facts and compare
  the entire independent export tree.

Exact project commands after implementation:

```text
dotnet test --project tests/Cna.Core.Tests/Cna.Core.Tests.csproj --no-build
dotnet test --project tests/Cna.ExerciseRunner.Tests/Cna.ExerciseRunner.Tests.csproj --no-build
just check
```

## Acceptance scenarios

| ID | Scenario | Expected evidence |
| --- | --- | --- |
| `EXR-AC-001` | Run the checked-in Organization-boundary Exercise twice from a clean identical build into separate artifact roots | Both succeed at the exact boundary; canonical evidence, seeds, and proofs are byte-identical. Artifact-manifest entries for canonical files match; diagnostic entries and durations may differ. |
| `EXR-AC-002` | Compare ordinary and Exercise creation plus every accepted action in the fixture | Canonical event bytes and successor checkpoints match at each step, proving the shared primitives have no semantic fork. |
| `EXR-AC-003` | Reflect and compile against the Exercise capability | It cannot be created except from fresh admitted inputs, converted to/from an authority handle, serialized, resumed, or used to expose arbitrary production authority. |
| `EXR-AC-004` | Complete one Exercise and independently run both replay proofs | Reconstruction final snapshot matches exactly; re-adjudication transcript, events, and final snapshot match exactly. Each proof reports its own contract and checks. |
| `EXR-AC-005` | Trigger each failure family, including an exact expected negative-test category | Result remains failed, bundle status is failed when safely finalizable, and process exit is nonzero. An expected exact category affects the assertion report only. |
| `EXR-AC-006` | Interrupt/fault the writer at each lifecycle boundary and corrupt each finalized artifact class | No partial/corrupt bundle is accepted as complete; valid failed bundles remain inspectable; manifest-last/hash validation detects corruption; faults that prevent staging/finalization return nonzero and explicitly claim no completed bundle. |
| `EXR-AC-007` | Attempt traversal, absolute, duplicate-normalized, and symlink-escape paths | Writer rejects before escape and writes nothing outside its unique staging root. |
| `EXR-AC-008` | Request baseline from clean attached/detached HEAD, dirty, unavailable-Git, and identity-mismatch states | Both clean resolvable HEAD forms start as baseline; dirty explicit exploration is labeled nonbaseline/nonreproducible; unavailable/mismatched identity fails closed. |
| `EXR-AC-009` | Run a serial Maneuver with success and failure fixtures | Execution order and deterministic aggregate counts are stable; one failure cannot be averaged away or relabeled success. |
| `EXR-AC-010` | Run paired variants with the same root seed | Derived campaign IDs, complete creation inputs, and initial per-role/domain seeds match; ledgers show domain separation and reports include the required post-divergence limitation. |
| `EXR-AC-011` | Enable compact, forensic, and debug detail for otherwise identical simulation inputs | Action selection and the simulation-evidence subset—accepted actions, events, step evidence, snapshots, seeds, checks, and replay proofs—remain byte-identical. The normalized manifest, build identity, diagnostics, summaries, and artifact manifest may differ because detail is an explicit identity-bearing input; all outputs remain trusted-authority. |
| `EXR-AC-012` | Feed unknown versions, extra/missing/duplicate properties, invalid paths/enums, contradictory outcomes, and hash mismatches to readers | Every invalid contract is rejected deterministically with no partial trusted result. |
| `EXR-AC-013` | Inspect checked-in docs, roadmap, project map, and terminology after implementation | `README.md`, roadmap, `tech-design.md`, `naming-overview.md`, solution/project map, commands, contracts, and implemented milestone agree. |
| `EXR-AC-014` | Query all three audiences at each current nonterminal checkpoint, plus test-only zero-active and multi-active fixtures | Query order is fixed; ordinary policies require exactly one active audience, with zero failing `NoUniqueLegalAction` and multiple failing the named invariant. Explicit Reaction policies accept only the bounded shape in `EXR-025`; missing, mixed, or extra kinds fail closed, and valid player/System paths select exactly one current action. |
| `EXR-AC-015` | Exercise every check in `sandtable.exercise-checks.v1` and vary caller/culture/order inputs | Check order, IDs, scope, bytes, and failure mapping match goldens; every required failed check fails the Exercise and cannot be waived. |
| `EXR-AC-016` | Run the checked controller-policy matrix across `act-first`/`act-last` and Reserve `none`/`one`/`all` | All six children select only current legal actions, reach first-side Movement in exactly 10/11/12 accepted actions by Reserve policy, retain zero/one/two Reserve-I designations, reconstruct and re-adjudicate exactly, and aggregate through strict readback. |
| `EXR-AC-017` | Run the checked Movement Maneuver across `act-first`/`act-last` and Reserve `none`/`one`/`all` | All six children select current observation-derived actions through ordinary submission. Under successor Reaction authority, Reserve-one/all reach Breakdown in 13 actions with exact reconstruction/re-adjudication; Reserve-none retain 11 accepted actions including one triggering move, then fail closed with `InvariantFailed`, no terminal claim, and no replay proof. Strict tamper-resistant bundle/report readback accepts both complete and partial evidence, and aggregate status/counts identify exactly four successes and two failures. |

## Delivery boundaries

### Always

- Preserve Core as sole authority and reuse shared internal creation/action primitives.
- Keep canonical evidence and diagnostic telemetry separate.
- Fail closed for baseline identity, artifacts, replay, invariants, and unsupported contracts.
- Record every deferred claim honestly and keep trusted output visibly classified.
- Update tests and the three repository-wide design documents with implementation changes.

### Ask before changing

- Existing campaign/event/snapshot/action/observation canonical bytes or version numbers.
- The exact terminal boundary or addition of victory semantics.
- Any public network/service adapter, persistent database, model-backed controller, or CI gate.
- Enabling side-safe/public exports or automated patch/source capture.
- Parallel/distributed Maneuvers or statistical/causal claims.

### Never in v1

- Accept an ordinary authority handle, arbitrary snapshot, or persisted production campaign as an
  Exercise start.
- Reimplement adjudication, legal-action generation, RNG, projection, or validation in the runner.
- Send hidden opposing state to Intelligence or claim trusted bundles are side-safe.
- Turn an expected defect/failure into process success.
- Include timestamps, durations, local paths, or machine identity in canonical evidence.
- Trust a bundle based only on directory name or rename success.

## Explicit non-goals

- Full campaign completion, victory evaluation, balance conclusions, or performance thresholds.
- Model/LLM controllers, remote providers, asynchronous decisions, or fallback evaluation.
- Orleans grains, AppHost orchestration, distributed or parallel execution.
- SQLite/ReplayDB, dashboards, Maproom visualization, artifact upload, or permanent archives.
- Mid-campaign resume, production replay activation, snapshot import, or mutation debugging APIs.
- Public/Axis/Commonwealth bundle export in the first runnable increment.
- Causal inference, significance testing, paired-stream synchronization after divergent choices.

## Success criteria

`EXERCISE-001` is complete only when all `EXR-AC-*` scenarios pass, both replay proofs are retained,
artifact failure modes fail closed, clean reproducibility is demonstrated, the checked-in Exercise
and Maneuver are runnable with the documented commands, the full repository gate passes, and the
repository-wide documents describe implemented—not planned—behavior accurately.

## Current implementation and Task 016 closeout evidence

Tasks 014, 014J, and 015 are merged in the repository baseline through PR #73. Their retained
implementation evidence includes warning-free builds, complete focused and solution suites,
strict serial and paired readers, repeated deterministic fingerprints, `just check`, and
independent review. Task 016 re-runs the checked single-Exercise, serial-unpaired two-setup,
six-policy controller-matrix, and serial-paired commands from the clean PR-73 checkout. Every child
bundle and parent report is printed only after strict readback; the paired run retains the required
equal-initial-evidence checks and descriptive limitation.

The Task 016 repository gate is `git diff --check`, local Markdown link/ID trace validation,
`dotnet test --project tests/Cna.ExerciseRunner.Tests/Cna.ExerciseRunner.Tests.csproj --no-build`
(347/347 passed), and `just check` (format clean, build 0 warnings/0 errors, 946/946 solution tests
passed with 0 skipped), followed by a fresh-context independent review of the six-document diff.
No remote provider, performance threshold, gameplay-balance conclusion, or unimplemented Movement
behavior participates in this evidence.

`MOV-TASK-009` adds the checked Movement fixture and the retained
[Movement Simulator Trajectories](../history/foundation-capabilities.md "archived: docs/research/simulator-movement-trajectories.md") study. Its current
pre-Reaction aggregate fingerprint was
`sha256:c1c20270dcd3402886931c28851bea7f23cd1e0778b45f94c43d85ed01d41c4b`, reconfirmed by two clean
CLI executions into separate artifact roots before successor activation. Current fail-closed
aggregate fingerprint is
`sha256:e0c0c0e7dcdaf5125d1b255a8796e92b4b22f531fe550e95abcfd42815354523`.
PR #78 merged Task 009 on 2026-08-30.

The follow-on [Movement Cost Sensitivity](../history/foundation-capabilities.md "archived: docs/research/simulator-movement-cost-sensitivity.md") study
uses the separate paired v1 contract to compare the unchanged stable-route controller with the
additive lowest-public-cost controller from equal initial conditions. Under successor authority,
the stable-route arm opens Reaction after its cost-8 move and fails closed after 11 actions; the
lowest-cost arm avoids that trigger and reaches Breakdown in 13 actions after cost-1/2 and cost-1
moves. Two fresh CLI runs retain parent fingerprint
`sha256:6a61e195d8c3eda656ff04b1b80e1ddbd2dd5e5ca56d194b71eedb74c69ada8b`.
This is deterministic controller-sensitivity evidence only, not a balance or recommendation claim.

Post-adoption trusted-evidence hardening also proves that initial and final snapshots are decoded by
Core's complete current snapshot/world contract before any executed-or-later success or failure
profile is trusted. Rehashed `world:{}` and `world:{"contractVersion":2}` cases reject through the
public reader, including a failed-reconstruction bundle with internally consistent dependent hashes
and proof fields.

## Change control

There are no architecture-blocking open questions for Harness v1. Future public type or file-name
changes within `Cna.Core.Exercises` must preserve the delivered capability boundaries, contracts,
and acceptance criteria. Any material change requires a spec amendment and review before
implementation.

## Amendment A-023A: first-cycle Combat checkpoints (DRAFT for owner review)

Owner ruling, 2026-11-21 (Task 023 option A, relayed). This is an interim, test-harness-only amendment.
It is not Combat activation or certification, and it does not implement CMB-CON-006. The occurrence
terminal and the B2 child-evidence format remain the planned Task 023. Scoping is in PR #482
(`docs-archive-2026-12-19:docs/work/plans/2026-11-21-task-023-runner-combat-bundle-scoping.md`).

- **Legal-action surface.** The Runner always uses `CampaignExercises.QueryWithCombat`/
  `SubmitWithCombat`. These are identical to `Query`/`Submit` outside first-cycle Combat, so no
  manifest field is needed and no checked manifest changes (Q9: always on).
- **Final checkpoint.** `final-snapshot.json` holds the final step's Core checkpoint bytes.
  - A campaign snapshot V11 is still decoded by Core's public reader, as above.
  - Any other checkpoint, such as a Combat state document, has no Core reader. It is trusted only if
    replaying the bundle's canonical events through Core, from the admitted creation, reproduces
    those exact bytes. Its position and versions are taken from that replayed checkpoint.
  - This replaces the "canonical deserialization of `final-snapshot.json`" and "decoded by Core's
    complete current snapshot/world contract" requirements for such checkpoints only.
- **Combat event records.** A closed allowlist of first-cycle Combat event types is accepted as
  canonical JSON carrying `contractVersion`, `campaignId` and `priorStateVersion`. Their bytes are
  authenticated only by the authoritative replay. They carry no decoded position: action/step
  positions are checked against the receipt and replay instead. A bundle containing any such record
  must reconstruct, or it is rejected.
- **Second player's phase (022D).** The same rule covers the second player's phase after the
  first side's Cycle Control Finish. Its offers are the Host-adapter drafts the unchanged trusted step
  accepts, and its event types join the same allowlist. That phase runs Truck Convoy and post-Combat
  passes, second-side Reserve, Movement and Breakdown, second-side Selection, and the no-attack
  completion after a finish. A second-side assault has no Core continuation past its Selection, and
  the second side's no-attack completion opens no Reserve Release. Both are empty frontiers, as on the
  Host.
- **Unchanged.** Every other EXR rule is unchanged: manifest-last publication, proofs, readjudication,
  the check catalog and failure profiles. A position-only terminal still applies. Inside Combat
  some positions repeat (for example, Anti Armor and the assault result share `combat.close-assault`),
  so the first-cycle loop terminates at the unique `truck-convoy-movement` position.
