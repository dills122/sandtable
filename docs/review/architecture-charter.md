# Sandtable architecture charter (review aid, v1)

Sandtable is a deterministic, event-sourced rules engine for a tabletop board game. Game terms
refer to its printed rules and game pieces. This charter condenses [AGENTS.md](../../AGENTS.md),
the [roadmap requirements](../roadmap/pre-alpha-roadmap.md), versioned [specs](../specs/) and the
[engineering hardening register](../work/2026-11-engineering-hardening-register.md) (#733).
Those remain authoritative. The charter identifies architecture risks, including proposed
hardening (#726–#732); it does not claim all invariants are already enforced or authorize a merge.

## Invariants

- **A1 Single-source legality (#726).** Owner offers (refs/options advertised as legal) and
  authoritative submission validators must derive from the same predicate on the same opening
  state. Check untouched siblings: initial, second, Repeat and later-stage Movement, Reaction,
  Cycle Control, selection and Reserve completion. Flag duplicated legality or a fix applied
  to only one applicable sibling. Do not weaken a validator to match an incorrect offer.
- **A2 Frozen event bytes (EVT-001, #729).** Authoritative changes occur through versioned
  commands and events. Preserve canonical bytes, hash inputs and interpretation of existing
  event versions; changed semantics/layout require new versions and replay pins. Flag silent
  reinterpretation or rewritten pins. Identify explicit historical exceptions under A10.
- **A3 Determinism (DET-001/DET-002).** Same seed and accepted command stream reproduce events
  and state. Clock, IDs and randomness must be injectable. No ambient time, random IDs, unseeded
  RNG, unstable collection order, culture-sensitive serialization or unordered concurrent
  mutation in authoritative paths.
- **A4 Validator strength.** Relaxing a guard requires identifying the protected invariant
  and proving it remains enforced at the appropriate boundary. Require a negative test of
  the previously refused case, or an explicit contract change and corresponding tests.
- **A5 Authority and fog.** Core (Umpire) owns state, legality, RNG and fog. Host, Maproom and
  intelligence cannot infer authority from client state; discovery/observations must not
  expose concealed opposing state. Model responses are untrusted, versioned proposals;
  remote/model I/O stays outside authoritative grain turns. Core cannot reference OrleansHost
  (`tests/Cna.ArchitectureTests/CampaignCoreLayeringTests.cs`).
- **A6 Typed occurrence dispatch (#727, S6c).** Use `CheckpointKey`, `OccurrenceEventStore` and
  the typed ownership selector (e.g. `OccurrenceAssaultOwnership`) for pending/checkpoint and
  retained-event dispatch. Do not add subtype-name switches, ad-hoc PendingDecision projections,
  parallel key fields or legacy first-side runtime storage. Existing compatibility paths are
  tracked removal work, not patterns for new dispatch.
- **A7 Turn authority from history.** Native submit/replay turn and stage stamps come from
  accepted history, not `Setup.InitialGameTurn`. Check new/moved native paths against
  `tests/Cna.ArchitectureTests/NativeTurnAuthorityTests.cs`, which uses an explicit file list;
  extend coverage when introducing a native path.
- **A8 Unsupported mechanics (FID-002).** Refuse unsupported mechanics explicitly without
  authoritative events; do not advertise them as executable or silently skip partial work.
- **A9 Contracts first.** Preserve protobuf field numbers, reserve removed fields and update
  contracts/specs/schemas before or with consumers. Keep decision identity, state version and
  ruleset/configuration hash across intelligence requests and responses. Sync README.md,
  tech-design.md and naming-overview.md when architecture changes.
- **A10 Save compatibility (#729).** Any change to previously valid history/save replay,
  including pin-only exceptions, requires an explicit owner compatibility decision: versioned
  migration or build-pinned rejection, with corresponding replay/migration/rejection tests.
  The permanent policy is tracked work; absence of retained journals is not proof of compatibility.
- **A11 Hot-file discipline (#727).** Prefer focused mechanic/occurrence types behind typed
  boundaries over extending the following conflict-prone files:
  `src/Cna.Core/Exercises/CampaignExercises.cs`, `src/Cna.Core/Exercises/ExerciseSession.cs`,
  `src/Cna.Core/Hosting/CampaignHostAdapter.cs`, `src/Cna.Core/Campaigns/CampaignSourceAuthority.cs`,
  and `src/Cna.OrleansHost/Api/CampaignDurableAuthorityJournal*.cs` (including store partials).
  Flag substantial net growth without extraction or a scoped rationale.
- **A12 Replay cost (#730).** Avoid introducing additional whole-history validation/replay
  into per-call hot paths. Preserve independent cold full verification; a stored head hash
  alone does not prove the prefix unchanged. Incremental paths need equivalence and invalidation
  evidence, not extrapolated short-game performance.
- **A13 Proof honesty (#728).** Claims of byte-identical behavior or equivalence need
  reproducible evidence committed with the PR or a durable pointer to the exact corpus,
  revision, procedure and result. Flag weakened oracle comparisons, unexplained exceptions,
  or scratch-only proof that cannot be reproduced.

## Anti-patterns

Duplicated predicates; sibling fix omitted; looser offer than submission guard; flag pairs
encoding occurrence state; repinning without versioning; temporary compatibility projection
without tracked removal; growing parity exception list.

## Proposed budgets and ratchets (not current CI requirements)

Review net growth above roughly 150 lines in a listed hot file as an A11 signal, not an automatic
failure. Candidate deterministic ratchets: prevent growth of files already over 2,000 lines and
cap hot-file size at an agreed baseline; enumerate applicable native paths (including
Exercises/Sequencing and native Reaction paths) for A7 instead of a hand-maintained list.
Property tests for A1, canonical-byte pins for A2 and permanent differential proof for A13
belong in separate reviewed implementation work. Existing CI reliability work (#731) and
review-process work (#732) remain separate from this advisory pass.

## Out of scope

Line-level bugs, naming/style, test nits, micro-optimizations and fidelity to the printed
game's rules (human/umpire domain), unless directly evidenced as an invariant violation.
Do not review unrelated pre-existing debt as if introduced by the PR, approve a merge,
or substitute for CI, native review, or a human architecture/contract checkpoint.
