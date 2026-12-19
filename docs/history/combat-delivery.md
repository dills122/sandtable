# History: Combat and continual-cycle delivery (September–November 2026)

**Era:** 2026-08-28 (first Combat research) to 2026-11-28 (native Reaction, E4b). **Status:**
closed as a delivery arc. The live plan is
[`design/combat-cycle-implementation-plan.md`](../design/combat-cycle-implementation-plan.md), and
the contracts are the `combat-*` schemas, fixtures and verifiers in [`docs/specs/`](../specs/), with
the specification prose that code, a root document or a hash pin still cites. This page replaces the
removed plans, handoffs, author/bootstrap/review records, CI recovery notes, research files and the
Combat step specifications and designs that nothing reads (several hundred files). The originals are
in the `docs-archive-2026-12-19` tag.

## Shape of the work

- **Research (2026-08-28 to 09-06):** the rules/result-surface spike chose the infantry Close
  Assault as the first surface. The static-schema spike (CMB-RSH-002, POL-002 accepted 2026-09-06),
  the mutable-state spike (CMB-RSH-003) and the RNG order with golden vectors (CMB-RSH-004) followed.
  The continual-cycle identity decision (2026-08-29) froze cycle-control semantics. Reserve Release
  history research (RESREL-RSH-001) set the eligibility boundary.
- **Canonical plan:** one combined implementation plan with **25 stable tasks, 72 design acceptance
  criteria and 8 policy IDs** (CMB-POL-*). It sets one order: accepted contract → dormant Core →
  public authority → Runner. The owner kept this order after the author delivery review. That review
  also authorized a separate bounded Orleans probe (HOST-RSH-001).
- **Contract chain (September):** authority envelope, rules inputs, selection steps, sealed rounds
  (v1→v2), result settlement (v1→v2), world settlement, Reserve designation/release, cycle
  sequence/control, inherited movement/breakdown/successors/reaction. Each has a schema and fixture,
  and most have a Python verifier under `docs/specs/`. Several are SHA-256-pinned from
  `src/Cna.Core/Campaigns/*Codec.cs`.
- **Native delivery (September 20 to October 15):** custody, round closure and isolated Release
  (09-20); the Reserve Release lifecycle (09-21) and the settled-Combat-to-Release adapter (09-22).
  Then settled continuation/control CMB-019D0 to D3 (10-04/05); positive entry 019E0/E1 (10-05);
  actual selection (10-07); prepared-round entry (10-10); actual and paid assault (10-10/11);
  repeated Movement and Breakdown completion (10-13/14); moved repeat Movement and its completion,
  R01/R02 (10-15).
- **RC hardening (October 23–27):** persisted native deadlines for RBA and Force (at entry and in the
  background) and for the Custody/Retreat entry clocks. Fresh-process recovery and an integrated
  durable campaign save/resume proof. Evidence revisions (10-25) introduced the code-owned
  legacy→refreshed hash table in `CombatEvidenceRevisions.cs`. Crash-recovery review (10-27). The
  certificate inventory (10-24) issued **no** certificate and promoted no rows.
- **Production path (November 18–28):** second-side Combat continuation design (#394, 2026-11-18).
  Exercise Combat Tasks 022A to 022D (#477 to #484), then the real Host path: #489 fixed a
  double-spent ammunition ledger that stalled third-cycle assaults; #491 and #492 to #496 delivered
  second-side resolution, idle-player stall closure and restart recovery. #502 made Reaction fail
  closed instead of crashing. **Native Reaction** finally landed as E4b R1 to R4 (#672 to #677,
  2026-11-27/28): new V59/V60 events, pending/actions/reconstruct, Host admission, and enablement
  across Stage 2 and 3 roles.

## Decisions worth knowing

- **Private before public.** Every step shipped first as a private executable contract plus dormant
  native code. Public activation was a separate gate. A lot of "done" in this era means
  private/dormant only. Check the roadmap before assuming a step is public.
- **Fail closed, never synthesize.** Timeouts never invent a player choice (for example, a decline).
  Unsupported paths reject with an explicit reason.
- **Pinned evidence is never edited in place.** A change to a pinned schema or fixture goes through
  a new revision entry (legacy→refreshed hash) or a new contract version. See
  [pin maintenance](../research/combat-verification-pin-maintenance.md).
- **Exercise Harness ≠ production path.** A late finding (2026-11-21): progress measured through
  `Cna.ExerciseRunner` had been reported as player-facing. Every status claim must now say which path
  it is about. See [engine release](engine-release-and-executor.md).

## Process noise that was removed (and why it is safe)

Each delivery step produced an author explanation, a fresh-review bootstrap, one to four review
passes, a handoff and often a CI recovery note. These recorded worktree paths, chat IDs, branch heads
and review counts. The PRs and merge commits keep the outcome. The roadmap's traceability section
keeps the task-to-PR mapping.

## Lessons

1. Long review chains (up to 4 passes per contract) caught real defects, such as route ordering in
   N3 and CodeQL source correction in S3. But status prose drifted from code. Prefer one dated
   decision record plus the PR.
2. CI capacity was a recurring blocker during this arc. See [CI and capacity](ci-capacity-and-hardening.md).
3. Second-side and Reaction gaps (#394, #655) stayed open longest because they touched determinism-
   sensitive state. Design them first, not last.

## Restoring a file

```bash
git show docs-archive-2026-12-19:docs/work/handoffs/2026-10-10-combat-loop-day.md
git ls-tree -r --name-only docs-archive-2026-12-19 -- docs/work/handoffs docs/reviews
git ls-tree -r --name-only docs-archive-2026-12-19 -- docs/work/reviews | grep -E 'combat|actual|native|rmc|nbc'
```
