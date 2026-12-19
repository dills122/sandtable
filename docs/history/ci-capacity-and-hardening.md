# History: CI, capacity, hosting and hardening (August–December 2026)

**Era:** 2026-08-16 (CIH-001) to 2026-12-18 (Orleans crash capture). **Status:** ongoing as
operations, closed as a design arc. The current CI decision is
[`work/2026-11-25-ci-redesign-decision.md`](../work/2026-11-25-ci-redesign-decision.md). Local test
selection is in [`runbooks/local-testing.md`](../runbooks/local-testing.md). Shard-weight refresh
is in [`work/orleans-hosted-weights.md`](../work/orleans-hosted-weights.md). Open engineering items
are in the [hardening register](../work/2026-11-engineering-hardening-register.md). This page replaces
about 70 removed CI experiment, capacity, recovery and review records. The originals are in the
`docs-archive-2026-12-19` tag.

## CI timeline

| Date | Event | Outcome |
| --- | --- | --- |
| 2026-08-16 | CIH-001 repository health and CI expansion spike | Accepted; observation gates set |
| 2026-09-08 | CIH-IMP-004 offline Markdown link baseline | Became `.lychee.toml` + `docs-links.yml` (offline, anchor-only) |
| 2026-10-10 | Two-shard native round-entry experiment | Failed its hosted budget; retry-isolation fix kept |
| 2026-10-14 | B00/N3/B03 measured capacity proposals | Exact-row leaves with unchanged budgets and exhaustive coverage; NBC classes moved to shard C |
| 2026-10-15 | CI01 (PR191) five-class remap | **Measured rejection.** Thresholds were not relaxed and PR191 was not merged |
| 2026-10-16 | Dedicated parallel long suites | Baseline: 3,716 rows, 26 processes, 1,619 s wall, 78.3 runner-min, Core-B 1,350 s. Target ≤ 10 min. No required test was moved to optional |
| 2026-11-24 | Wall-clock measurement | The `orleans` job was the critical path: one serial class (1,244 s of 1,320 s). A retry wrapper had been masking timeouts (2 × 18 min, zero tests run) |
| 2026-11-24/25 | Fixes | Orleans 4-way shard and stop masking (#584); NuGet cache (#586); build once in prepare (#594); long-01 limited to two lanes (#571); merge-friendly timing manifest (#604); zero-registration weights (#617, #618); obsolete-run cancellation and narrow-path skips (#631); long-suite balancing (#647). Main #669 CI ran in **23 m 31 s** |
| 2026-11-27 → 12-18 | Orleans shard tuning | Nightly sharding (#671), hang attribution (#674), hosted-timing rebalance (#741), preflight shard budgets (#757), native-crash capture with one retry when there are no assertion failures (#777) |

**Current rules** (also in `.github/scripts/`): `orleans-plan.json` uses `shard_count` 14, and every
shard's predicted time must stay within the **756 s** gate, which the planner tests enforce. Theory
row names must be unique within the 50 characters xUnit keeps. A hosted test-host exit 139/-11 with
no assertion failures gets one same-head rerun and a note on issue #721.

## Hosting and storage

- **HOST-RSH-001 (October):** a bounded Orleans publication probe (`docs/research/probes/`). It
  recommended a versioned per-campaign commit batch. It did not select a database.
- **2026-11-18:** RC scope correction from SQLite to **PostgreSQL + Marten** (#438). Phase A, then
  C1 to C4 and C3b (#440 to #447) delivered the event schema, projections, AdoNet clustering and
  reminders, grain-local timeouts, grain-ified campaigns with real deadlines, and the storage swap.
  The design papers (the 1,000-campaign ceiling, the Postgres migration and the phase forks) stay
  under `docs/work/plans/` because code cites them.
- **Embedded local store (2026-11-25 → 11-30):** an embedded local journal design (#623) and a
  restart pilot (#680) became the one-command local play used by the Technical Preview.

## Capacity and performance

Capacity benchmark baseline L0 (#626). Load harness L1 to L5 (#637, #641, #653, #657, #660). Random-
legal bot sweep S1 (#663). Opt-in capacity probe (#681), then profiling and fixes (#686, #687, #689,
#691). The results stay in `docs/work/2026-11-capacity-probe-results.md` and
`docs/work/2026-11-performance-profile-and-fixes.md`.

## Hardening register arc

On 2026-11-29 (#734) the engineering review produced the
[hardening register](../work/2026-11-engineering-hardening-register.md) (issues #726 to #733,
tracking issue #733) and the [review process](../work/2026-11-review-process.md). The process covers
merge gates and the optional OpenCodeReview pilot under the `ocr-scrutiny` label. The architecture
charter and invariants A1 to A13 are in [`docs/review/`](../review/README.md) and are run by
`scripts/architecture-review.sh`.

## Lessons

1. Measure before redistributing. PR191 looked faster but failed its frozen cost criteria.
2. A retry that hides a timeout is worse than a red build.
3. Weight shards from **hosted** timings. Local timings mislead.

## Restoring a file

```bash
git ls-tree -r --name-only docs-archive-2026-12-19 | grep -i -E 'ci-|capacity|orleans'
git show docs-archive-2026-12-19:docs/work/2026-11-24-ci-wall-clock-measurement.md
```
