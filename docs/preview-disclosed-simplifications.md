# Technical Preview — disclosed simplifications

[Launch and hot-seat instructions](../README.md#technical-preview) ·
[Acceptance checklist](work/preview-acceptance.md)

## Which game am I playing?

Both launchers start **Race to the Wells v2** (`tp.race-to-the-wells.v2`, seed 100).
Two players share one browser. Set `SANDTABLE_PREVIEW_SCENARIO=combat-gt1` for the
original synthetic combat demo. Its save folder is separate. The three-turn Wells
game is still in progress.

The [scenario generator](../tools/race-to-the-wells/README.md#version-2) supplies invented
terrain, counters, starting positions, combat and retreat data. No published scenario,
historical map or real order of battle supplies those inputs. The older Wells v1 and
contact-lab setups are separate test cases.

The synthetic scenario does not describe everything in the executable. Core still includes
compiled rules tables and historical resources. See the [bundle inventory](work/technical-preview-bundles.md#contents-and-checks),
[disclaimer](../README.md#disclaimer) and [open questions for counsel](work/2026-11-counsel-questions.md).

## Board, forces and result

- **Board.** The 12 × 13 map is reflected across a central desert strip called the Ledge.
  Three tracks cross at wells in `c02-r07`, `c06-r07` and `c10-r07`. A **ridge hexside**
  substitutes for an escarpment on every non-pass crossing, including diagonals. Crossing
  costs extra movement points. It is possible to cross away from a pass.
- **Forces.** Each side starts with 14 foot infantry counters. All use rating 1 and
  10 Capability Points per Operation Stage. There are three stages per turn. No motorized
  forces take part. An empty-board route cost cannot predict arrival through occupied hexes.
- **Final score.** The game ends after End of Turn 3. Whichever side holds more wells wins.
  Equal counts mean a **draw**, even with unequal losses. Count each well once if only one
  side has surviving counters there. Empty and contested wells count for neither side.
  Earlier occupation earns no extra points. The older [Wells tally](../src/Cna.Core/Scenario/WellsTally.cs)
  uses losses to break ties in its own standings. Those standings are not the Preview result.
  This rule is a Preview simplification, not a published victory condition. Both seats
  receive the same result and well counts. No further decision is offered or accepted.

## What the engine and browser cover

| Step | What to expect |
| --- | --- |
| Turn sequence | Wells v2 HTTP games play all three turns to the result. The Host reports the end of the game with an explicit result for both seats. An empty list of actions alone never declares a winner. The browser result screen is in progress. |
| Stage entry | Initiative and weather run. Organization, naval convoy arrival, fleet assignment and fleet repair advance through cases with no obligations. These passes do not simulate active fleet or convoy operations. |
| Movement and Breakdown | Reserve and movement decisions use stage budgets. With no eligible vehicles, Breakdown advances automatically. The Preview omits the full supply, transport, reinforcement, Air and Logistics games. |
| Reaction | Eligible movement can interrupt play for the other seat. That player may see movement, completion or decline choices. Empty windows close automatically and play resumes. Both acting sides have tested paths, including Turn 1 Stages 2 and 3 and Turn 2 Stage 1. A reacting move cannot open a further chain of Reactions. |
| Combat | Players can choose no attack or follow supported attack paths. The bounded infantry case uses a no-effect barrage and offers only **decline** for Retreat Before Assault. Force assignment, assault resolution, post-assault retreat, custody and reserve release are separate steps where applicable. A pre-assault decline does not rule out a later retreat. |
| Repeat and finish | Cycle Control offers Repeat only on supported paths. Turn 1 second-side samples offered Finish only. Turn 2 Stage 1 tests include a second-side Repeat in contact-lab. |
| End of phase | Truck convoy movement passes. **Review and end phase** can confirm up to four passes without activity for Commonwealth rail movement, towing, maintenance and patrol. The Host checks each step separately. |
| Map and hidden information | The connected seat view has location IDs and seat-visible facts. Live hex placement, strengths and well holders need [Host layout work](https://github.com/dills122/sandtable/issues/748). The [development Wells map](../src/Cna.Maproom/README.md#mock-wells-hot-seat-development-only) shows sample data. |
| Seats and saves | Two trusted players share a device. A neutral handoff clears the previous view. Anyone with the seat file can access both seats. Seats expire after two hours. Restart renews them. Decision clocks continue while stopped. Back up the entire stopped save and resume with the same build. |

Maproom submits some single forced choices automatically, including eligible movement and
reserve completions. Players still choose initiative, Reaction, combat selection and reserve
release. See [hot-seat behavior](../src/Cna.Maproom/README.md#hot-seat-v2-lane-hot-seat).

## If play stops

The Host can return HTTP 409 `rule-not-implemented` for an unsupported decision or system
step. This differs from `unavailable` for a missing or stale opening, and from `game-over`
once the result is in. If a fresh offered
choice is refused, neither seat can act while a decision is due, or play stalls before the
result, record the turn, stage, seat, position and choice. Keep seat files and keys private.
Choosing a different action cannot make a refused offer pass acceptance.

The [hardening register](work/2026-11-engineering-hardening-register.md) records earlier
Movement and Reaction failures. [First-side movement](https://github.com/dills122/sandtable/pull/724),
[Reaction](https://github.com/dills122/sandtable/pull/736), [first-side combat](https://github.com/dills122/sandtable/pull/737)
and [second-side play](https://github.com/dills122/sandtable/pull/752) extended coverage.
The [bounded soak](work/full-game-bot-soak.md#turn-2-stage-2-sample) measures specific
histories. [Later stages](https://github.com/dills122/sandtable/pull/756) and full-game
acceptance require separate verification.
