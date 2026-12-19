# Contributing to Sandtable

## Before You Start

1. Create a feature branch (for example, `codex/my-change`); do not work directly on `main`.
2. Read `AGENTS.md`, `tech-design.md`, and `naming-overview.md`.
3. Keep changes inside the owning project boundary.
4. Update contracts and design documentation before dependent implementations.

## Local Setup

Install the .NET SDK selected by `global.json`, then run:

```sh
dotnet restore Sandtable.slnx
dotnet build Sandtable.slnx --no-restore
just test-suite contracts
```

[Project setup](README.md#getting-started) and the
[Exercise Runner runbook](docs/runbooks/exercise-runner.md) cover local commands.

`just setup` performs the version check and restore. Use focused suites during iteration;
`just check` runs the full local quality gates (roughly an hour). `just check-fast` runs the same
gates with every CI-compatible shard run concurrently, bounded by this machine's real CPU/memory,
and drops the one known ~29m43s Orleans outlier. See
[local testing](docs/runbooks/local-testing.md) for project/class/method selection and CI chunks.
Native Microsoft.Testing.Platform requires `--solution` for solution tests and `--project`
for individual test projects; a bare positional path is not supported.

`just check` does not run the retained Python Combat contract oracles. Their known source-pin and
recursive-admission failures remain open, with maintenance deferred; remaining bounded oracle
timeouts are unverified. Read the [verification inventory](docs/research/combat-verification-pin-maintenance.md)
when working on Combat contracts and report each original command's outcome separately from
supplemental semantic probes.

## Development Rules

- Keep Umpire logic deterministic and free of remote I/O.
- Treat intelligence results as untrusted proposals.
- Keep protobuf field numbers stable and reserve removed fields.
- Carry decision ID, state version, and ruleset hash through the decision boundary.
- Use explicit deadlines and cancellation for remote calls.
- Add a focused failing test before implementing behavior.
- Do not add prerelease dependencies without an explicit, documented decision.

## Pull Requests

Before requesting review:

```sh
dotnet format Sandtable.slnx --verify-no-changes --no-restore
just test-suite host # Example: choose suites affected by your change.
```

Add boundary checks when authority/privacy changes; include affected consumers for Core/contract
changes. CI must pass exhaustive coverage on the exact head before merge. Use `just check` for
full local checkpoints or uncertain impact, rather than every edit.

Include the motivation, affected boundaries, contract or persistence impact, test evidence, and any
remaining risk. Generated protobuf output belongs under `artifacts/obj` and must not be committed.
The [optional OCR scrutiny pilot](docs/runbooks/optional-code-review.md) runs only on labeled,
ready PRs after its repository secret is configured; it cannot replace focused tests or
independent review.

## Documentation ownership

Update README for setup/product changes, technical design for architecture, naming for vocabulary,
and the roadmap for delivery status. Keep plans, handoffs, review logs and run evidence in the pull request or
issue, not in the tree; link new truth documents from the
[documentation index](docs/README.md) and avoid copying a task ledger into each overview.
The [first-release audit](docs/research/2026-10-05-first-release-audit.md) distinguishes the current
engine boundary from the planned playable release.

Codex-managed worktrees seed Git-ignored AI Central context through
`.codex/environments/environment.toml`. The default shared checkout is `$HOME/.ai-central`;
set `AI_CENTRAL_HOME` for another location. The allowlisted seeder preserves worktree-owned files.

CI row discovery validates the compiled xUnit `4.0.2` formatter and the reviewed data
providers before preparing complementary Core shards. The C# helper and Python proof reader
both accept only this reviewed version. New or removed rows do not require timing-weight registration;
see the [manifest guide](.github/scripts/long-suite-weights.md). For a future runner upgrade, compare actual discovery,
provider rows and formatter controls before changing both guards; unknown versions fail closed.
See the [xUnit release notes](https://xunit.net/releases/v3/4.0.2).

CI retains xUnit XML timing reports for 14 days. Executed CI shards also enable .NET triage
crash dumps and JSON crash reports under `artifacts/ci/<shard>/diagnostics/`, with process ID
and timestamp in each dump filename. Dump creation diagnostics stay in `execution.log`.
These files are retained by the shard artifact upload, including on failure. A nonzero process
exit or missing final XML report still fails coverage; progress and crash files cannot satisfy it.
See [the runtime crash capture settings](https://learn.microsoft.com/en-us/dotnet/core/diagnostics/collect-dumps-crash).
To collect XML locally, append
`--report-xunit-xml --results-directory artifacts/test-results` to the test command. See
[test runtime measurements](docs/research/test-runtime-optimization.md). Package versions are
centralized in `Directory.Packages.props`; build/analyzer settings are in `Directory.Build.props`
and `.editorconfig`. Warnings are errors. Keep generated `artifacts/bin` and `artifacts/obj` out of Git.

## License

Sandtable code is licensed under Apache-2.0. Contributions are accepted under the same license, as
described in section 5 of the license; no CLA is required. Do not contribute material that is not
yours to license. Do not add original art, scans, or rulebook pages. Source-derived game data
(tables, rosters, map data, or chart transcriptions) may not be contributed without prior
maintainer review; see the README's "Material not licensed under Apache-2.0".
