# Sandtable documentation index

This is the map of the current documents. If a document is not linked here or from one of these,
treat it as supporting evidence, not as status. On 2026-12-19 the docs tree was pruned to what
code, tests, CI, scripts and the root documents read: dated plans, handoffs, reviews and closed
research were replaced by [history summaries](#history). The originals are kept in the
`docs-archive-2026-12-19` git tag.

## Start here

| Need | Document |
| --- | --- |
| Project overview, setup, disclaimer | [README](../README.md) ([disclaimer](../README.md#disclaimer)) |
| Architecture and authority boundaries | [Technical design](../tech-design.md) |
| Vocabulary | [Naming overview](../naming-overview.md) |
| Agent rules, test commands, doc ownership | [AGENTS.md](../AGENTS.md) and [CONTRIBUTING](../CONTRIBUTING.md) |
| Must-ask (escalate-to-owner) decision classes | [Worker rules](../.agents/ao/worker-rules.md#escalate-to-the-human-never-resolve-alone) and [orchestrator rules](../.agents/ao/orchestrator-rules.md#escalate-to-the-human-never-resolve-alone) |
| Current delivery status and next gates | [Pre-alpha roadmap](roadmap/pre-alpha-roadmap.md#current-checkpoint-and-next-gates) |
| Open engineering items | [Hardening register](work/2026-11-engineering-hardening-register.md) (issues #726–#733) |
| Merge gates and optional OCR review | [Review process](work/2026-11-review-process.md), [OCR runbook](runbooks/optional-code-review.md) |
| Architecture invariants A1–A13 | [Review charter](review/architecture-charter.md), [prompt](review/architecture-review-prompt.md), [`scripts/architecture-review.sh`](../scripts/architecture-review.sh) |

## Technical Preview (Race to the Wells)

- [Preview acceptance checklist](work/preview-acceptance.md)
- [Preview rehearsal](work/preview-rehearsal.md): how to run the local rehearsal
- [Disclosed simplifications](preview-disclosed-simplifications.md)
- [Wells terminal result](work/wells-terminal-result.md): more wells at the end of Turn 3 wins; a tie is a draw
- [Full-game bot soak](work/full-game-bot-soak.md)
- [Embedded local play](work/embedded-local-play.md) and [preview bundles](work/technical-preview-bundles.md)

## Rights and licensing

[Counsel questions](work/2026-11-counsel-questions.md),
[rights and provenance memo](work/plans/2026-11-25-rights-and-provenance-memo.md), the tracked-file
provenance inventory under `work/` (cited by [NOTICE](../NOTICE)), and the README disclaimer. Do not
add art, images or text from the original game.

## Runbooks

- [Local testing](runbooks/local-testing.md): project, class and method selection, plus CI-compatible chunks
- [Exercise Runner](runbooks/exercise-runner.md)
- [Proving Ground](runbooks/proving-ground.md)
- [Optional code review](runbooks/optional-code-review.md)
- [Orleans hosted shard weights](work/orleans-hosted-weights.md)
- [Combat verifier pin maintenance](research/combat-verification-pin-maintenance.md)
- [Test runtime measurements](research/test-runtime-optimization.md)

## Contracts and designs

- [`specs/`](specs/): every versioned contract, schema, fixture and executable verifier. Many are
  SHA-256-pinned from `src/` or read by tests and CI. **Never edit a pinned file in place**; add a
  revision or a new version. Live examples:
  [seat observation v2](specs/campaign-seat-observation-v2.md),
  [open-for-seat contract](work/plans/2026-11-25-open-for-seat-contract.md),
  [outward HTTP API reference](work/plans/2026-11-22-outward-http-api-reference.md),
  [Maproom trusted host protocol](specs/maproom-trusted-host-protocol-v1.md),
  [world v8](specs/campaign-world-v8.md).
- Capability specs: [initiative](specs/initiative-determination.md), [content pack](specs/content-pack-v1.md),
  [world](specs/campaign-world-v1.md), [observation](specs/campaign-observation-v1.md),
  [legal actions](specs/legal-actions-v1.md), [weather](specs/weather-determination-v1.md),
  [stage entry](specs/operation-stage-entry-v1.md), [reserve](specs/reserve-designation-v1.md),
  [movement](specs/movement-foundation-v1.md), [breakdown](specs/breakdown-adjudication-v1.md),
  [ZOC/Reaction](specs/zoc-reaction-v1.md), [exercise harness](specs/exercise-harness-v1.md).
- [`design/`](design/): Combat [implementation plan](design/combat-cycle-implementation-plan.md),
  [policy reconciliation](design/combat-cycle-policy-reconciliation.md) and the `combat-*-v1` designs that
  code cites; [ZOC/Reaction](design/zoc-reaction-v1.md); [Exercise Harness](design/exercise-harness-v1.md);
  [durable Orleans hosting](design/durable-orleans-campaign-hosting.md); and the Maproom
  [plan](design/local-game-server-maproom-plan.md), [design system](design/maproom-design-system-v0.md),
  [hex map](design/maproom-hex-map-contract.md), [scenario UI](design/maproom-scenario-ui-contract.md),
  [connected read](design/maproom-connected-local-read.md) and
  [style study](design/maproom-style-study/index.html).
- `work/plans/`: the dated design papers still cited by code, CI or the README (storage, executor,
  stage scoping, overhaul and maintainability direction), plus the `graziani-*` reviewer-kit packets
  that `scripts/graziani-reviewer-kit/` reads. Do not add new dated plans here. Put durable
  decisions in a spec, the roadmap or a history summary.

## History

Each summary covers one era. It records the decisions, outcomes, key numbers and lessons, and
links the archive for detail.

| Era | Summary |
| --- | --- |
| Aug–Sep 2026: capability packages, product decisions, simulator | [Foundation capabilities](history/foundation-capabilities.md) |
| Sep–Nov 2026: Combat contract chain, native delivery, RC hardening, Reaction | [Combat delivery](history/combat-delivery.md) |
| Oct–Nov 2026: P01 certificate attempt (parked) | [Combat P01 evidence](history/combat-p01-evidence.md) |
| Aug–Dec 2026: historical scenario research, rulings, rights pivot | [Scenario data and rulings](history/scenario-data-and-rulings.md) |
| Nov–Dec 2026: engine release, multi-stage, executor S0–S7, turns 2–3 | [Engine release and executor](history/engine-release-and-executor.md) |
| Aug–Dec 2026: CI, shards, hosting, capacity, hardening | [CI, capacity and hardening](history/ci-capacity-and-hardening.md) |
| Aug–Dec 2026: web direction and Maproom | [Maproom and product](history/maproom-and-product.md) |

### Restoring an archived file

```bash
git fetch origin tag docs-archive-2026-12-19          # once, if the tag is not local
git show docs-archive-2026-12-19:docs/work/plans/<file>.md
git ls-tree -r --name-only docs-archive-2026-12-19 -- docs/work/reviews
git checkout docs-archive-2026-12-19 -- <path>        # restore into the working tree
```

Kept documents mark a link whose target was removed as plain text such as
"(archived: `docs/work/plans/example.md`)". The path is exact in the tag. Documents whose SHA-256 is
pinned were not edited; the files they link to were kept instead.
