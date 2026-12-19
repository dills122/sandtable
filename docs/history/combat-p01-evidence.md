# History: Combat P01 evidence arc (October–November 2026)

**Era:** 2026-10-11 (PAC01 review) to 2026-11-17 (last RC status that tracked P01). **Status:**
parked, **not certified**. The nightly proofs still run. This page replaces the
`docs/work/combat-p01-*` evidence and proof notes, the P01 owner-decision packets in
`docs/design/`, and the P01 plans and reviews. All of them are in the `docs-archive-2026-12-19` tag.

## What P01 was

P01 was the bounded **initial-RC Combat profile**: ordinal-two Combat Position on authenticated
campaign histories (the "R03" evidence set of **300 roots**). The goal was a complete support
certificate. That means proving, for every root, that the engine either admits exactly the
legal assault actions or correctly finds no assault.

| Acceptance gate | Subject | Final state |
| --- | --- | --- |
| AC-003 | Action and participant provenance, action matrix | Structural evidence only; the matrix stated `sourceLegalActionExhaustive=false` |
| AC-004 | Result arithmetic and receipt matrix | Bounded offline PASS on the 44 positive rows |
| AC-005 | Geometry | Draft executable proof; admission unsupported |
| AC-006 | Surrender and RBA boundary | Partial; the 300 roots contain **no automatic-surrender trigger** |
| AC-007 | Outward privacy (owner projection, denial) | v0 scaffold plus owner-approved private field/codec contract (#286); no authenticated equal-visible pair |
| AC-008 | Replay and resources | Two-root fresh-process readback (#281); all-44 in-process prepared/committed cut matrix (#283) |

**Headline numbers:** 300 roots = **44 provisional positive / 256 candidate-absent**, with **0
admitted actions**. The result/settlement subgate (2026-10-17) stayed **unresolved**. The adopted
arithmetic closes all 44 positive rows, but the rules allow voluntary surrender, and the bounded
settlement contract has no admitted path for it.

## Decisions

- **Classification, not certification.** The overnight admission run (2026-10-19, base #283) found
  that AC-003's wording could not certify every legal action while accepted policy excluded probes,
  partial allocation, no-assault, movement RBA and voluntary surrender. The recommended fix was an
  exhaustive *bounded-profile classification*.
- **A1/A2 owner authority.** Decision packets covered the local owner authority (A2), a private
  authority journal and a private owner path (P03a/P03b). These were proposals for owner decision.
  None was recorded as accepted policy in the removed files.
- **Timeouts cannot synthesize a decline.** This is the same fail-closed rule as the rest of Combat.

## What still runs

`ci-nightly-heavy.yml` runs these fresh-process P01 proofs from `docs/specs/`: paid all-44,
all-44 RBA decline and cancel, force-seal, absent matrix and all-prefix reject. They use the
`combat-p01-*-fresh*` child scripts and their tests. Those files, and every P01 schema, fixture and
verifier, are **kept** in `docs/specs/`. Removed: the prose evidence notes, the P01 specification
prose that nothing cites, and one unreferenced helper
(`docs-archive-2026-12-19:docs/work/verify-combat-p01-provenance.py`).

## Why it was parked

On 2026-11-17 the RC status listed the original P01 certificate as **Open** (44/300 rows only
provisional). The 2026-11-21 engine-release scope reset the bar to "both players through the real
Host path, nothing faked" (see [engine release](engine-release-and-executor.md)). From 2026-11-28
the project conceded rule fidelity for the first release and moved to an invented scenario (see
[scenario data and rulings](scenario-data-and-rulings.md)). Certifying P01 is no longer on the
Technical Preview path.

## Lessons

1. Define the certificate's scope as a closed classification **before** collecting evidence.
   Otherwise "exhaustive" can never be proved.
2. Keep evidence roots content-addressed (SHA-256 manifests). That is why this arc can be
   archived without losing reproducibility.

## Restoring a file

```bash
git ls-tree -r --name-only docs-archive-2026-12-19 | grep -i p01 | grep -v '^docs/specs/'
git show docs-archive-2026-12-19:docs/work/combat-p01-result-settlement-proof.md
```
