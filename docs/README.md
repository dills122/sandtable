# Sandtable Documentation Index

[README](../README.md) owns the project overview and setup, [technical design](../tech-design.md)
owns architecture, and [naming](../naming-overview.md) owns vocabulary. The
[pre-alpha roadmap](roadmap/pre-alpha-roadmap.md) is the canonical current delivery ledger.
Research and reviews record their dated checkpoints; they are not competing status ledgers.

## Start here

- [Rights and non-ownership disclaimer](../README.md#disclaimer)
- [First-release audit](research/2026-10-05-first-release-audit.md): October 5 evidence and release exit gates
- [Roadmap checkpoint and next gates](roadmap/pre-alpha-roadmap.md#current-checkpoint-and-next-gates)
- [Angular workspace and Storybook](../src/Cna.Maproom/README.md): implementation setup, components, patterns and checks
- [Local server and Angular Maproom plan](design/local-game-server-maproom-plan.md): accepted stack, small slices and temporary/durable hosting gates
- [MAP-05 trusted host protocol](specs/maproom-trusted-host-protocol-v1.md): private accepted-step evidence, publication fencing, restore and bounded System progression
- [Field Atlas design system v0](design/maproom-design-system-v0.md) and [operations workspace preview](design/maproom-style-study/index.html): linked synthetic map, order workflow, formation ledger and War Diary
- [Contributor workflow](../CONTRIBUTING.md) and [security policy](../SECURITY.md)
- [Focused local testing](runbooks/local-testing.md): project/class/method selection and CI-compatible Core chunks
- [Exercise Runner runbook](runbooks/exercise-runner.md)
- [Proving Ground runbook](runbooks/proving-ground.md): Docker Development preview, service matrix and seed/playtest gates
- [Optional OCR scrutiny runbook](runbooks/optional-code-review.md): cost-gated PR-review workflow and scope rules
- [Engineering hardening register](work/2026-11-engineering-hardening-register.md): November review findings, acceptance gates and scheduling
- [Review process and optional OCR scrutiny](work/2026-11-review-process.md): merge gates, label policy, scope limits and human checkpoint
- [Architecture review aid](review/README.md): [charter](review/architecture-charter.md), [prompt](review/architecture-review-prompt.md) and [local runner](../scripts/architecture-review.sh)
- [Checked Reaction Maneuver evidence](research/simulator-reaction-trajectories.md)
- [Rules9 simulator check-in](research/simulator-post-merge-checkin.md)
- [Combat verifier pin maintenance inventory](research/combat-verification-pin-maintenance.md)
- [Measured CI Core capacity split](research/2026-10-14-ci-core-capacity-proposal.md): five exact-row leaves, unchanged budgets and exhaustive coverage

Current checkpoint (2026-11-26, #669): the Development/loopback HTTP Host traverses
all 112 Turn 1 catalog positions for a fresh synthetic campaign through both sides of
Stages 1–3 and stops at the open, unaccepted Turn 2 Reserve. Seeded replay and bounded
Combat owner rounds are witnessed; native Reaction resolution remains unsupported (#655).
See the [roadmap](roadmap/pre-alpha-roadmap.md#current-checkpoint-and-next-gates) and
[load harness](../tools/Cna.LoadHarness/README.md) for distinct HTTP and automation scope.
The six-turn sourced scenario, Maproom hot-seat acceptance, Turn 2 Reserve acceptance,
victory/supply rulings and source-content separation are not complete. Dated research,
reviews, specs and scoping papers retain their original evidence cut, not today's status.

## Governing capability packages

| Capability | Specification | Technical design | Supporting research |
| --- | --- | --- | --- |
| Initiative Determination | [Spec](specs/initiative-determination.md) | [Design](design/initiative-determination.md) | [Spike](research/initiative-determination-spike.md) |
| Content Pack | [Spec](specs/content-pack-v1.md) | [Design](design/content-pack-v1.md) | [Spike](research/content-pack-v1-spike.md) |
| Campaign World | [Spec](specs/campaign-world-v1.md) | [Design](design/campaign-world-v1.md) | Content Pack package above |
| Campaign Observation | [Spec](specs/campaign-observation-v1.md) | [Design](design/campaign-observation-v1.md) | [Fog-boundary spike](research/observation-and-fog-boundary-spike.md) |
| Legal Actions | [Spec](specs/legal-actions-v1.md) | [Design](design/legal-actions-v1.md) | [Action-boundary spike](research/turn-preamble-action-boundary-spike.md) |
| Weather Determination | [Spec](specs/weather-determination-v1.md) | [Design](design/weather-determination-v1.md) | [Preamble spike](research/operation-stage-preamble-spike.md) |
| Operation-Stage Entry | [Spec](specs/operation-stage-entry-v1.md) | [Design](design/operation-stage-entry-v1.md) | [Spike](research/operation-stage-entry-spike.md) |
| Reserve Designation | [Spec](specs/reserve-designation-v1.md) | [Design](design/reserve-designation-v1.md) | [Spike](research/reserve-designation-spike.md) |
| Exercise Harness | [Spec](specs/exercise-harness-v1.md) | [Design](design/exercise-harness-v1.md) | [Capability](research/exercise-capability-and-replay-spike.md), [artifacts](research/exercise-evidence-artifact-spike.md), [reproducibility](research/exercise-reproducibility-and-pairing-spike.md) |

## Combat and continual-cycle work

- [Combined implementation plan](design/combat-cycle-implementation-plan.md): private tasks, evidence and activation gates
- [Source inventory](research/combat-cycle-source-inventory.md) and [rules/result-surface spike](research/combat-rules-result-surface-spike.md)
- [Policy reconciliation](design/combat-cycle-policy-reconciliation.md): accepted owner decisions
- [Actual-selection contract](specs/combat-actual-selection-v1.md): merged private executable boundary
- [Actual repeated Movement completion](specs/combat-actual-repeated-movement-completion-v1.md): private stop/System-resolution/owner-completion contract through ordinal2 Breakdown entry, now consumed by C04 private native code; review/CI/public activation remain separate gates
- [Actual repeated Breakdown completion](specs/combat-actual-repeated-breakdown-completion-v1.md): private authentic terminal RMC/six-ledger ingress plus independent seventh ledger; one System completion into Combat Position Determination, now consumed by private B03 native code; review/CI/public activation remain separate
- [Author delivery review and owner disposition](reviews/combat-delivery-plan-author-review.md#owner-disposition)
- [Orleans publication feasibility](research/orleans-publication-feasibility.md): publication obligations distinct from Core

Movement and Breakdown governing packages: [Movement spec](specs/movement-foundation-v1.md),
[Movement design](design/movement-foundation-v1.md), [Breakdown spec](specs/breakdown-adjudication-v1.md),
[Breakdown design](design/breakdown-adjudication-v1.md), [ZOC/Reaction spec](specs/zoc-reaction-v1.md),
and [ZOC/Reaction design](design/zoc-reaction-v1.md).

## Future product work and retained evidence

[Player Intent Composer](specs/player-intent-composer-v1.md) and its
[design](design/player-intent-composer-v1.md) are reviewed future work. Parser adoption, hosted
lifecycle and model-backed play remain roadmap gates.

- [Research directory](research/): source investigations, spikes, simulator studies and decision packets
- [Review directory](reviews/): independent assessments and reconciliation history
- [Historical project ledger](research/2026-10-05-project-documentation-snapshot.md): former detailed README checkpoint record
- [Contract directory](specs/): exact versions, frozen schemas and executable contract evidence
- [Design directory](design/): domain rationale and delivery plans

Retained Python Combat oracles are outside `just check`. The pin inventory records known failures
and unverified timeouts; historical passing results do not certify a new checkout. Report original
oracle outcomes separately from supplemental semantic probes.

Versioned specifications describe their frozen boundary. In particular, the Content Pack v1
current-evolution note predates implemented Movement/contact work; use the roadmap for current
capability status. Historical spec bytes remain unchanged so provenance pins stay valid.
