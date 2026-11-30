# Race to the Wells content generator

Original, invented V6 scenario data. Regenerate or check the committed canonical fixture and its two source companions from the repository root:

```sh
python3 tools/race-to-the-wells/generate.py
python3 tools/race-to-the-wells/generate.py --check
python3 -m unittest discover -s tools/race-to-the-wells -p 'test_*.py'
```

The default scenario is a 12 × 15 row-offset grid with three wells at `c02-r08`, `c06-r08`, and `c10-r08`. The two halves use the same reflected terrain and placements. Wells and starting zones are identified by the generator configuration and synthetic origin locators; V6 has no location-tag field. The middle row belongs to weather area A; the south half uses B.

`ScenarioConfig` controls the grid, terrain mix, start-zone depth, pass columns, infantry roster (up to 20 per side), ratings, allowance, and end boundary. CLI overrides for size, depth, terrain and roster count allow experimentation using `--output` to avoid overwriting the pinned fixture. Do not change committed bytes without updating the content identity pins and reviewing setup compatibility. The setup `tp.race-to-the-wells.v1` reuses the contested initiative and turn-boundary policies. Its combat and retreat sources bind to the exact fixture hash and supply mirrored synthetic game facts; no new rules or event schemas are introduced.

The approved roster uses foot infantry exclusively; the certified V6 profile does not admit motorized combat units. Each element has 3 CP per operation stage and a single infantry component (four higher-rated counters plus ten standard counters per side). Each turn has three operation stages. The earliest unoccupied-map route from a forward start takes four stages; each baseline start has a route taking six stages. Those are idealized route calculations, not guarantees of playthrough progress, as actual turns depend on occupancy, legal decisions, and the current executor. Every non-pass crossing into the Ledge has a ridge; the diagonal hexsides are included so no unmarked gaps exist.

The [load harness smoke](../Cna.LoadHarness/README.md#race-to-the-wells-scenario-smoke-s3) exercises 20 distinct seeds through the currently supported Turn 2 Reserve checkpoint; its baseline records the engine gap and reproduction instructions.

## Contact lab

`tp.race-to-the-wells.contact-lab.v1` uses a separately pinned V6 pack because initial deployments are part of canonical content. Map, counter identities, policies, and turn boundaries match the original; six counters start on adjacent Ledge/pass hexes (one per hex). Only those six have the CP allowance and rating required by the existing certified force-assignment profile; the other 22 preserve their original facts. Placement alone could reach selection and RBA but not force assignment. The new pack has its own exact-hash combat and retreat companions. Check or regenerate with `python3 tools/race-to-the-wells/generate.py --contact-lab --check` (omit `--check` to regenerate). Existing fixture bytes remain unchanged.

## Version 2

`tp.race-to-the-wells.v2` is a new synthetic scenario identity with 28 all-foot counters using the existing certified role facts. Its 12 × 13 reflected grid retains three wells, the starting-zone depth, and the three-turn boundary. The original and contact-lab identities remain frozen. The v2 allowance is 10 per operation stage and both ratings are 1, since both eligibility and downstream input derivation enforce these existing certified facts. This is content-only admission, not a broader rules profile. The larger allowance also makes ridge entry possible; the ridge remains a higher-cost edge instead of an absolute barrier. The mirrored middle band is desert; tracks cross the Ledge at the three wells without extra approach tracks. The movement goldens verify first-turn reachability on the unoccupied board: a direct forward pass route costs 10.5 points over two stage budgets, while a non-pass route costs 14; representative baseline routes cost 14.5–16.5 over two stage budgets. Actual play depends on the existing executor and occupancy. Run `python3 tools/race-to-the-wells/generate.py --v2 --check` to reproduce the separate pack and companions. Use `--race-to-the-wells-v2` in the load harness to select the new pinned setup.
