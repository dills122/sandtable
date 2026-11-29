# Engineering hardening register — November 2026

Evidence cut: November 29, 2026. [Tracking issue #733](https://github.com/dills122/sandtable/issues/733)
links the seven open work items below. This is a dated engineering review, not another delivery
ledger or authorization to implement the proposals. Owner lanes, acceptance gates and scheduling
priorities below are recommendations; the issues and [roadmap](../roadmap/pre-alpha-roadmap.md)
remain the live trackers. P0 denotes immediate reliability/authority or release-blocking work;
P1 denotes high-value follow-up with an explicit sequencing gate.

## 1. Single-source legality — [#726](https://github.com/dills122/sandtable/issues/726)

- **Problem:** Owner-visible offer derivation and authoritative submission validators encode the
  same legality separately. New occurrences and rules can advertise choices the engine rejects.
- **Evidence:** #726 records the repeated fixes #659, #661, #662, #719 and the #704/#707 and
  #718/#720 issue/PR pairs. #705's 20-seed Wells smoke found that initial and second Movement
  advertised friendly overstacking; #707 repaired the shared predicate, and #720 extended it to
  Repeat Movement. #716 records advertised Reaction refusals; #725 records a successor-turn
  Movement offer that can reach unsupported Reaction handling (#724, #682). #655 is the related
  later-stage Reaction implementation gap. These are not reasons to weaken validators.
- **Proposed fix:** Inventory every offer builder and corresponding validator (Movement, second,
  Repeat and later-stage Movement, Reaction, Cycle Control and selection). Add a CI property
  invariant over sampled states from all synthetic variants and both Wells setups. Derive offers
  from shared legality predicates, following the existing V7 stack and D6 reactor-window patterns.
- **Acceptance:** Every advertised ref is accepted from its matching unchanged opening state, or
  explicitly marked unsupported; both seats, negative/stale submissions and cold replay covered.
  Movement, Reaction and Cycle Control share predicates; concealed opposing state never leaks
  through owner discovery. Written inventory and invariant run in CI.
- **Owner-lane suggestion:** Core authority/legality, with Host discovery and test owners.
- **Priority / when:** P0. Start the invariant and inventory now; coordinate shared-predicate
  changes with #725/#655 and the Turn 2–3 executor lane, before expanding supported play.

## 2. Hot-file decomposition and S6c — [#727](https://github.com/dills122/sandtable/issues/727)

- **Problem:** Flat dispatch and occurrence storage are improved, but `CampaignExercises.cs`
  (~12,300 lines at review), `ExerciseSession.cs` (~2,400), `CampaignHostAdapter.cs` and the journal
  partials remain large, conflict-prone files. There are still 52 compatibility `PendingDecision`
  subtypes (47 observable, five shadowed).
- **Evidence:** The [cursor spike](plans/2026-11-24-pending-from-cursor-spike.md) was feasibility,
  not a complete proof. Executor PRs #692/#694 moved pending/checkpoint dispatch to typed keys;
  #695–#698 and #700 migrated occurrence storage; #703/#710 and #708/#709/#717 migrated typed
  consumers, ownership selection and Host command builders. #700 and #710 inventory remaining
  compatibility references; #717 explicitly leaves S6c and legacy first-side runtime storage open.
- **Proposed fix:** Delete the subtype declarations, name/exception projection and obsolete
  constructors (S6c); convert reflection pins to key-based parity. Move remaining legacy first-side
  runtime fields onto the store. Decompose the hot files into focused mechanic/occurrence types
  behind the typed key and ownership selector, without combining this with new rules.
- **Acceptance:** No remaining production compatibility projection; parity for the 47 observable
  and five shadowed cases is preserved, not weakened. Exact canonical history, snapshots, keys,
  discovery and Host command/receipt bytes match under the permanent harness (#728). Focused
  types respect existing authority and replay boundaries.
- **Owner-lane suggestion:** Single Core executor owner; coordinate Host/journal changes serially.
- **Priority / when:** P1. Establish #728 first; schedule after Turn 3 plays end to end so this does
  not compete for the current hot-file lane.

## 3. Permanent differential and golden-history harness — [#728](https://github.com/dills122/sandtable/issues/728)

- **Problem:** Permanent parity tests exist, but the broader byte-identical capture proof used by
  executor workers is temporary scratch-worktree instrumentation, not a reproducible CI tool.
- **Evidence:** #694 captured 25 distinct persisted history manifests / 1,735 prefixes; #695
  established the raw-record fingerprint. #710 identified three coalesced stream addresses and
  extended coverage to 28 exact histories / 1,969 prefixes. #717 matched 3,631 historical raw
  records and 7,876 both-seat/both-mode discovery and observation records; it also checked
  System builder probes and persisted commands. The old archive was cleared, so S7c recovered
  the hook from a predecessor transcript. The hook and proof archives in session `sandtable-136`
  (`executor-s7c-capture-hook-source.tar.gz`, `executor-s7c-differential-proof.tar.gz`) are not
  committed tooling. S7c's native reviewer did not independently rerun that capture.
- **Proposed fix:** Commit a test-only capture tool under `tests/` or `tools/`, a corpus manifest with
  exact stream addresses, and a documented baseline-main versus branch capture/diff procedure.
  Add a nightly or label-triggered CI comparison.
- **Acceptance:** A contributor and CI can reproduce the same corpus live and cold, both seats,
  comparing keys, checkpoints, canonical event/snapshot/reconstruction evidence, discovery,
  observation and applicable builder command/receipt bytes. Pin fingerprints only for genuinely
  stable surfaces: historical raw `bc53b28df9720fe192958ae16e81cd23264bec67e2f498ffdb95e62c7cdb968f`,
  seat `dc365137706a1f6d7c7d63d66c88dd5c6edf9893d9ebe06adc298c9365bfe32a` (#717). Report intentional
  differences explicitly; fail on unexplained drift or missing records.
- **Owner-lane suggestion:** Core/Host test tooling and CI, independent of production hot files.
- **Priority / when:** P0. Recover archives and make the proof durable now, before S6c and further
  structural migrations; introduce the long-running gate separately from fast checks.

## 4. Save compatibility — [#729](https://github.com/dills122/sandtable/issues/729)

- **Problem:** Pin-only decisions were made on the assumption that nothing ships and affected
  journals are not retained. That does not constitute a compatibility policy for player saves.
- **Evidence:** D-B #654 introduced versioned V58 Stage 2+ Reserve bytes but relaxed runtime ledger
  validation. #718/#720 changed the V28 Repeat first-witness cut for previously invalid offers:
  existing unaffected pins pass, but affected old histories no longer replay byte-identically.
  #720 records the owner-selected pin-only exception. #729 also identifies native Reaction D6
  refusal and Turn 2 successor contracts (#682; related #655/#725).
- **Proposed fix:** Inventory explicit compatibility notes, pin-only decisions and no-retained-journal
  assumptions. Define build-pinned saves (clear incompatible-build rejection) versus supported
  versioned migrations, and bind version/fidelity profile identity to creation evidence. Make
  future canonical byte changes explicitly versioned rather than silently reinterpreting history.
- **Acceptance:** Owner-approved policy and migration/rejection tests for historical saves; CI
  detects changes to existing event canonical bytes without a version change. Exceptions are
  inventoried and resolved before any preview retaining saves.
- **Owner-lane suggestion:** Core contracts, Archives/Host persistence and release owner.
- **Priority / when:** P0 release gate. Inventory now; settle policy before the next save-affecting
  migrations and before any Technical Preview retaining saves.

## 5. Replay cost and long-game capacity — [#730](https://github.com/dills122/sandtable/issues/730)

- **Problem:** Every call still loads, validates and replays the full prefix; short-game performance
  gains do not bound the cost of long games.
- **Evidence:** [T9 profile and fixes](2026-11-performance-profile-and-fixes.md) (integrated-main
  repeat) measured 60-element cold-load slope of 0.0105 CPU seconds per retained event (~6 s at
  600 events by extrapolation, not measured at that length); 250-element first discovery was
  4.100 GB cumulative allocations / 11.072 CPU seconds. Fixed-map genesis CPU growth from 250 to
  1,000 elements remains RED at 3.59x per doubling. [L10b design](2026-11-l10b-verified-working-set-design.md)
  (extracted in #693; T2 baseline #681) explicitly defers the next fixes.
- **Proposed fix:** Implement measured Core contact adjacency/occupancy/contact-key indices and
  lightweight discovery availability, then L10b: grain-resident immutable verified working set
  with exact storage/genesis/schema/sequence/hash binding, incremental verified suffix replay,
  durable-commit publication and invalidation on conflicts or untrusted mutation. Keep independent
  cold full verification; a stored head hash alone is not proof of an unchanged prefix.
- **Acceptance:** Indexed and lazy paths preserve ordered outputs, fog boundaries and canonical
  evidence. Incremental and cold replay agree; tamper, rollback, fork and concurrent-write tests
  prove fail-closed fallback. CI/nightly representative three-turn Wells game records p95 call
  time, events/game and cold-load time against explicit performance budgets; demonstrate bounded
  warm replay cost rather than inferring it from short prefixes.
- **Owner-lane suggestion:** Core performance owner for indices/availability; Host/Archives owner
  for L10b; load-harness/CI owner for measurement.
- **Priority / when:** P1; schedule measured Core fixes when hot-file ownership permits, then L10b
  and the gate before Technical Preview long games or any full-scale Route A scenario.

## 6. CI reliability — [#731](https://github.com/dills122/sandtable/issues/731)

- **Problem:** Noisy CI costs 15–25 minutes per full rerun and obscures real regressions.
- **Evidence:** #721 records three native CoreCLR SIGSEGV exit -11 failures in four days (#647,
  #717, #720), no identified managed defect. #676 records an intermittent real assertion failure
  in `StageTwoBreakdownWithoutTrustedClockClosesSelectionAndDrainsFromTheReloadedHead` (isolated
  rerun passed). #731 also notes the 300 ms real-clock `DisarmClearsTheTimerSoNoLateTickArrives`,
  #674's row watchdog, #720's 1,080 s Orleans shard deadline, artifact digest mismatches and
  attempt-keyed evidence (partial reruns cannot satisfy proof). #711 separately tracks the SDK
  compiler prerequisite for the Roslyn API upgrade after #684; suppressing CS9057 is not a fix.
- **Proposed fix:** Compare crash reports, test runtime/GC settings and servicing upgrades under
  controlled experiments; reproduce #676 in the shard, isolate shared state and use controlled
  clocks. Keep watchdogs and exhaustive coverage. Evaluate attempt-safe artifacts and report
  per-test flake rates; retain full same-head reruns until proof supports partial reruns.
- **Acceptance:** Document cause or bounded evidence of mitigation for crashes; deterministic timer
  tests pass under shard load without weakened assertions. Timeouts remain actionable; artifact
  identity and exhaustive exact-head proof remain enforced. Measure flake/rerun rate over time.
- **Owner-lane suggestion:** CI/test infrastructure, with Orleans fixture and runtime owners.
- **Priority / when:** P0. Start now in parallel with feature work; defer #711's package upgrade
  until a compatible SDK compiler is available.

## 7. Review process — [#732](https://github.com/dills122/sandtable/issues/732)

- **Problem:** AI reviewers have largely reviewed AI-written engine changes; correlated blind spots
  remain, and most engine changes have not had human review. Review approval and CI do not prove
  architecture or save compatibility. Optional OCR currently excludes production source.
- **Evidence:** #732 and executor PRs #710/#717 (native exact-head static reviews, not independent
  capture reruns); [OCR workflow](../../.github/workflows/open-code-review-pilot.yml) and
  [rule](../../.opencodereview/rule.json) restrict the paid pilot and its file scope.
- **Proposed fix:** Use the [review process note](2026-11-review-process.md) for risk-based OCR
  requests. Separately widen its trusted-main scope to Core and OrleansHost, excluding generated
  files, with cost controls. Arrange a human architecture/contract checkpoint.
- **Acceptance:** Selected PRs record the OCR head, actual scope, findings and dispositions (not
  an approval substitute); scope change is separately reviewed and cost/value tracked. Human
  checkpoint covers event versions, save compatibility, public data/licence notices and Host gates.
- **Owner-lane suggestion:** Repository owner/review process and human architecture/contract reviewer.
- **Priority / when:** P1. Start label policy now, widen scope in a separate PR soon; human checkpoint
  is a release gate before Technical Preview.

## Not in this register but tracked elsewhere

- Public-repo source-derived material and rights: [T8 inventory](2026-11-source-derived-inventory.md)
  and [counsel questions](2026-11-counsel-questions.md), #627. Tip cleanup does not remediate public
  history, and the inventory is not release clearance.
- Fidelity-ladder abstractions and journal-bound fidelity profiles: RC plan/Beta 0 feasibility
  track, as referenced by #729/#733; not a new rules abstraction project here.
- Embedded packaging: [T5 feasibility report](2026-11-embedded-local-play-pilot.md) — engineering
  pilot, not a Beta 0-ready player package.
- Maproom: [hex-map layout contract](../design/maproom-hex-map-contract.md) (#712/#715) and tally
  exposure (#706/#715). Connected Host layout and audience-authorized tally remain separate work;
  the mocked hot-seat UI is not evidence of those Host surfaces.
