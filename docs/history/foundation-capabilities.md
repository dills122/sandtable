# History: foundation capabilities (August–September 2026)

**Era:** 2026-08-15 (repository start) to about 2026-09-06. **Status:** closed; every capability
below is implemented and its contract lives in [`docs/specs/`](../specs/). This page distills the
technical designs, research spikes, independent reviews and simulator studies removed on
2026-12-19. The full originals are in the `docs-archive-2026-12-19` tag (see
[Restoring a file](#restoring-a-file)).

## What was built

The engine was grown vertically inside `Cna.Core`, one rules capability at a time. Each capability
followed the same package: research spike → owner-approved decisions → frozen specification →
technical design and task plan → dormant Core code → independent review → public activation. The
Exercise Runner only chooses side-safe candidates and checks evidence; it never adjudicates.

| Capability | Date accepted | Key design decision |
| --- | --- | --- |
| Initiative Determination | 2026-08-15 | One pure authoritative path: recognized setup + snapshot + `ResolveInitiative` command → validated event. |
| Content Pack v1 | 2026-08-16 | One dependency-free Core content path: authoring JSON or fixture → strict contract reader → exact ID + hash. Later extended (schema 4) for the Breakdown cohort. |
| Campaign World v1 | 2026-08-16 | One exact-artifact boundary and one atomic creation projection; the content ID + hash is resolved outside the authoritative turn. |
| Campaign Observation v1 | 2026-08-16 | New `Cna.Core.Observations` namespace. Observation values depend only on scalar domain concepts; only the projector crosses the authority boundary and it builds observation-specific copies. |
| Legal Actions v1 | 2026-08-17 | Candidates are derived only from observation-safe options. A payload-free submission carries the action ID, and execution revalidates exact current membership. The action-set envelope later moved to contract 2 (`sandtable.legal-actions.v2`). |
| Exercise Harness v1 | 2026-08-19 | Capability/replay, evidence-artifact and reproducibility/pairing spikes adopted into one spec. |
| Weather Determination v1 | 2026-08-19 | Rules data maps Game Turn to season and deterministic d6 draws to Weather. One `WeatherDetermined` event records the full recomputable result. |
| Operation-Stage Entry v1 | 2026-08-24 | A setup-hashed Stage Entry policy proves that a synthetic stage has no Organization, Convoy, Fleet Assignment or Repair obligations. One system-audience candidate per mandatory position (STG-TASK-001 to 022). |
| Reserve Designation v1 | 2026-08-24 | Reserve status lives on authoritative element state, with owner-only observation. One event per designation, plus a separate completion event that advances to first-side Movement. |
| Movement Foundation v1 | 2026-08-25 | Extends Core vertically (no new service). Implementation was complete through MOV-TASK-010 / PR #79. |
| ZOC and Reaction v1 | 2026-08-29/30 | The CONTACT-001 lock accepted five rulings. User-space declassification boundary enforcement was adopted (2026-08-31): it is implemented at the ZOC/Reaction boundary, and the repository-wide rollout was staged. |
| Breakdown adjudication v1 | 2026-09-05 | Owner accepted BRK-DEC-004 to 007 after the third review. BRK-TASK-001 froze the wire schemas; Tasks 002 to 007 delivered dormant rules, campaign contracts, move accounting and public activation. |

## Product and direction decisions recorded in this era

- **WEB-DEC-001 to 006 (2026-08-16):** web-first and asynchronous-first, with local hot-seat before
  hosted play. TypeScript client behind ASP.NET Core; **Blazor excluded in all forms**.
  webDiplomacy informs product ideas only. Correspondence deadlines never silently become
  minute-scale timers. Each side may delegate to deterministic Staff only through a versioned
  delegation. WEB-DEC-004 picked Vue 3; the later Maproom plan replaced it with **Angular** (see
  [local Maproom plan](../design/local-game-server-maproom-plan.md)).
- **Commander personas (2026-08-15):** a persona is a versioned Command policy, not an Umpire rule
  and not an LLM prompt. Intelligence may recommend legal plans, but the Umpire only adjudicates
  submitted commands. Approved direction; not scheduled.
- **Player Intent Composer v1 (2026-08-24):** proposed and independently reviewed (3 rounds,
  final verdict "Ready with follow-up"). Implementation is not authorized. The stable asset is the
  typed private draft and its deterministic validation; an optional model adapter is evaluated
  last. The spec remains at [`specs/player-intent-composer-v1.md`](../specs/player-intent-composer-v1.md).

## Evidence and studies

- **Simulator baselines 1–2, controller matrix (2026-08-25)**, movement trajectories (PR #78) and
  cost sensitivity (2026-08-30) all passed their acceptance criteria. A post-merge check-in on Rules 9
  (PR #87, 2026-09-06) and checked Reaction trajectories (ZOR-TASK-007B) were the last simulator
  evidence of this era.
- **Sprint 4–5 research-gate audit (2026-08-25):** kept three bounded follow-up packets. These
  became the combat research (CMB-RSH-001 to 004). See [combat delivery](combat-delivery.md).
- **Runner aggregation failure (2026-10-04):** a bounded diagnosis. The historical cause remained
  **unconfirmed**, and no runtime fix was made.

## Lessons carried forward

1. **Freeze the contract before the code.** Every capability that went spike → frozen spec →
   dormant code → review needed fewer review rounds than ones that changed scope mid-flight. For
   example, Reserve Designation needed two "changes requested" planning reviews before Task 002.
2. **The observation boundary is structural, not a filter.** Observation types never hold
   authoritative values. The later seat-filtered observation (v2) relies on this.
3. **Owner decisions are numbered and dated** (WEB-DEC, BRK-DEC, CMB-POL). Cite the ID; do not
   restate the reasoning.

## Restoring a file

Removed files keep their original paths in the archive tag:

```bash
git show docs-archive-2026-12-19:docs/design/movement-foundation-v1.md
git ls-tree -r --name-only docs-archive-2026-12-19 -- docs/research docs/design docs/reviews
```

The main removed sets for this era are the capability technical designs in `docs/design/`, the
spikes and simulator studies in `docs/research/`, and the BRK/ZOR/reserve/composer reviews in
the former `docs/reviews/` directory (now only in the tag).
