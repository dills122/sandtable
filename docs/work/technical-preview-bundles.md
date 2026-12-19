# Self-contained Technical Preview play bundles

Build from a clean checkout on macOS or Linux with Bash, the .NET 10 SDK, Node 22, npm 10
and Python 3.11+. Run from the repository root:

```sh
scripts/package-preview.sh osx-arm64
scripts/check-preview.sh dist/Sandtable-osx-arm64.zip
```

Omit the RID arguments to build all four targets serially. Use
`scripts/check-preview.sh --inspect-only` for archive checks without native execution. Each build restores the locked
Angular dependencies, builds the preview Maproom once and invokes an untrimmed self-contained
Release publish for each RID. The package uses a separate SDK output tree so the preview-only
Core resource selection cannot affect ordinary builds. The archive uses sorted paths, fixed ZIP
timestamps and explicit Unix permissions. Each ZIP has a matching `.zip.sha256` file in `dist/`.
To check a download manually, run `shasum -a 256 -c Sandtable-osx-arm64.zip.sha256` in its
directory (substitute its RID). Local checksums detect damage to a copy. Signing and release
provenance require a separate distribution step.

Extract the whole ZIP with executable permissions preserved. Read `README-PLAY.txt` and run
the launcher at the archive root. The bundled Host binds an OS-assigned IPv4 loopback port,
starts its private Orleans silo, and opens Race to the Wells v2 by default. Set
`SANDTABLE_PREVIEW_SCENARIO=combat-gt1` for the original combat demo. Saves and renewed seat
credentials stay under the player's home directory. See [save and recovery](embedded-local-play.md#save-and-recovery).

## Contents and checks

The archive includes the Host apphost, native SQLite, Host configuration, hot-seat Maproom,
licensed local fonts, third-party UI notices, play instructions, and verbatim project notices.
Preview builds exclude the linked `docs/specs` combat fixture from Core. The binary still
contains compiled rules tables and historical resources covered by the owner's free-preview
decision in [issue #746](https://github.com/dills122/sandtable/issues/746).

At build time, the packager also checks the Angular input inventory for fixtures, images and
public assets. Core accepts embedded resources only from its two named content directories.
The checker verifies the SHA-256, ZIP integrity, path allowlist, regular-file types and
required text against the checkout. It looks for the excluded fixture payload inside the
uncompressed .NET single-file image. Use the same checkout as the builder. The connected
smoke requires the pinned Playwright Chromium installation on the test machine
(`npx playwright install chromium` from `src/Cna.Maproom`). It extracts the native ZIP into
a temporary path containing spaces, launches it with SDK, Node and Docker absent from its
PATH, checks the private file path sent to the desktop browser and submits Turn 1 choices
for both Wells seats. It then selects `combat-gt1` on a fresh save, plays the last-choice route, stops the
process and launches a fresh process over the saved Turn 2 checkpoint. It compares the full
operator verification response and checks that reopening the choice submits zero actions.

Both launch scripts opt into a two-minute, single-use launch ticket. The desktop opens a
private HTML file in the save directory. That file navigates to the hot-seat page with the
ticket in a URL fragment. Maproom removes the fragment, then exchanges the ticket in a
same-origin POST for both seats. The request body contains only the 64-character ticket. The response disables caching. The terminal and desktop
process arguments contain only paths or the plain loopback URL. Restart renews both seats,
and refresh still supports the private file picker. On Windows the save directory is created
with an inheritable current-user-only ACL. Reopening also checks ownership and access on its
existing files. Platform-independent tests cover save-path containment and the ACL policy for
ownership, links, shared grants, full control and directory inheritance.

## Local measurements

Measurements and saved archives use implementation commit `c28d6412243b5175a0f82be4dae86457dad8c784`
on macOS arm64, .NET SDK 10.0.400 with the 10.0.11 runtime, and Node 22.23.3. The SDK
embeds the Git revision in the Host. Use this commit to reproduce the measured binaries. Sizes below are
bytes in the ZIP and the sum of uncompressed member sizes. SQLite is a native sidecar and
the Host runs in place. The browser and user save are separate. Two local builds from the
same working tree produced identical SHA-256 sums for all four ZIPs, including after moving
aside the SDK output tree and restoring and publishing again.

| Target | ZIP bytes | Installed bytes | Execution evidence |
| --- | ---: | ---: | --- |
| osx-arm64 | 53,035,512 | 143,191,794 | Native connected smoke and restart |
| osx-x64 | 59,844,398 | 140,442,362 | Connected smoke and restart under Rosetta |
| linux-x64 | 59,006,012 | 140,473,496 | Cross-publish and archive check |
| win-x64 | 59,661,194 | 143,809,412 | Experimental cross-publish and archive check |

The native launch into an empty save took 3.44 s to serve Maproom and hand the launch file
to the browser opener. The 60-submission browser run took 42.61 s with six phase reviews.
After SIGINT, process restart took 2.61 s. The verification response matched at Turn 2,
106 events, with zero additional submissions on reopen. The stopped save occupied 3,316 KiB.
The Intel macOS ZIP also ran under Rosetta on the same machine. It started in 10.72 s,
completed the 60-submission route in 64.18 s and restarted in 7.73 s at the same verified
106-event checkpoint. These were fresh processes with normal filesystem caches on a shared machine.

## Native validation still required

- macOS Intel needs an Intel launch, 60 submissions and restart. Both macOS builds need
  downloaded-archive / Gatekeeper testing on a clean Mac, Developer ID signing and notarization
  before a signed release. Normal macOS quarantine policy applies to these local builds.
- Windows x64 is experimental, untested on real Windows. Extract into a path containing spaces,
  double-click Play.bat as a standard user and verify the browser opens with both seats. Check
  the inherited ACLs on the journal, seat and operator files. Try reopening a deliberately shared
  test save and confirm rejection. Verify Ctrl+C, restore, restart and the 60-submission route.
  Authenticode signing and SmartScreen evaluation belong on a Windows release runner.
- Linux x64 needs a clean glibc desktop with a default browser and xdg-open. Check supported OS
  libraries, executable permissions after extraction, offline play, and restart under that user.
- Run all native checks without an SDK, shared .NET runtime, Node or Docker installed on the
  player's machine. The browser test driver can run separately. Keep signing credentials in
  a release environment. Public distribution and third-party runtime notice review remain separate.
