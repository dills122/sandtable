# History: scenario data, rulings and the rights pivot (August–December 2026)

**Era:** 2026-08-15 (first rules-material spike) to 2026-12-03 (Race to the Wells terminal rule).
**Status:** the historical-scenario transcription track is **closed and superseded**. The Technical
Preview ships only invented content (Race to the Wells). This page replaces about 1,240 removed
files: research registers, ruling ledgers, map and setup checks, independent re-readings, logs and
JSON worksheets. The originals are in the `docs-archive-2026-12-19` tag. **Rights and licensing
documents were not removed.** See [What stays in the tree](#what-stays-in-the-tree).

## Timeline

| Date | Event |
| --- | --- |
| 2026-08-15 | Rules-material spike approved as the fidelity baseline. Mechanics without an accepted ruling stay unsupported rather than approximated. |
| 2026-08-29 | CONTACT-001 ZOC/Reaction ruling lock: five rulings accepted. |
| 2026-10-18 | Six-turn Land scenario surface inventory (the "Graziani" scenario). Research only, not an MVP-GATE-01 freeze. |
| 2026-11-12 → 11-18 | Intensive transcription track toward a playable RC on that scenario. It covered a scenario obligation register, map identity, initial supply, victory evidence, weather, arrivals, formation setup, convoy, patrol, rail and abstract logistics. It produced a numbered ruling ledger (`RUL-GRA-*`, through RUL-GRA-29 on 2026-11-18), about 90 hex six-side visual audits, and about 550 review files. Most were same-scan re-readings, not independent sources. |
| 2026-11-16/17 | Readiness and combat-obligation plan, the RC exhaustive status and the engine capability deep audit. These found that the scenario needed far more engine surface than existed (Stage 2/3, later turns, rail, repair, patrol, victory). |
| 2026-11-25 | Reviewer kit for blind second readings (#622). Rights and provenance memo (#624). Victory/End of Turn ruling packet (#608). Logistics obligations classified (#609). |
| 2026-11-28 | Rights groundwork (#679): a report-only `scripts/source_derived_guard.py`, a tracked-file inventory and counsel questions. Rights disclaimer and non-ownership notice (#699). Direction: concede rule fidelity for the first release; any future data uses a clean-room process. |
| 2026-11-28/29 | Invented **Race to the Wells** scenario: fixture (#701), campaign registration (#702), tally (#706), contact-lab variant (#713). The repository stays public with the disclaimer, and a private fallback is kept. |
| 2026-12-02 | Rights position relaxed for the free Technical Preview: binaries may ship with the disclaimer; no images, art or text from the original game. |
| 2026-12-03 | Terminal rule: the side holding more wells at the end of Turn 3 wins; a tie is a draw. See [wells terminal result](../work/wells-terminal-result.md). |

## Decisions

- **Fidelity is conceded for the Technical Preview.** Rules the engine does not model are listed in
  [disclosed simplifications](../preview-disclosed-simplifications.md). They are never silently
  approximated.
- **Clean-room only.** Future scenario data must come through a clean-room process that keeps the
  rights questions separate. The removed worksheets are not an input for new content.
- **The engine ships without the original game's data.** Pinned historical fixtures in
  `docs/specs/fixtures` remain only because tests and verifiers read them (see the allowlist in
  `scripts/source_derived_allowlist.json`).

## What stays in the tree

- Rights and licensing: [counsel questions](../work/2026-11-counsel-questions.md),
  [rights and provenance memo](../work/plans/2026-11-25-rights-and-provenance-memo.md), the three
  2026-11-17 rights status/contact notes under `docs/work/plans/`, and the tracked-file provenance
  inventory under `docs/work/` that `NOTICE` cites. The root `README.md`, `NOTICE`,
  `LICENSE` and disclaimer are untouched.
- Reviewer-kit inputs: for each of the 17 packets under `docs/work/plans/graziani-*-review/`, the
  manifest, the first reading and the blank template, plus the comparator, the review status and the
  ruling decisions that `scripts/graziani-reviewer-kit/` and its tests read. Independent re-readings
  and comparison outputs are in the tag.
- Specs that the README or tech design cite (scenario arrival, setup draft, map transcription and
  authority/forces contracts) stay in `docs/specs/`.

## Lessons

1. Months of transcription were spent before anyone asked whether the engine could play the
   scenario at all. Run the capability audit **first**.
2. A second reading of the same scan is not an independent source. Label it as such. The ledger
   did this consistently, which made the archive trustworthy.
3. Settle rights before data work, not after.

## Restoring a file

```bash
git ls-tree -r --name-only docs-archive-2026-12-19 -- docs/work/plans docs/work/reviews | grep -i graziani
git show docs-archive-2026-12-19:docs/work/plans/2026-11-17-rc-exhaustive-status.md
```

Treat restored worksheets as rights-sensitive. Do not copy their values into new content.
