# Technical Preview rehearsal

From a fresh clone on macOS arm64/x64 or Linux x64 glibc, use Bash, Git, Python 3.11+,
.NET 10 SDK, Node 22, npm 10 and Chromium's system libraries. Allow network access for
restore, npm and Playwright's Chromium install. Use one run at a time per checkout.

```sh
scripts/rehearse-preview.sh
scripts/rehearse-preview.sh --seeds 20 --output "$HOME/preview-runs"
scripts/rehearse-preview.sh --dry-run
```

Choose the first command for seeds 100–102 or the second for the full 100–119 gate.
The dry run prints the plan only. Each run prints its private report directory under
the system temporary directory or the given parent outside Git. Read `summary.txt`,
build logs and `soak/report.json` there. Normal build products and the native ZIP use
the existing build scripts' paths. Temporary saves, launch files, browser output and raw
Host logs are discarded. Keep the reports private.

- Checkout and native launches use OS-assigned loopback ports. A test opener passes
  the launch file to Chromium. Checks cover health, Wells v2 setup, single-use ticket,
  both seats' Turn 1 actions and same-origin browser traffic. A separate GT1 run
  checks the bundle's Turn 2 checkpoint across restart.
- Packaging checks notices, SHA-256, allowed resources and files. The endpoint scan
  covers literal URLs in browser assets, launcher and Host settings.
- The [#751 soak](full-game-bot-soak.md) uses its own real HTTP Hosts and SQLite
  journals for each seed. It needs private copies for alternate offers, cold replay
  and tamper checks. It cannot attach to the launcher's fixed seed 100 campaign.
  It runs serially to game end and samples replay every ten submissions.

Exit 1 means a failed check. Exit 2 means invalid usage or unsupported setup.
Exit 0 permits PENDING items. A lone `no-owner-option` at Turn 3 Stage 1 weather
(observed on seed 100 at `452e84fe`) or Stage 2 initiative declaration leaves
terminal acceptance pending. Refusals, other dead ends, missing evidence and step
limits fail. A short run cannot pass the 20-seed gate.

Complete the [acceptance checklist](preview-acceptance.md) separately for two-person
play, result screen, disclosure accuracy, default browser, offline and outbound traffic
checks and the other native platform. Windows is experimental and not covered.

Run offline tooling tests with `python3 -m unittest discover -s scripts/preview`
and `shellcheck scripts/rehearse-preview.sh`.
