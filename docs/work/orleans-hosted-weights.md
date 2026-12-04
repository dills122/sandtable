# Refresh ordinary Orleans CI weights

Run from the repository root on the revision whose rows you want to plan. The
preflight reads `shard_count` and the relative `weights` path from
`.github/scripts/orleans-plan.json`. Build the Release test assembly so discovery
sees the current theory cases. Sign in to GitHub CLI with read access to the
repository's Actions runs and artifacts.

```sh
dotnet build tests/Cna.OrleansHost.Tests/Cna.OrleansHost.Tests.csproj -c Release
python3 .github/scripts/orleans_hosted_weights.py --runs 3 \
  --output /tmp/orleans-candidate.json --report /tmp/orleans-hosted-report.json
python3 .github/scripts/orleans_partition.py check-plan \
  --weights /tmp/orleans-candidate.json
```

The refresh samples the latest three successful hosted Orleans matrices from main
pushes and three from pull requests. Adjust `--runs` to change the count per
source. Only runs that executed Orleans count toward this limit. Each sample uses
the final workflow attempt, checks all shards against their plans and passing XML,
and reads each passing row's xUnit duration. The report records the tested SHA,
run ID and attempt, the maximum observed seconds per current display name, and all
rows without a passing measurement. Expired or incomplete artifacts produce an
error.

The weight file maps full method names to seconds. A theory stays on one shard.
For each fully measured method, the proposal sums raw per-row hosted maxima and
retains any larger committed timing floor. An independently selectable fact
contributes its own maximum. The 70% planning budget provides headroom. If any
case lacks timing, the refresh writes both files, omits that method from the
proposal and exits nonzero. Review the missing names before adopting a proposal. A
newly discovered method needs a measured weight from its owner. An added case on
an existing theory shares its method key, so refresh that method when changing its
cases.

Ordinary CI runs `check-plan` immediately after the shared build. It fails if a
discovered method lacks a weight or the slowest shard exceeds 756 seconds (70% of
the 1,080-second attempt cap). Use `--budget-fraction` for headroom experiments.
CI reads the optional Actions variable `ORLEANS_PLAN_BUDGET_FRACTION`. The matrix,
executor and aggregate verifier use the same plan file. A failure lists the
slowest shard's rows and each method over budget, including its theory cases. If
one method exceeds the budget alone, increasing the number of shards cannot solve
it while its cases stay together.

Review the candidate diff and the proposed shard totals with the weight-file owner
before applying a refresh. On a runtime deadline, the shard artifact contains
`orleans-timeout.txt` with the shard number, active rows and planned rows without
an observed finish. The aggregate verify job prints this evidence from the same
workflow SHA and attempt, even if the runner produced no XML. If a hosted shard
exceeds 918 seconds (85% of the attempt cap), increase the shard count by one and
check the resulting plan.
