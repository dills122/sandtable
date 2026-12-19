# Sandtable documentation index

This directory holds current truth only. Plans, handoffs, review logs, proofs and superseded
specifications were removed on 2026-12-19 and live in the annotated Git tag
`docs-archive-2026-12-19`. Nothing here is a second status ledger: the
[roadmap](roadmap/pre-alpha-roadmap.md) owns delivery status.

## Owners of truth

| Question | Read this |
| --- | --- |
| What is the project, how do I set it up, what are the rights limits? | [README](../README.md) and its [disclaimer](../README.md#disclaimer), [NOTICE](../NOTICE) |
| Architecture, authority boundaries, event and determinism rules | [tech-design.md](../tech-design.md), [architecture charter](review/architecture-charter.md) (invariants A1 to A13) |
| Vocabulary | [naming-overview.md](../naming-overview.md) |
| Agent rules, commands, serial lanes | [AGENTS.md](../AGENTS.md), [worker rules](../.agents/ao/worker-rules.md), [orchestrator rules](../.agents/ao/orchestrator-rules.md) |
| Delivery status and next gates | [Roadmap checkpoint](roadmap/pre-alpha-roadmap.md#current-checkpoint-and-next-gates), [decision checkpoints](roadmap/pre-alpha-roadmap.md#decision-checkpoints) |
| Review and merge gates | [Review process](work/2026-11-review-process.md), [contributor guide](../CONTRIBUTING.md), [architecture review aid](review/README.md) |
| Open engineering debt | [Hardening register](work/2026-11-engineering-hardening-register.md) |

## Technical Preview (Race to the Wells)

- [Disclosed simplifications](preview-disclosed-simplifications.md): what the Preview deliberately does not model.
- [Acceptance checklist](work/preview-acceptance.md): the frozen definition of done.
- [Rehearsal](work/preview-rehearsal.md): how to run the automated local rehearsal.
- [Terminal result](work/wells-terminal-result.md): the Turn 3 rule (more wells wins, tie draws).
- [Play bundles](work/technical-preview-bundles.md) and [embedded local play](work/embedded-local-play.md): build, package and play from a checkout.
- [Full-game bot soak](work/full-game-bot-soak.md): HTTP bot soak procedure.
- Rights: [counsel questions](work/2026-11-counsel-questions.md), [rights and provenance memo](work/plans/2026-11-25-rights-and-provenance-memo.md), [source-derived inventory](work/2026-11-source-derived-inventory.md).

## Run, test and operate

- [Local testing](runbooks/local-testing.md): focused suites, class and method scope, CI-compatible shards.
- [Exercise Runner](runbooks/exercise-runner.md), [Proving Ground](runbooks/proving-ground.md) (Docker preview stack), [durable journal recovery](runbooks/durable-journal-recovery.md).
- [Optional OCR scrutiny](runbooks/optional-code-review.md): the paid, label-gated review pass.
- CI: [design decision](work/2026-11-25-ci-redesign-decision.md), [timing manifest](work/2026-11-25-ci-timing-manifest-zero-registration.md), [Orleans hosted weights](work/orleans-hosted-weights.md), [capacity baseline](work/2026-11-25-capacity-benchmark-baseline.md).
- Load harness background: [capacity probes](work/2026-11-capacity-probe-results.md), [performance profile](work/2026-11-performance-profile-and-fixes.md), [verified working set](work/2026-11-l10b-verified-working-set-design.md).

## Live contracts

- Outward HTTP: [seat observation v2](specs/campaign-seat-observation-v2.md), [open for seat](work/plans/2026-11-25-open-for-seat-contract.md), [outward API reference](work/plans/2026-11-22-outward-http-api-reference.md).
- Host and persistence: [durable authority journal](specs/campaign-durable-authority-journal-v1.md), [durable hosting design](design/durable-orleans-campaign-hosting.md), [Postgres migration design](work/plans/2026-11-18-postgres-migration-design.md), [embedded local journal](work/plans/2026-11-25-embedded-local-journal-design.md).
- Maproom: [trusted host protocol](specs/maproom-trusted-host-protocol-v1.md), [hex map contract](design/maproom-hex-map-contract.md), [scenario UI contract](design/maproom-scenario-ui-contract.md), [connected local read](design/maproom-connected-local-read.md), [design system](design/maproom-design-system-v0.md), [Angular workspace](../src/Cna.Maproom/README.md).
- Code direction that source comments cite: [codebase overhaul](work/plans/2026-11-23-codebase-overhaul-direction.md) (analyzers, architecture tests), [maintainability refactor](work/plans/2026-11-24-maintainability-refactor-direction.md), [multi-turn scoping](work/plans/2026-11-22-multi-turn-multi-stage-scoping.md).

## Machine-read files: do not edit or move

Most of what remains under `specs/` is test data and proof tooling, not prose.

- `specs/fixtures/`, `specs/*.schema.json`, `specs/*.json`, `research/fixtures/`: copied into test
  output by `tests/Cna.Core.Tests/Cna.Core.Tests.csproj`, embedded by `src/Cna.Core`, or read from the
  repository root by tests.
- `specs/verify-*.py`, `specs/test-*.py`, `specs/combat-p01-*.py`: run by
  `.github/workflows/ci-nightly-heavy.yml` or hash-pinned by source.
- `specs/combat-*.md`, several `design/` and `research/` files: their SHA-256 is pinned in source,
  fixtures or verifiers. Any byte change, including a link fix, breaks a test or a nightly proof.
- `work/plans/graziani-*` packets: inputs of `scripts/graziani-reviewer-kit`.

A pinned document that linked to a removed file kept that target, so pinned bytes did not change.

## History and how to restore it

Text such as "(archived: `docs/work/plans/example.md`)" marks a link whose target was removed.
The path is exact at the tag:

```sh
git show docs-archive-2026-12-19:docs/work/plans/example.md        # read one file
git ls-tree -r --name-only docs-archive-2026-12-19 -- docs/work    # list what existed
git checkout docs-archive-2026-12-19 -- docs/work/handoffs         # restore a directory
```

Removed categories: dated plans and task briefs, handoffs, review logs and review evidence,
closed-slice proofs, research spikes, and specifications or designs that no code, test, CI step,
script or root document reads.

## Adding documents

- Update an owner of truth above before creating a new file.
- Plans, handoffs, review transcripts and run logs belong in the pull request or issue, not in the tree.
- A new contract specification goes under `specs/`; link it from `tech-design.md` and from this index.
- Keep this index at or under 120 lines.
