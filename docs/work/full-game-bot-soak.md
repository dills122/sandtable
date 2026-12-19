# Full-game HTTP bot soak

Build the standalone Release harness and run from the repository root. Python 3 orchestrates one .NET process per seed. Each process owns its loopback Hosts and private journals. Run one worker at a time on a shared machine.

```sh
dotnet build tools/Cna.LoadHarness/Cna.LoadHarness.csproj -c Release -m:1
python3 tools/Cna.LoadHarness/soak.py --seeds 20 --first-seed 100 --parallel 1 \
  --scenario wells-v2 --until game-end --replay-every 10 --report json+md --output /tmp/wells-soak
```

Choose a new output directory for each run. `--seed-file PATH` accepts one distinct decimal uint64 per line, including zero. It replaces the consecutive range. The root seed drives engine creation and the existing per-seat SplitMix64 policy through the Exercise seed ledger. The campaign identity depends on scenario and seed. Worker order, parallelism and verification sampling do not draw bot entropy.

The default scenario is the invented `tp.race-to-the-wells.v2`. Use `--scenario standard`, `combat` or `contact` for the synthetic GT1, combat GT1 and contact-lab fixtures. All four use authenticated v2 HTTP for creation, discovery, opening, observation and action submission.

## Stops and findings

`--until game-end` follows discoverable actions until the terminal hook returns a result, an invariant fails, or the `--max-steps` guard fires. `SoakTerminalState.Read` takes the result from the `terminal` object in both seats' observations and records winner and well counts. Differing markers, or a winner that contradicts the counts, are findings. On the Wells packs the final End of Turn has no rollover, and the journal retains the final Post-Combat pass. The other fixtures have no result. At their scenario end both seats receive HTTP 409 with `rule-not-implemented`. An empty nonterminal frontier is a finding. Bounded stops are `stage2`, `turn2-reserve`, `turn2-movement-complete` (#736) `turn2-first-side-complete` (#737), `turn2-stage2-preamble-complete` (#752), `turn2-complete` (Turn 3 first initiative declaration on Wells v2 or contact-lab), and `turn3-stage1-complete` (Turn 3 Stage 2 initiative declaration). Each requires its game turn and exact position. A requested boundary can be unreachable on an older engine.

At each visited state the harness collects both seat observations and discovery, opens every advertised element, and checks the decoded visible cuts against opposing private element, organization and formation identifiers from the fixture. Both complete observations must match their Core seat projections and the v2 envelope. Discovery, opening, acceptance and rejection responses are checked for unexpected fields and seat secrets. It checks for a single owner on ordinary openings. Both unsealed seats can own Force Assignment simultaneously. The soak probes both seals and alternates seat priority on simultaneous cuts. It copies the opened journal, including credentials, revisions and reference key, into an isolated in-memory working set. Each sibling submission crosses the real HTTP action route against a fresh restore. The selected random choice commits on the live Host. The stopping cut's offers are probed without advancing the live game.

Every N submissions, at genesis, and at a stopping boundary, fresh reconstruction must match live reconstruction in both event-stream hash and snapshot bytes. Once native history contains an eligible world hash, a single changed hex digit in a cloned event must yield Core's exact `InvalidHistory` result. The tamper sample count records actual tests. The cycle check compares both seat-visible worlds and all opening cuts, excluding transport revisions and wall clocks. The separate step limit bounds paths without a repeated visible state.

Read `report.md` for per-seed steps, wall time, process CPU and sampled resident bytes. Each seed records SHA-256 for the executed harness, Host and Core assemblies. The commit identifies the checkout at batch start. The resource figures include both Hosts and the bot, and exclude PostgreSQL. `report.json` and each seed's JSON contain the stop position, first dead end if reached, and checked-reference, replay and tamper counts. A refused ref is recorded and the bot can continue with a verified accepted alternative. A failed privacy or replay check, a dead end, or a repeated visible state ends the seed. Its repro command reruns just the seed with a bound of one step past the failing prefix. Choice coordinates identify the opening stage, submit stage, element and index. Opaque refs and credentials are reacquired on replay. Exit zero requires every requested seed to reach its boundary or game end. A guard, infrastructure error or finding exits nonzero.

## Turn 3 Stage 1 sample

On commit `0be0b144`, the Wells v2 SQLite HTTP soak for seed 100 reached Turn 3 at
`land.position.operation-2.initiative-declaration` after 263 submissions. All 1,282 option
probes were accepted, 28 cold replays matched, and 23 one-byte tamper checks returned
`InvalidHistory`. Neither seat exposed hidden information. The soak probed the Stage 2
declaration choices and left the live journal at the declaration. The fresh HTTP tests
also submit the declaration and replay the preamble through first-side Reserve.

Build the Release harness as above and choose a fresh output directory.

```sh
python3 tools/Cna.LoadHarness/soak.py --scenario wells-v2 --store sqlite \
  --until turn3-stage1-complete --first-seed 100 --seeds 1 --parallel 1 \
  --replay-every 10 --report json+md --output "$HOME/wells-100-a5a"
```

## Turn 2 Stage 2 sample

The Wells v2 SQLite HTTP soak for seed 100 reached `land.position.operation-2.first-player.reserve-designation` after 191 steps. All 1,082 option probes were accepted, 21 cold replays matched, and 16 one-byte tamper checks returned `InvalidHistory`. Build the Release harness as above, then run from the repository root with a fresh output directory.

```sh
python3 tools/Cna.LoadHarness/soak.py --scenario wells-v2 --store sqlite \
  --until turn2-stage2-preamble-complete --first-seed 100 --replay-every 10 --output /tmp/wells-100-a3
```

The separate random-legal-full sweep reached this boundary for Wells v2 seeds 100–119 inclusive, the standard and combat fixtures with policy seed 7 and engine seed 12345, and the contact fixture with seed 100. Across those 23 campaigns, all 4,336 submissions were accepted. Fresh HTTP regression fixtures also reached this boundary from GT1 with seeds 2 and 3, from GT12 with seed 12345, and on Wells v2 with seed 106.

## Local PostgreSQL with Docker

Start Docker, then run the same CLI with `--store postgres`. With the connection variable unset, Testcontainers starts a disposable PostgreSQL 16 Alpine container, creates a private database and cleans up on exit.

```sh
env -u SANDTABLE_POSTGRES_HOT_CONNECTION_STRING python3 tools/Cna.LoadHarness/soak.py \
  --store postgres --scenario contact --first-seed 100 --seeds 1 --parallel 1 \
  --until turn2-movement-complete --report json+md --output /tmp/contact-pg-soak
```

An existing local Docker PostgreSQL server also works via `SANDTABLE_POSTGRES_HOT_CONNECTION_STRING` with create-database privileges. Live decisions use the Marten-backed Host. Alternative probes use private copies of the same materialized working set. This manual soak runs independently of required CI.
