# Technical Preview acceptance rehearsal

The checklist below is section 1 of the 2026-12-18 swarm plan, verbatim.
Record each outcome separately during rehearsal.

## 1. Definition of done (acceptance, frozen now so goalposts stop moving)
1. Fresh clone: `scripts/build-play.sh` + `scripts/play.sh` (or the macOS bundle) starts one process, opens the browser.
2. Two people, one browser, play Turn 1 -> Turn 3 on the hex map without a dead end, no advertised-but-refused option, then see a result screen (Axis / Commonwealth / draw with well counts).
3. Cold replay equals live; one-byte tamper => InvalidHistory (already true; must stay true).
4. #751 soak reaches the terminal state on all 20 Wells v2 seeds.
5. README/Preview doc lists disclosed simplifications; NOTICE/disclaimer in bundle; no telemetry.
6. macOS arm64 + Linux bundle smoke-tested; Windows labelled experimental.
Anything not on this list is NOT a release blocker: it goes to the hardening register (#733) and does not stop the queue.

## How to run the checks

Use one clean checkout and record `git rev-parse HEAD`, platform, architecture, build
target and outcome for each check. Run commands from the repository root unless noted.
Use a fresh private save for each route. Do not include seat files, operator keys, launch
tickets or private player views in reports. See [current launch behavior](../../README.md#technical-preview).

### 1. Start from a fresh checkout or macOS bundle

On macOS or Linux with Bash, .NET 10 SDK, Node 22 and npm 10, run these commands in
a fresh clone. Set `SANDTABLE_LOCAL_PLAY_DATA` to a new absolute directory to avoid
resuming an existing save.

```sh
scripts/build-play.sh
export SANDTABLE_LOCAL_PLAY_DATA="$HOME/Sandtable Saves/Rehearsal-$(date +%s)"
scripts/play.sh
```

Look for a single Host serving both Maproom and the API on the same loopback port.
Confirm the browser opens with both seats loaded. If it fails, record the failure,
open the printed URL and choose **Open local seat file** with the printed `seats.jsonl`
path. Record manual startup separately from automatic launch.

To resume, rerun just `scripts/play.sh` in the same shell and check automatic seat renewal.
For the macOS alternative, build as in check 6, extract the entire ZIP and open
`Play.command`. Confirm the default browser opens with both seats loaded. Leave the
terminal open. Stop with Ctrl+C and relaunch the same build and save to check resume.

### 2. Play both seats to the result

1. Confirm the live campaign is **Race to the Wells v2**. Check for the 12 × 13 hex map
   and three wells. The optional `combat-gt1` demo and the mocked
   `/hot-seat-wells` route cannot satisfy this check.
   The Host publishes this board, the wells tally, the turn card and each seat's own
   strength in the [seat observation](../specs/campaign-seat-observation-v2.md#race-to-the-wells-v2-scenario-fields)
   ([#748](https://github.com/dills122/sandtable/issues/748)), and the connected map draws
   them. A well reads `unknown` unless your own counter stands on it. The result screen
   is in progress. The Host already reports the Turn 3 result to both seats.
2. Assign Axis and Commonwealth to different players. Use one browser. At each neutral
   handoff, check that the previous seat's view is gone. Pass the device and let the
   named player confirm. Follow the offered decisions, including **Review and end phase**.
   Check that accepted moves update the live map.
3. Follow all three Operation Stages of each turn. Record any advertised choice the Host
   refuses, missing choice when a decision is due, or stall. Capture turn, stage, seat,
   position, option and error code. Use check 4 to probe alternatives at sampled positions.
4. At the end of Turn 3, verify both seats receive the same result and counts. Compare
   them with [well control](../preview-disclosed-simplifications.md#board-forces-and-result).
   The higher count wins. Equal counts give a draw. A refusal or an empty action list
   cannot substitute for the result screen.

### 3. Compare cold replay and reject a one-byte change

Build the harness once. Set `PROOF_DIR` to an absolute, private evidence directory.
Use a new output subdirectory per invocation. Keep the same shell for check 4.

```sh
dotnet build tools/Cna.LoadHarness/Cna.LoadHarness.csproj -c Release -m:1
python3 tools/Cna.LoadHarness/soak.py --scenario wells-v2 --store sqlite \
  --first-seed 100 --seeds 1 --parallel 1 --until turn2-stage2-preamble-complete \
  --replay-every 10 --report json+md --output "${PROOF_DIR:?Set PROOF_DIR}/bounded"
```

Inspect `bounded/seed-100.json`. Require `status` of `boundary`, positive `replayChecks`
and `tamperChecks`, and no findings. The [checks](../../tools/Cna.LoadHarness/SoakChecks.cs)
compare the live and restored event-stream hashes and reconstructed snapshot bytes.
The negative control changes one hex digit in a cloned event's world hash and requires
exactly `InvalidHistory`. Never edit a live save. Repeat these checks on the terminal
run below. The bounded run alone proves only the sampled prefixes.

### 4. Run the 20-seed HTTP soak

After the build in check 3, use the [#751 harness](full-game-bot-soak.md) with Wells v2
seeds 100–119 inclusive.

```sh
python3 tools/Cna.LoadHarness/soak.py --scenario wells-v2 --store sqlite \
  --first-seed 100 --seeds 20 --parallel 1 --until game-end \
  --replay-every 10 --report json+md --output "${PROOF_DIR:?Set PROOF_DIR}/terminal"
```

Require exit zero. Read `terminal/report.md` and `terminal/report.json`. Check all 20
distinct seeds for `status` of `game-end`, a `terminal` result with counts, zero
`offersRefused`, no `firstDeadEnd`, no findings and positive replay and tamper counts.
A step limit or intermediate boundary fails this check. Follow the per-seed repro in
the report for any finding, choosing a fresh output path under `PROOF_DIR`.
`SoakTerminalState.Read` takes the result from both seats' observations and fails the
seed if they differ or if the winner contradicts the counts.

### 5. Inspect disclosures, notices and network activity

- Follow the README link to [disclosed simplifications](../preview-disclosed-simplifications.md)
  and compare the described scenario, limits and scoring with the build under test.
- After packaging, run `scripts/check-preview.sh --inspect-only` from the same checkout.
  This checks ZIP contents, permissions, checksums and required text. In each extracted
  root verify `NOTICE`, `LICENSE` and `DISCLAIMER.txt` including the README non-affiliation
  paragraph. Keep the notices with the bundle.
- In browser developer tools, watch Network from launch through handoff, play and restart.
  Expect local files and same-origin loopback requests only. Check outbound connections
  for the Host process too. Verify play works offline after installation. Flag external
  telemetry even if the request failed. Keep credentials out of network logs.

### 6. Smoke-test native bundles

Use a macOS arm64 machine and a Linux x64 glibc desktop with a default browser and
`xdg-open` on Linux. Add Python 3.11+ to the build prerequisites. On each matching
machine run the [connected smoke](technical-preview-bundles.md#contents-and-checks).

```sh
case "$(uname -s)/$(uname -m)" in
  Darwin/arm64) rid=osx-arm64 ;;
  Linux/x86_64) rid=linux-x64 ;;
  *) echo 'Requires macOS arm64 or Linux x64' >&2; exit 1 ;;
esac
scripts/package-preview.sh "$rid"
(cd src/Cna.Maproom && npx playwright install chromium)
scripts/check-preview.sh "dist/Sandtable-$rid.zip"
```

Confirm the connected browser submits Turn 1 decisions for both Wells seats. The
separate GT1 regression run must reopen the same verified Turn 2 checkpoint after
restart without submitting another action. Also extract into a path
with spaces on each player desktop. Preserve executable permissions. Open `Play.command`
on macOS or run `./Play.sh` on Linux and verify automatic browser launch, handoff, stop
and resume. An archive-only check cannot prove native execution. Check that the README
and bundled `README-PLAY.txt` label Windows x64 experimental and untested.

Record unrelated issues in the [hardening register](2026-11-engineering-hardening-register.md)
([#733](https://github.com/dills122/sandtable/issues/733)).
