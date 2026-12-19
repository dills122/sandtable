# Embedded local play

## Play from a checkout

On macOS or Linux, build once from the repository root with `scripts/build-play.sh` using
the .NET 10 SDK, Node 22 and npm 10. For each play session run:

```sh
scripts/play.sh
```

Play needs Bash and the .NET 10 ASP.NET Core runtime. The script starts the built DLL directly.
The default browser opens Race to the Wells v2 and loads both seats using the
[bundle launch ticket](technical-preview-bundles.md#contents-and-checks). For manual
launch, run `SANDTABLE_PREVIEW_BROWSER=0 scripts/play.sh`. If the browser does not open,
open the printed IPv4 loopback URL. If setup appears, select **Open local seat file**
and choose the printed `seats.jsonl` file. Pass the device at the hand-off screen. The browser reads the file locally
and uses the existing seat-authenticated API. Both the UI and HTTP API use the same OS-assigned
port. Orleans also uses a private loopback silo port and disables its client gateway.

The equivalent SDK command after the build, from the repository root, is:

```sh
DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=true \
  DOTNET_ENVIRONMENT=Development ASPNETCORE_ENVIRONMENT=Development SANDTABLE_PREVIEW_BROWSER=1 \
  dotnet run --project src/Cna.OrleansHost/Cna.OrleansHost.csproj -c Release \
  --no-build --no-restore --no-launch-profile -- --play
```

Press Ctrl+C to close the Host. Relaunch with the same scenario and save directory.
A browser refresh requires selecting the renewed seat file.
Credentials expire after two hours. Restarting renews both seats and revokes the previous
pair. The journal preserves committed decisions. Existing round deadlines use wall-clock time,
including time while the Host is stopped.

## Save and recovery

The default `SANDTABLE_PREVIEW_SCENARIO=wells-v2` uses seed 100 and saves in
`~/Sandtable Saves/Race to the Wells v2/`. Run `SANDTABLE_PREVIEW_SCENARIO=combat-gt1 scripts/play.sh`
for the original demo and its `~/Sandtable Saves/Technical Preview/` folder. The same
selector applies to bundles. Other values fail before opening a save.
Set `SANDTABLE_LOCAL_PLAY_DATA` to a separate absolute path per campaign to override
these defaults. A new directory starts with mode 0700. Existing save directories must be private. The Host holds the pilot's exclusive
directory lock until exit, including while it creates the campaign and renews credentials.
The generated `operator.key` and `seats.jsonl` are private files (0600). Keep them out of logs,
recordings and bug reports. The terminal prints only the URL and the seat-file path.

Back up or restore the **whole directory with the Host stopped**, including its host identity,
journal and SQLite sidecars. Use the same checkout/build when resuming. To start a new campaign,
select a fresh directory. A second Host pointed at a running campaign will refuse to start.

The Host runs in Development with the existing v2 loopback and same-origin request checks.
Local play skips service discovery and OpenTelemetry; the prebuilt UI uses local fonts and
same-origin requests. The build copies the project's LICENSE and NOTICE, generated third-party
notices and Field Atlas font/icon licenses into the static bundle's `notices/` directory.

## Connected verification

After building, install the Chromium revision for the pinned Playwright version if needed
(`npx playwright install chromium` from `src/Cna.Maproom`). From the root run:

```sh
python3 scripts/test-embedded-play.py
```

The probe intercepts the desktop opener and opens its private file in Chromium with
`e2e/demo.connected.ts`. On a fresh save it checks both Wells seats submit Turn 1 choices.
On a separate save it selects `combat-gt1`, plays the original
last-choice route, records the operator-only verified checkpoint, sends SIGINT, and starts
another Host over the same save. It compares the full verification response, then loads
the renewed seats in a fresh browser and checks the still-open Turn 2 Reserve choice.

### GT1 measurements on macOS 26.6.2 arm64

Two independent runs of the Release build with .NET SDK 10.0.400, Node 22.23.3 and the pinned Chromium browser.
Startup is elapsed time from spawning the launcher until an HTTP request reads the Maproom
entry page and seats are ready. All launches used fresh processes with normal OS file caches.
RSS is sampled for the Host process alone. Disk is allocated space reported by `du -sk`.

| Measurement | Run 1 | Run 2 |
| --- | ---: | ---: |
| First launch into an empty save | 2.88 s | 2.22 s |
| Host RSS at first readiness / Turn 2 checkpoint | 244,816 / 272,752 KiB | 248,336 / 326,144 KiB |
| Fresh process over the saved Turn 2 checkpoint | 8.14 s | 3.08 s |
| Host RSS at restart readiness | 356,368 KiB | 351,840 KiB |
| Release Host directory including Maproom / Maproom subtree | 93,116 / 1,276 KiB | 93,116 / 1,276 KiB |
| Save directory after clean shutdown | 3,316 KiB | 3,316 KiB |

All four browser sessions passed. The last-choice run accepted 60 submissions over all three operation
stages with six phase reviews. Before and after restart the verified head matched, including
chain and reconstruction hashes, 106 events, canonical byte count, Turn 2 and
`land.position.operation-1.first-player.reserve-designation`. Reopening that choice submitted
zero actions. The browser made no off-origin HTTP requests during the probe. Neither Host log
contained the operator secret or seat bearer strings. Shared runtime and browser installation
sizes are excluded. A separate launch with just Bash, dirname and dotnet on PATH served
Maproom and created two private seats. The documented SDK command also passed that smoke check.

## Phase 2 bundles

See [self-contained play bundles](technical-preview-bundles.md) for build commands, archive
checks, platform results, and the outstanding native validation steps.

## Binary distribution blocker at the end of Phase 1

Phase 1 delivered checkout-local play while the owner considered a Core split or build
exclusion. On 2026-12-02 the owner allowed free Technical Preview bundles carrying the
existing disclaimer, NOTICE and non-affiliation statement. The decision is recorded in
[issue #746](https://github.com/dills122/sandtable/issues/746).

On macOS arm64 with SDK 10.0.400 at implementation commit 99d1c9ad, I inspected the three project DLLs under `artifacts/bin/Cna.OrleansHost/release/` using PE/CLR metadata and manifest stream lengths. No data values were extracted.

- `Cna.OrleansHost.dll` references `Cna.Core.dll` and `Cna.ServiceDefaults.dll`. Host and ServiceDefaults have zero manifest resources.
- `Cna.Core.dll` is 8,628,736 bytes, SHA-256 `bc338565850c9a8cd2e3829e67d5d56c5cbfa1da2db9d105f335bc17223f3def`, with 42 manifest resources. The two confirmed historical resources are `Cna.Core.Content.HistoricalMap.hexes.v1.json` (780,776 bytes) and `Cna.Core.Content.HistoricalMap.hexsides.v1.json` (594,672 bytes). Core defines their loader, `Cna.Core.Content.Cna1979HistoricalMap`. The linked resource `Cna.Core.Content.Fixtures.combat-content-v7.canonical.json` is also present (10,339 bytes) and falls under the README's conservative fixture inventory.
- The six compiled table holders in `Cna.Core.Rules` are `Cna1979CombatAdjudication`, `Cna1979Weather`, `Cna1979Breakdown`, `Cna1979Movement`, `Cna1979InitiativeRatings` and `Cna1979HistoricalTerrainEffects`. The compiled fact holders in `Cna.Core.Content` are `Cna1979GrazianiSourceFacts`, `Cna1979GrazianiCounterFacts` and `Cna1979GrazianiCairoSourceExcerpt`. All nine appear in Core's TypeDef table as abstract/sealed static classes. The existing source inventory classifies what those definitions carry. A manifest-only scan misses compiled literals.

## Original Phase 2 estimate

Estimates are engineer-hours, exclusive of certificate procurement and external reviews.
The RC plan estimated 8–30 hours for the local store decision and 20–40 hours for a versioned
package with hashes, notices and platform matrix. The pilot implemented the embedded store.
The estimate below predates the owner decision.

| Work | Estimate | Acceptance check |
| --- | ---: | --- |
| Per-RID self-contained single-file publish, native SQLite loading and bundled/extracted Angular assets | 8–14 h | Launch offline on clean macOS arm64, Windows x64 and Linux x64 machines with no SDK, runtime, Node or Docker. Keep trimming off until Orleans and Marten reflection paths have coverage. |
| macOS app and signed/notarized DMG, Windows private save ACLs and signed installer, Linux archive/desktop launcher and checksum | 14–26 h | Verify signatures or checksums, run from installed path, preserve a save across uninstall/reinstall and upgrade. |
| Size, licenses and offline installation smoke on each OS | 6–12 h | Record installed, compressed and first-run extraction size separately. Check embedded manifests and assembly content against approved inputs, preserve notices, rerun the connected restart probe. |
| **Total after prerequisites** | **28–52 h** | One independently tested artifact per supported OS/architecture. |

Planning allowance is 120–250 MiB installed per RID including ASP.NET Core and native runtime
files. This is an estimate; clean per-RID publishing must measure compressed download and
extraction overhead before setting budgets. Phase 1 produced no installer or publish output.

The checkout Host depends on `Cna.Core.dll`, which includes historical map resources and
compiled source-derived tables. The campaign and Maproom play assets in this lane use the
existing synthetic demo. An engine-only distribution would require the separate
[content separation work](plans/2026-11-25-content-pack-separation-design.md). Removing loose
scenario files alone cannot produce an engine-only distribution.
