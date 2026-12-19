# History: engine release, multi-stage play, executor and turns 2–3 (November 21 – December 19, 2026)

**Era:** 2026-11-21 (engine release scope frozen) to 2026-12-19 (A5b: Turn 3 played to the final
result). **Status:** the Technical Preview path is live. Current status is in the
[roadmap](../roadmap/pre-alpha-roadmap.md#current-checkpoint-and-next-gates),
[preview acceptance](../work/preview-acceptance.md) and
[wells terminal result](../work/wells-terminal-result.md). This page replaces the removed MTS slice
records, the stage-entry and Stage 3 slice notes, the maintainability completion summary and the
positive-entry and selection feasibility notes. The scoping and design papers that code still cites
stay under `docs/work/plans/`.

## 1. Engine-only release (2026-11-21/22)

- **The owner's goal**, which became the bar: both players conduct moves and actions, and these
  reach the game and the other player accurately, **through the real production path**. That path is
  the Orleans Host's durable authority journal and `/api/v2/campaigns/{id}/openings|actions`. It is
  not the Exercise Harness.
- **Scope correction:** six-turn looping was ruled out of scope on 2026-11-21. Core had no authority
  past Operation Stage 1 of Turn 1. The revised bar: **one full Operation Stage 1, both sides, nothing
  faked, nothing dead-ending.**
- **Delivered (#489 to #511):** ammunition double-spend fix (#489); both-side Combat to a real result
  and idle-player stall closure (#491 to #496); Initiative order and Reserve owner openings (#497,
  #499); Reaction fails closed (#502); long-01 CI memory flake fixed (#505); Core/HTTP API surface
  reference (#506). **#508 auto-drains System-audience steps in the Host**: this was the fix that let
  a real HTTP player reach every mechanic from campaign genesis. Movement completion and stop openings
  shipped in #511. The proof test `TwoRealHttpPlayersConductAnEntireOperationStageOne` passed with
  cold replay.
- **Discipline adopted:** verify every "done" claim against code or a passing test, cite it, and say
  "unverified" otherwise.

## 2. Multi-stage and turn boundary (2026-11-22 → 11-26)

- **MTS (multi-turn/multi-stage):** role-as-data refactor for Stage 2. MTS-TASK-002/003 covered the
  Stage 2 preamble (Initiative Declaration, Weather) and its HTTP wiring. MTS-TASK-005/006 gave each
  new stage its own Reserve, Movement, Breakdown and Combat for both acting sides.
- **Codebase overhaul and maintainability refactor (2026-11-23/24):** these produced the architecture
  analyzers (determinism, stage order) and the slice plan. Both direction papers stay in the tree
  because the analyzers cite them.
- **Stage 3 S3-1 to S3-9** (#600, #613, #635, #639, #642). Stage 2/3 HTTP progression W4 to W6
  (#648 to #650). Turn-boundary events and End of Turn with the Turn 2 prelude (B1 to B4, #643,
  #646). Fresh turn boundary over HTTP (#651, #652). Per-stage CP ledger rollover versioned (#654).
- **Open-for-seat** read-only route with Pending catalog (#628, issue #621). The contract stays at
  [`plans/2026-11-25-open-for-seat-contract.md`](../work/plans/2026-11-25-open-for-seat-contract.md).
- **Checkpoint (2026-11-26, #669):** the HTTP Host traverses all **112 Turn 1 catalog positions**
  for both sides of Stages 1–3 and stops at the open Turn 2 Reserve.

## 3. Sequence executor migration (2026-11-25 → 11-29)

Goal: derive what is pending from one history cursor, keyed by **occurrence**, instead of scattered
per-stage state.

| Step | PR | Change |
| --- | --- | --- |
| S0–S2 | #605–#607 | Real-session drivers, a shadow derivation of Pending from the catalog cursor, and an equivalence oracle |
| S3 | #692 | `ComputePending` derived from the history cursor |
| S4 | #694 | `QueryCheckpoint`/`ReconstructOne` keyed by derived occurrence |
| — | #695–#698 | Preamble, Reaction and Stage 1/2/3 events retained by occurrence |
| S5e | #700 | Truck Convoy and Post-Combat tails moved onto the occurrence store |
| S6b, S7b, S7c | #710, #709, #717 | Host/observation/open-seat consumers, tail routing and command builders moved onto the typed key |

Native Reaction (E4b, #672 to #677) landed in the same window. See [combat delivery](combat-delivery.md).

## 4. Turns 2 and 3 and the Technical Preview (2026-11-28 → 12-19)

- Successor-turn first side (T3, #682). Seat-filtered observation v2 (T6, #685; contract
  [`specs/campaign-seat-observation-v2.md`](../specs/campaign-seat-observation-v2.md)).
- **Turn 2:** A1 (#724), A2-1 (#736), A2-2 (#737), A3 second side and Stage 2 preamble (#752), and
  A4 later stages plus Turn 3 entry (#756). **Turn 3:** A5a (#783) and A5b (#784, play to the final
  result).
- **Preview:** embedded local play pilot (#680) → one-command local play (#747) → self-contained
  hot-seat bundles (#755). Full-game HTTP bot soak with per-step offer checks (#751; see
  [bot soak](../work/full-game-bot-soak.md)). README, simplifications and acceptance checklist (#770).
  Final tally (#771), launcher on Race to the Wells v2 (#773) and rehearsal automation (#780; see
  [rehearsal](../work/preview-rehearsal.md)).

## Lessons

1. Driving the **whole** chain as a real player with no backdoors found gaps that unit tests never
   showed, for example missing owner openings and System steps that never drained.
2. Offer/validator drift is the main recurring bug class: offers the Host advertises but then refuses
   (#704/#707, #716/#719, #718/#720). Single-source legality is hardening item #726. See the
   [hardening register](../work/2026-11-engineering-hardening-register.md).
3. Keying by occurrence made Stage 2/3 and later turns mostly additive.

## Restoring a file

```bash
git ls-tree -r --name-only docs-archive-2026-12-19 -- docs/work/plans | grep -E 'mts-|stage3|stage-entry'
git show docs-archive-2026-12-19:docs/work/plans/2026-11-22-engine-release-session-summary.md
```
