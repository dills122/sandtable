# T9 — performance profile and cheap fixes (November 28, 2026)

## Scope and reproduction

Baseline: T2 probe head `f105f748b89e643d17239224157fdf8b81bb3409` (#681), with only
instrumentation. ARM64 macOS, .NET 10.0.400 SDK / 10.0.11 runtime, Release, server GC,
SQLite and in-process Host. All packs are generated synthetic content; see
[T2 measurements](../../tools/Cna.LoadHarness/capacity-probe-results.md) for the shape
construction and evidence limits. No authoritative byte formats, validators' acceptance criteria,
HTTP route gates, or protected exercise/session files are changed by the instrumentation.

```sh
dotnet build tools/Cna.LoadHarness/Cna.LoadHarness.csproj -c Release -p:DefineConstants=CAPACITY_PROBE --no-restore
dotnet artifacts/bin/Cna.LoadHarness/release/Cna.LoadHarness.dll --capacity-probe 60 5 /tmp/t9-before-60.jsonl 20 1
dotnet artifacts/bin/Cna.LoadHarness/release/Cna.LoadHarness.dll --capacity-probe 250 0 /tmp/t9-before-250.jsonl 1 1
dotnet-trace collect --profile dotnet-sampled-thread-time,gc-verbose --providers Sandtable-Performance:0xFFFFFFFFFFFFFFFF:4 --output /tmp/t9-before-60.nettrace -- dotnet artifacts/bin/Cna.LoadHarness/release/Cna.LoadHarness.dll --capacity-probe 60 1 /tmp/t9-trace-60.jsonl 1 1
dotnet-trace collect --profile dotnet-sampled-thread-time,gc-verbose --providers Sandtable-Performance:0xFFFFFFFFFFFFFFFF:4 --output /tmp/t9-before-250.nettrace -- dotnet artifacts/bin/Cna.LoadHarness/release/Cna.LoadHarness.dll --capacity-probe 250 0 /tmp/t9-trace-250.jsonl 0 1
```

JSONL paths must not already exist. Allocations are decimal GB of cumulative process-wide
managed allocations; CPU seconds are differences of process `TotalProcessorTime` (all threads,
including GC). Neither is resident memory. Stopwatch elapsed time is secondary because of concurrent
machine load. No trace listener is enabled during timing runs. Each synchronous diagnostic span
reports inclusive elapsed Stopwatch ticks and executing-thread allocations; nested values must not
be summed to estimate process totals. Fixed operation/stage labels only, no state identifiers or
credentials. `Journal.DiscoveryDraft` counts every attempted draft, including exceptions. The
reconstruct scope is at the harness call site because T3 owns the Core exercise implementation.

The opt-in probe emits SHA-256 of retained canonical fields, reconstructed stream/snapshot hashes,
and exact serialized discovery bytes (including ordering), not payloads. Comparing equivalent
seeded paths before and after fixes tests byte identity independently of elapsed time.

## Baseline timings (listener disabled)

Per call: allocated GB / process CPU seconds. Same-genesis repeated rows use medians. One or two
observations are not a percentile.

| Operation | 60 elements / 400 hexes | 250 elements / 7,000 hexes |
|---|---:|---:|
| Creation | 0.846 / 1.164 | 32.518 / 33.851 |
| Seat issue + redeem | 1.525 / 2.792 | 65.044 / 60.502 |
| First discovery | 3.485 / 3.015 | 339.603 / 232.152 |
| Warm discovery | 3.490 / 2.403 (n=20) | 339.592 / 227.696 |
| Cold open + load | 0.581 / 0.440 (n=21) | 32.522 / 29.104 (n=2) |
| Reconstruct | 1.168 / 0.858 (n=21) | 65.439 / 49.924 (n=2) |

60-shape warm discovery elapsed p50 1.539 s, p95 1.625 s (n=20); cold load p95 0.351 s,
reconstruct p95 0.634 s (n=21). T2 observed a discovery p95 of 3.055 s on the same shape;
this illustrates the instability of wall time alone. Medium creation elapsed 45.162 s (n=1); first discovery elapsed 173.800 s. Its
194-byte reply has the same SHA-256 as the 60-shape reply (`1843cd71032d…`); warm
medium discovery elapsed 155.169 s and had the identical digest. Both medium replay samples
verified identical stream and snapshot hashes.

Five owner submissions on 60 produced prefix samples at 0, 4, 10, 11, 12 and 13 retained
post-genesis events, all verified. Pairwise median slopes using the first load at each prefix:

| Metric | GB / retained event | CPU seconds / retained event |
|---|---:|---:|
| Cold load | 0.503 | 0.371 |
| Reconstruct | 0.430 | 0.310 |

These slopes are not a fit to owner-choice count. Medium-prefix slope is not yet measured.

## Managed allocation and thread-stack profile

`dotnet-trace` 10.0.750501, EventPipe with managed method rundown; TraceEvent 3.1.23 used to
resolve allocation-tick and sample stacks (convert to TraceLog, enumerate `GCAllocationTick`, sum
`AllocationAmount64` by leaf method, select the largest weighted full stack as representative).
Sampled allocation weights estimate bytes; they are not exact GC allocation totals. Thread-time
samples (~100 Hz) on macOS include blocked/GC-suspended threads, not kernel on-CPU samples.
For thread hotspot ranking, restrict to stacks containing `Cna.Core` or `Cna.OrleansHost`, group
by leaf method and count samples. Keep GC safe-point samples visible rather than mislabeling them
as CPU instructions. Process CPU deltas in the separate timing runs are the CPU-time metric.

### 60 elements, one driven submission, two genesis discoveries

Trace allocation sample total 34.298 GB from 305,398 ticks. Five largest allocation leaves:

| Rank | Sampled GB | Leaf and representative caller chain (leaf first) |
|---:|---:|---|
| 1 | 17.252 | `LookupTerrain` ← `Cna1979ContentCompatibilityValidator.Validate` ← `Cna1979ContentV5CompatibilityValidator.Validate` ← `ContentPackV6Validator.Validate` ← `CampaignWorldV6Validator.IsValidCore` ← `CampaignSnapshotV11Validator.GetDiagnostic` |
| 2 | 7.632 | `SZArrayHelper.GetEnumerator` ← `LookupTerrain` ← `ContentPackV6Validator.Validate` ← `CampaignWorldV6Validator.IsValidCore` ← `CampaignSnapshotV11Validator.GetDiagnostic` |
| 3 | 1.213 | `Utf8JsonWriter.Grow` ← `CampaignObservationSerializer.WriteEdges` ← `CampaignContactOwnerVisibleCutV1.Serialize` ← owner-opening registry ← `QueryDiscoveryDraft` |
| 4 | 1.010 | `ContentPackValidator.ValidateOrigins` ← `ContentPackValidator.Validate` ← `ContentPackV5Validator.ValidateCore` ← `ContentPackV6Validator.Validate` |
| 5 | 0.860 | `ContentPackValidator.ValidateTopology` ← `ContentPackValidator.Validate` ← `ContentPackV5Validator.ValidateCore` ← `ContentPackV6Validator.Validate` |

13,371 domain-stack thread samples (234,667 total including idle/background threads):

| Rank | Samples | Leaf and representative caller chain |
|---:|---:|---|
| 1 | 5,605 | `LookupTerrain` ← `Cna1979ContentCompatibilityValidator.Validate` ← `Cna1979ContentV5CompatibilityValidator.Validate` ← `ContentPackV6Validator.Validate` |
| 2 | 4,447 | `Thread.PollGCWorker` ← `Buffer.BulkMoveWithWriteBarrier` ← `ImmutableDictionary.Values.MoveNext` (GC safe-point, not active CPU attribution) |
| 3 | 497 | `Cna1979ContentCompatibilityValidator.Validate` ← `ContentPackSerializer.SerializeCanonical` ← `ContentPackArtifact.Create` ← `CampaignWorldV6Validator.IsValidCore` |
| 4 | 313 | `ContentPackV6Validator.Validate` ← `ContentPackV6Serializer.SerializeCanonical` ← `ContentPackV6Artifact.Create` |
| 5 | 230 | `ContentPackValidator.ValidateOrigins` ← `ContentPackValidator.Validate` ← `ContentPackV5Validator.ValidateCore` ← `ContentPackV6Validator.Validate` |

Representative inclusive scope totals (over the entire traced run, not disjoint):

| Scope | Calls | Thread allocation GB |
|---|---:|---:|
| `ContentPackV6Validator.Validate` | 1,978 | 23.232 |
| `Journal.Load` | 14 | 15.694 |
| `Journal.QueryOpenForSeat` | 4 | 13.902 |
| `Journal.DiscoveryDraft` | 1,344 | 5.707 |
| `CampaignExercises.Reconstruct` (harness) | 3 | 5.213 |
| `Journal.PreviewDrainSystemSteps` | 4 | 4.496 |
| `Journal.ReadVerified` | 3 | 3.714 |
| `CampaignCreationExecution.Execute` | 15 | 3.285 |
| `CampaignContentContext.CreateV6` | 45 | 0.931 |

Movement and selection stages alone allocate 1.583 and 1.499 GB, respectively, over four
query calls—even though the observed genesis answer is a single initiative-order draft, and
only 194 serialized bytes. Thus optimizing only the outward JSON is insufficient.

### 250 elements, one genesis discovery

537.711 GB sampled across 4,947,589 allocation ticks. The trace (including setup, replay,
and one discovery) completed and its discovery and reconstruction fingerprints matched the
untraced baseline. Traced discovery took 308.204 s elapsed / 381.645 s CPU and allocated
339.607 GB; do not use the traced time as the performance baseline.

| Rank | Sampled GB | Leaf and representative caller chain (leaf first) |
|---:|---:|---|
| 1 | 359.447 | `LookupTerrain` ← `Cna1979ContentCompatibilityValidator.Validate` ← `Cna1979ContentV5CompatibilityValidator.Validate` ← `ContentPackV6Validator.Validate` ← `CampaignWorldV6Validator.IsValidCore` |
| 2 | 142.193 | `SZArrayHelper.GetEnumerator` ← `LookupTerrain` ← `ContentPackV6Validator.Validate` ← `CampaignWorldV6Validator.IsValidCore` ← `CampaignSnapshotV11Validator.GetDiagnostic` |
| 3 | 4.615 | `Utf8JsonWriter.Grow` ← `CampaignObservationSerializer.WriteEdges` ← `CampaignContactOwnerVisibleCutV1.Serialize` ← owner-opening registry ← `QueryDiscoveryDraft` |
| 4 | 4.551 | `ContentPackValidator.ValidateOrigins` ← `ContentPackValidator.Validate` ← `ContentPackV5Validator.ValidateCore` ← `ContentPackV6Validator.Validate` |
| 5 | 2.676 | `ContentPackValidator.ValidateTopology` ← `ContentPackValidator.Validate` ← `ContentPackV5Validator.ValidateCore` ← `ContentPackV6Validator.Validate` |

220,804 domain-stack thread samples (3,100,252 total including idle/background threads):

| Rank | Samples | Leaf and representative caller chain |
|---:|---:|---|
| 1 | 151,561 | `LookupTerrain` ← `ContentPackV6Validator.Validate` ← `CampaignWorldV6Validator.IsValidCore` ← `CampaignSnapshotV11Validator.GetDiagnostic` ← `CampaignContactOwnerMovementCut.Project` |
| 2 | 28,188 | `Thread.PollGCWorker` ← `Buffer.BulkMoveWithWriteBarrier` ← `ImmutableDictionary.Values.MoveNext` ← `Enumerable.TryGetSingle` ← `CampaignContactAdjacencySource.Derive` (GC safe-point) |
| 3 | 9,064 | `Cna1979ContentCompatibilityValidator.Validate` ← `Cna1979ContentV5CompatibilityValidator.Validate` ← `ContentPackV6Validator.Validate` |
| 4 | 6,639 | `SpanHelpers.SequenceEqual` ← `CampaignElementMovedV3Factory.FindEdge` predicate ← `CampaignContactAdjacencySource.Derive` predicate ← `Enumerable.Any` ← `CampaignContactAdjacencySource.Derive` |
| 5 | 5,024 | `ContentPackV6Validator.Validate` ← `CampaignWorldV6Validator.IsValidCore` ← `CampaignSnapshotV11Validator.GetDiagnostic` ← `CampaignContactOwnerMovementCut.Project` |

| Scope | Calls | Thread allocation GB |
|---|---:|---:|
| `ContentPackV6Validator.Validate` | 599 | 436.794 |
| `Journal.QueryOpenForSeat` | 1 | 339.597 |
| `Journal.DiscoveryDraft` | 1,286 | 223.636 |
| `Journal.Load` | 4 | 130.085 |
| `movement` stage | 1 | 93.825 |
| `combat-selection` stage | 1 | 92.274 |
| `Journal.PreviewDrainSystemSteps` | 1 | 83.439 |
| `CampaignExercises.Reconstruct` (harness) | 1 | 65.438 |
| `CampaignCreationExecution.Execute` | 5 | 60.396 |
| `Journal.ReadVerified` | 1 | 32.521 |
| `CampaignContentContext.CreateV6` | 5 | 5.720 |

Repeated static-content validations on a single genesis call sequence are not justified by changing
state: the same immutable pack is reused. Terrain lookup and its enumerator account for
501.640 GB (93.3% of sampled allocation) on medium. Adjacency scanning and visible cut
serialization are independently measured residuals to revisit after eliminating repeated content
work. Spans above overlap; they are not additive.

### Current decision

First target repeated validation of immutable content and rebuilding its legacy artifact. The
small trace directly identifies both, with terrain lookup and its enumerator accounting for
24.884 GB of sampled allocation (72.6%). World and snapshot validation must continue to run;
only immutable content facts should be reused. Do not change the protected snapshot validator.

The 250 trace confirms the same root cause at much larger scale. Post-fix measurements will
be added in subsequent PRs. No performance fix is included in this phase.

## Verification of instrumentation

- Opt-in Release harness build passed (zero warnings/errors); both traced and untraced probe
  runs exited 0, with verified reconstruction.
- Focused `CampaignPerformanceSpanTests`: 1 passed, 0 failed. Event payload includes only
  diagnostic name, ticks and thread allocations.
- `FrozenTurnBoundaryIdentityTests`: 1 passed, 0 failed; existing setup and event stream pins unchanged.
- After integrating main `7e3256ad` (#681 squash, including #677), diagnostic and frozen identity
  tests passed again, and `NativeReactionPendingTests`: 26 passed, 0 failed.
- No full solution or Postgres gate run locally. The 250 prefix slope and 1,000 genesis follow-up
  are deferred until the first cheap fix makes those probes reachable.

## Status before fixes

- **RED overall latency:** medium creation alone exceeds 2 s; medium p95 not measured. Small
  same-genesis discovery p95 was below 2 s in this particular run.
- **RED growth:** T2 fixed-topology 250→1,000 genesis was ~2.94–3.08x wall time per doubling;
  60→250 has different topology and cannot isolate element scaling.
- **RED prefix:** measured nonzero replay slopes; no evidence of bounded incremental verification.

## Fix 1 — reuse immutable v6 validation

`ContentPackV6Validator.Validate` now memoizes the immutable definition's validation result in a
weak-key table with thread-safe lazy publication. A definition is validated before it can acquire
its canonical artifact hash; thereafter reference identity is a stricter reuse boundary than the
hash alone. This does not share validation across independently parsed objects, even if their
hashes would match, and never keys by pack ID. A new or invalid definition cannot borrow another
pack's success. Weak lifetime avoids an unbounded process-global hash registry. The underlying
validator, canonical writers, issue ordering and snapshot/world validation are unchanged.

Rerun after the cache alone, on main `7e3256ad` plus instrumentation and this change. The
same-genesis and first submitted event fingerprints below also guard against the incorporation
of #677 since the original T2 profile base. Each cell is allocated GB / CPU seconds; medians for
repeated samples. The 250 baseline had only one warm discovery, so no medium p95 is claimed.

| Operation | 60 before | 60 after | 250 before | 250 after |
|---|---:|---:|---:|---:|
| Creation | 0.846 / 1.164 | 0.274 / 0.468 | 32.518 / 33.851 | 9.189 / 13.949 |
| Seat issue + redeem | 1.525 / 2.792 | 0.548 / 0.879 | 65.044 / 60.502 | 18.381 / 25.987 |
| First discovery | 3.485 / 3.015 | 1.000 / 1.138 | 339.603 / 232.152 | 44.338 / 39.580 |
| Warm discovery | 3.490 / 2.403 | 0.969 / 0.827 | 339.592 / 227.696 | 44.309 / 39.619 |
| Cold open + load | 0.581 / 0.440 | 0.205 / 0.202 | 32.522 / 29.104 | 9.191 / 13.058 |
| Reconstruct | 1.168 / 0.858 | 0.417 / 0.374 | 65.439 / 49.924 | 18.777 / 20.091 |
| Cold load slope (per retained event) | 0.503 / 0.371 | 0.165 / 0.103 | not measured | not reached |
| Reconstruct slope (per retained event) | 0.430 / 0.310 | 0.148 / 0.099 | not measured | not reached |

60 warm discovery elapsed p95 0.539 s (n=20), cold-load p95 0.157 s and reconstruct p95
0.337 s (n=21). The 60 run accepted five submissions, retained 13 post-genesis events and
verified at every sampled prefix. 250 first/warm discovery elapsed 26.503/26.422 s; its attempt
at the first owner opening hit the existing Orleans timeout at 31.034 s (40.691 GB allocated,
41.848 CPU s). No 250 prefix slope is inferred. Observed process RSS at the medium discovery
boundary was 1.2–1.3 GB, higher than baseline; cumulative allocation reduction is not a claim
about peak memory.

The new opt-in `genesis` probe mode stops after measuring creation and retained genesis evidence.
`--capacity-probe 1000 0 /tmp/t9-validation-1000.jsonl 0 1 genesis` completed at 32.715 GB allocated,
139.211 CPU seconds / 136.952 elapsed seconds; retained creation/snapshot/contacts lengths
604,083 / 604,182 / 891,004 match T2. T2 observed the 1,000 commit at 174–191 s without a
completed-call allocation/CPU observation; do not invent a numeric before/after allocation ratio.
At fixed 7,000 hexes, 250→1,000 is 3.56x allocations / 9.98x CPU for 4x elements (1.89x / 3.16x
per doubling). CPU scaling remains RED. No guard was relaxed to achieve this result.

**Byte identity:** exact digest comparisons on 60 through the first accepted submission (genesis
and all four accepted records, all five canonical fields including receipt and contacts, both
seat discovery replies, opening visible bytes, stream and reconstructed snapshot hashes) matched
baseline. 250 genesis evidence, first and warm exact serialized discovery bytes, and both
reconstruction hashes matched. Discovery digest `1843cd71032ddfbadb3500e16f0be0e057c309e8e7ebb316669598b1589d1c92`
is unchanged. The frozen setup/event-stream pin passed. Cache tests cover same-object reuse,
concurrent first validation, rejecting a different definition with the same pack ID, and canonical
round-trip bytes. The full focused `BreakdownContentTests` rejection/round-trip matrix passed (38).
`ContentValidationCacheTests` passed 3/3; Host method filter `*OpenForSeat*` passed 3/3
(including read-only, refused invalid credentials and error on broken retained authority).

**Status:** RED overall latency (medium first/warm >2 s and owner opening timed out); small
same-genesis warm p95 GREEN. Allocations scale within guard for fixed topology genesis, but CPU
scaling RED. Prefix slope is reduced but still positive (RED); next eliminate repeated legacy
artifact construction, which the managed baseline traced through `CampaignWorldV6Validator.IsValidCore`.

## Fix 2 — stop rebuilding the legacy artifact

`ContentPackArtifact.Create` now reuses a weakly held canonical artifact per immutable legacy
content definition instance. The artifact's canonical bytes and exact SHA-256 identity were
computed by unchanged serializer/validator on first creation; `GetCanonicalBytes()` still
copies. Different instances (even with the same pack ID) are independently validated. This
catches all of the repeated legacy reconstruction calls, including the one in
`CampaignWorldV6Validator.IsValidCore`, without changing that method or the protected
snapshot validator. `CampaignContentContext.Create` also benefits without caching per-campaign
visibility or authority state.

| Operation | 60 after fix 1 | 60 after fix 2 | 250 after fix 1 | 250 after fix 2 |
|---|---:|---:|---:|---:|
| Creation | 0.274 / 0.468 | 0.024 / 0.141 | 9.189 / 13.949 | 0.478 / 8.243 |
| Seat issue + redeem | 0.548 / 0.879 | 0.025 / 0.140 | 18.381 / 25.987 | 0.128 / 14.189 |
| First discovery | 1.000 / 1.138 | 0.123 / 0.298 | 44.338 / 39.580 | 4.123 / 10.886 |
| Warm discovery | 0.969 / 0.827 | 0.117 / 0.186 | 44.309 / 39.619 | 4.064 / 10.589 |
| Cold open + load | 0.205 / 0.202 | 0.012 / 0.055 | 9.191 / 13.058 | 0.063 / 6.776 |
| Reconstruct | 0.417 / 0.374 | 0.022 / 0.072 | 18.777 / 20.091 | 0.107 / 6.841 |
| Cold load slope (GB / CPU s per retained event) | 0.165 / 0.103 | 0.0110 / 0.0096 | not reached | 0.0426 / -0.0043* |
| Reconstruct slope (GB / CPU s per retained event) | 0.148 / 0.099 | 0.0077 / 0.0071 | not reached | 0.0296 / -0.0596* |

60 warm discovery p95 0.347 s (n=20), cold load p95 0.135 s, reconstruct p95 0.155 s
(n=21). Medium first/warm discovery 9.340/9.279 s, still RED. Medium now accepted the first
owner submission, adding four events; verified reconstruction succeeded. Second opening
at reserve designation timed out at 30.101 s (1.328 GB allocated, 29.610 CPU s). *Medium slopes
are a **two-point** difference between genesis and four retained events, not a robust fit;
negative CPU differences are measurement variation atop ~6.8 s fixed cost, not evidence of
negative replay work. Allocation remains proportional to prefix. 60 again measured six
prefixes 0, 4, 10, 11, 12, 13 events and verified all five owner submissions.

All matched rows for 60 after fixes 1 and 2 are digest-identical: six journal prefix evidence
rows (every canonical field per retained record), 31 discovery rows (both seats, 20 repeated
warm), five opening visible byte digests and 26 reconstruction hashes. Matched medium genesis
and all discovery/reconstruct rows also match fix 1 and the original baseline. No claim about
byte identity for medium's newly reachable post-genesis path without an equivalent baseline.
`LegacyContentArtifactCacheTests` 3/3 (including concurrent first creation, same-ID changed
content and defensive byte copy), `ContentCanonicalTests` 7/7 and frozen pins 1/1 passed.

1,000 genesis completed after both caches: 1.852 GB / 121.314 CPU seconds, 125.187 s
elapsed (was 32.715 GB / 139.211 CPU s after fix 1); every genesis evidence fingerprint
identical. Fixed-map 250→1,000 growth after fix 2 is 3.87x allocation / 14.72x CPU for
4x elements, or 1.97x allocation / 3.84x CPU per doubling. The smaller cumulative allocated
bytes no longer explain the large CPU cost.

### Residual medium managed profile after both caches

Repeat the medium trace command on the fix-2 head. Captured 7.449 GB weighted sampled
allocations (53,735 ticks), versus baseline 537.711 GB. `ContentPackV6Validator.Validate`
was invoked 599 times, but `ValidateUncached` only twice (1.556 GB inclusive, including the
second independently generated pack in the determinism check). Trace overhead still affects
thread time. Top residual allocation leaves:

| GB | Leaf ← representative caller chain |
|---:|---|
| 1.836 | `LookupTerrain` ← `Cna1979ContentCompatibilityValidator.Validate` ← `ContentPackSerializer.SerializeCanonical` ← `ContentPackV6Serializer.SerializeCanonical` ← `ContentPackV6Artifact.Create` |
| 0.952 | `OrderedIterator.CreateOrderedEnumerable` ← `CampaignObservationEdge` constructor ← `CampaignContactOwnerMovementCut.Project` |
| 0.646 | `SZArrayHelper.GetEnumerator` ← `LookupTerrain` ← `ContentPackV6Validator.ValidateUncached` |
| 0.571 | `Utf8JsonWriter.Grow` ← `CampaignObservationSerializer.WriteEdges` ← `CampaignContactOwnerVisibleCutV1.Serialize` |
| 0.450 | `CampaignObservationEdge` constructor ← `CampaignContactOwnerMovementCut.Project` ← `CampaignContactCombatSelectionCut.Project` |

30,068 domain-stack samples, top leaves:

| Samples | Leaf ← representative caller chain |
|---:|---|
| 17,926 | `Thread.PollGCWorker` ← `Buffer.BulkMoveWithWriteBarrier` ← `ImmutableDictionary.Values.MoveNext` ← `Enumerable.TryGetSingle` ← `CampaignContactAdjacencySource.Derive` ← `OnCreation` (GC safe-point; cannot attribute all to CPU) |
| 3,969 | `SpanHelpers.SequenceEqual` ← `CampaignElementMovedV3Factory.FindEdge` predicate ← `CampaignContactAdjacencySource.Derive` |
| 3,183 | `CampaignElementMovedV3Factory.FindEdge` predicate ← `CampaignContactAdjacencySource.Derive` ← `OnCreation` |
| 2,177 | `CampaignContactAdjacencySource.Derive` target predicate ← `Derive` ← `OnCreation` ← `CampaignContactJournal.Initialize` |
| 463 | `LookupTerrain` ← `Cna1979ContentCompatibilityValidator.Validate` ← `ContentPackSerializer.SerializeCanonical` ← `ContentPackArtifact.Create` cache miss |

`Journal.Load` ran four times, allocating 0.253 GB and taking 38.661 s inclusive elapsed;
`Journal.DiscoveryDraft` made 1,286 attempts, allocating 3.948 GB and taking 3.636 s inclusive.
`movement` and `combat-selection` stages alone allocated 2.734 and 1.139 GB out of the
4.118 GB discovery call (94.0%). This separates remaining CPU work in contact construction
from unnecessary discovery allocation. Baseline had neither a safe cached content result nor
cached canonical legacy artifact; both now reduce allocation without modifying evidence bytes.

### Remaining hotspots requiring Core ownership coordination

These proposals are measured follow-ups, **not implemented** in T9. The relevant call sites
are outside the assigned Core edit scope; `CampaignContactJournal.cs`, `CampaignExercises*.cs`,
`ExerciseSession.cs`, `PendingDecision.cs`, and `ExerciseCheckpoint.cs` are T3-owned.

1. **Contact adjacency and occupancy index.** `src/Cna.Core/Visibility/CampaignContactAdjacencySource.cs`,
   `Derive`, repeatedly scans opposing representations, calls `Adjacent` and then
   `CampaignElementMovedV3Factory.FindEdge` (`src/Cna.Core/Campaigns/CampaignElementMovedV3Factory.cs`),
   which scans the entire static edge collection by undirected endpoint pair. It also calls
   `CampaignContactKnowledge.FindPrivateContact` (`src/Cna.Core/Visibility/CampaignContactKnowledge.cs`),
   which scans all contacts' values by a three-part key. In a coordinated change, build a static
   immutable endpoint-pair index per validated exact content artifact, and a per-authoritative-world
   location/representation index; maintain the secondary contact key index alongside `Apply` and
   `Copy`. Sort outputs in existing ordinal order and keep the same changed-representation,
   prior/current-state, handle-allocation and duplicate-rejection semantics. The operands must be
   scoped to their exact immutable content, world and knowledge instances, never just a world
   version shared across different campaigns or seats. The three contact-related active method
   leaves account for 9,329 domain samples and the associated safe-point stack for another
   17,926; target the observed ~6.8 CPU s fixed load cost at medium and 121.3 CPU s at 1,000
   genesis. These sample fractions are prioritization, not a predicted speedup. Preserve byte
   equality for contact transitions, snapshot and journal reconstruction on both seats and
   at every stage; include malformed duplicate, unchanged-world and changed-representation cases.
2. **Lazy discovery.** `CampaignOpenSeatCatalog.CandidatesFor` in
   `src/Cna.Core/Hosting/CampaignOpenSeatCatalog.cs` returns the legacy fallback for a null
   pending subtype; Host `QueryOpenForSeat` therefore tries all registered stage/owned-element
   pairs. `CampaignExercises.QueryContactOwnerMovementCut` and `QueryContactOwnerCombatCut`
   in `src/Cna.Core/Exercises/CampaignExercises.cs`, plus the corresponding
   `CampaignHostAdapter.QueryContactOwnerDraft` / `QueryContactCombatOwnerDraft`, currently
   project/serialize a full visible cut before `ActionIds.Length` is checked. Add a Core-owned
   candidate/availability query using the same admissibility checks and private action derivation,
   before allocating canonical visible bytes. Route discovery through the lightweight query
   in `CampaignDurableAuthorityJournal.OwnerOpeningQueries.cs`; keep actual opening and submit
   validation on full cuts. Extend the Core catalog to narrow legacy-stage candidates from its
   authoritative cursor (never duplicate rule gates in Host). Existing stage/element ordinal
   order and seat authentication/visibility are mandatory. Compare broad reference discovery to
   optimized discovery across the retained owner path, both seats and all native/legacy stage
   forms, including empty/unsupported offerings. Up to 3.873 GB of measured medium discovery
   allocation (94%) is in the two discarded full-draft stages; that is an upper bound on avoided
   work, not a guaranteed speedup. The fixed verified load remains even if drafts become free.

### L10b — incremental verified working set (design, not a cheap fix)

`CampaignDurableAuthorityJournal.ReadVerified` opens a new connection and transaction and
calls `Load`. `Load` reads creation/snapshot/contact/timing evidence and recomputes the genesis
hash, reads every `accepted_steps` row in sequence, checks bounds/order/prior and record hashes,
collects commands/events/receipts/checkpoints/contact records, recomputes the head and passes
the entire prefix into `CampaignHostAdapter.ImportCore` / Core reconstruction. Source streams
have an analogous verified import and auxiliary authority checks. `QueryOpenForSeat` authenticates
and reuses the verified head from authentication when available, not a cross-call working set.
The separate `CampaignExercises.Reconstruct` proof also reconstructs the prefix. After the
static caches, cold 60 prefix slope is 11.0 MB and 9.6 CPU ms per retained event; extrapolating
the short measured prefix to 600 events gives ~6.6 GB and ~5.8 CPU s **per call**, not verified
at that length. At medium, fixed contact reconstruction dominates timing, so a verified-prefix
cache is not the next smallest measured fix. Revisit after indexing the fixed work.

Design a host-owned immutable verified working set, keyed by storage identity, campaign ID,
schema and exact genesis/content/ruleset/timing binding, verified sequence and record hash.
Publish a successor only after durable commit. On a trusted append-only transaction, verify
suffix bounds/sequence/prior hashes and apply only new accepted records to the validated
predecessor using Core deterministic replay; compare resulting checkpoint/contact evidence and
head hash before reuse. Keep the canonical full reconstruction and cold `ReadVerified` as the
independent proof/audit path. Authenticate seat and derive fresh scoped visible choices on every
call; never cache a visible cut solely by campaign version/hash. Bounded lifetime, no stale
version on conflict or failed append, and no model/remote I/O in authoritative logic.

**Do not simply trust a stored head hash to skip prefix validation.** A changed old SQLite row
with unchanged header must still be detected (existing tamper tests). Use a verified working-set
lifetime with an explicit backend mutation/revision guarantee, invalidate on external writes,
rollback, reopen, revision mismatch, different storage identity or schema, and fall back to full
validation whenever that guarantee cannot be established. In SQLite this needs a coherent
connection/transaction and mutation detection (not reusing `PRAGMA data_version` across fresh
handles); in Marten use its committed optimistic revision and verified append-only evidence.
Test earlier-record tampering with unchanged header, truncated/forked prefixes, genesis/timing
changes, duplicate sequence, concurrent writes and rejected submissions against full replay.
Preserve EVT-001, evidence caps, source auxiliary verification, and original full replay errors.

Targeted after both caches: `TurnBoundaryIntegrationTests` 21/21 (including pre-rollover byte
pin), `NativeReactionPendingTests` 26/26, Host `*OpenForSeat*` 3/3 and
`*FreshHttpCampaignReachesTurnTwoCheckpoint*` 1/1 passed. No full local solution gate.

## Fix 3 — index cold content validation scans

After static caches, the residual trace still attributed 1.836 GB to terrain lookups and
0.646 GB to their enumerator, primarily cold generation/serialization. A validation-local
`ContentTerrainMobilityIndex` now checks each distinct terrain/mobility pair once, caches
unsupported locations for each mobility ID, and returns those locations in original order.
Both the predecessor compatibility check and v6 check continue to emit their original
per-element diagnostic messages, paths and codes (including rejected duplicate locations);
result sorting/deduplication is unchanged. v6 also indexes formation children by parent ID
once instead of scanning all elements per formation. No rules or serialization were changed.

The deterministic 100-element/1,000-location supported-pair allocation test observed
33,067,872 thread allocated bytes before the fix (failed the generous 2 MB budget), then
passed after it. A separate rejected-terrain test pins all per-element diagnostic values and
ordering across repeated and differing mobility classes. Existing breakdown rejection matrix
38/38, mobility tests 7/7, frozen identities 1/1 and new index tests 2/2 passed. Final
`TurnBoundaryIntegrationTests` 21/21, `NativeReactionPendingTests` 26/26, Host
`*OpenForSeat*` 3/3 and `*FreshHttpCampaignReachesTurnTwoCheckpoint*` 1/1 passed.

| Operation | 60 after fix 2 | 60 after fix 3 | 250 after fix 2 | 250 after fix 3 |
|---|---:|---:|---:|---:|
| Generate content (outside Host) | 0.034 / 0.123 | 0.011 / 0.065 | 1.336 / 1.040 | 0.165 / 0.394 |
| Creation | 0.024 / 0.141 | 0.016 / 0.137 | 0.478 / 8.243 | 0.130 / 6.060 |
| Seat issue + redeem | 0.025 / 0.140 | 0.025 / 0.145 | 0.128 / 14.189 | 0.131 / 9.520 |
| First discovery | 0.123 / 0.298 | 0.123 / 0.315 | 4.123 / 10.886 | 4.107 / 9.204 |
| Warm discovery | 0.117 / 0.186 | 0.117 / 0.174 | 4.064 / 10.589 | 4.066 / 8.366 |
| Cold open + load | 0.012 / 0.055 | 0.012 / 0.044 | 0.063 / 6.776 | 0.065 / 4.486 |
| Reconstruct | 0.022 / 0.072 | 0.022 / 0.057 | 0.107 / 6.841 | 0.109 / 4.677 |
| Cold load slope (GB / CPU s per retained event) | 0.0110 / 0.0096 | 0.0110 / 0.0109 | 0.0426 / -0.0043* | 0.0416 / 0.0432** |
| Reconstruct slope (GB / CPU s per retained event) | 0.0077 / 0.0071 | 0.0077 / 0.0021 | 0.0296 / -0.0596* | 0.0304 / 0.0074** |

*Fix 2 medium two-point differences are noisy, not negative replay cost. **Fix 3 medium
three measured prefixes (0, 4, 10 retained events) after two accepted owner submissions,
median pairwise slope. The run completed (unlike the first two attempts). 60 warm discovery
p95 0.248 s, cold load 0.062 s, reconstruct 0.125 s. Medium first/warm discovery elapsed
7.334/6.955 s: still RED. CPU measurements on single medium samples vary with machine/JIT/GC
conditions; cold index reduces measured generation bytes 87.6%, but do not attribute the
entire steady-state CPU variation to a cold-path change. The remaining steady-state allocation
and positive prefix slope are essentially unchanged.

**Identity evidence:** all matched 60 rows versus fix 2 (pack digest, six complete journal
prefixes, 31 discovery replies, five opening visible digests, 26 reconstruction proof hashes)
match exactly. All matched medium rows (pack, genesis and first accepted prefix evidence,
first/warm and three driven discovery calls, first opening, three reconstructions) match.
The second medium accepted prefix is newly reachable; verified reconstruction succeeded but
there is no corresponding original baseline prefix to compare.

1,000 genesis after fix 3 completed at 0.453 GB / 106.801 CPU seconds, 108.159 s elapsed;
all genesis evidence fingerprints still match fix 1 and fix 2. Generation allocation fell from
4.485 GB to 0.183 GB (CPU 2.249 to 0.455 s). At fixed 7,000 hexes, 250→1,000 final genesis
allocation growth is 3.48x and CPU growth 17.62x for 4x elements (1.87x and 4.20x per doubling).
Allocation scaling GREEN, CPU scaling RED. Do not interpret the single-sample CPU ratio as a
fitted complexity class.

### Directed 60-element game-path verification after fix 3

The existing `sample` probe mode completed eight accepted owner steps with three positive
moves and a positive selection, verified on every replay. This is a traced run, not a latency
percentile. First movement opening/submission allocated 0.123/0.134 GB, CPU 0.239/0.239 s;
positive selection opening/submission 0.812/0.824 GB, CPU 1.143/1.174 s. Compare T2's measured
movement opening/submission 5.387/5.685 GB and positive selection opening/submission
29.046/29.313 GB. The samples demonstrate the same game-path types, not a promise of
full-size or later-turn acceptance. The directed trace recorded `CampaignObservationV7ActionDerivation.DerivePlayer`
115 calls / 0.028 GB and `DeriveSystem` 93 calls / 0.001 GB, versus 9.684 GB inclusive in
64 `Journal.Load` calls. Observation edge/occupancy scans are not the measured dominant
path; do not change them speculatively while the measured authoritative contact-index seam
above remains unimplemented. This directs the adjacency/occupancy fix to the correct Core
owner, rather than arguing that improving a different method solves the capacity RED.

## Final T9 guard status

| Guard | 60 elements | 250 / 1,000 elements | Overall |
|---|---|---|---|
| Same-state call p95 ≤ 2 s | GREEN for measured genesis repeat series: discovery 0.248 s, cold load 0.062 s, reconstruction 0.125 s | RED: individual medium discovery 7.334/6.955 s; full-size genesis 108.159 s. No medium/full p95 inferred from single observations. | **RED** |
| ≤ 2.5x growth per element doubling (fixed topology) | 60→250 changes tile count; not an isolated element scaling test | GREEN allocation: 1.87x; RED CPU: 4.20x | **RED** |
| Bounded replay cost over retained prefix | RED: 0.011 GB / 0.0109 CPU s per additional retained event (formerly 0.503 GB / 0.371 s) | RED: medium 0.0416 GB / 0.0432 CPU s per retained event over three short prefixes; large unmeasured | **RED** |

Largest measured improvement: medium discovery 339.603 → 4.107 GB (98.79% reduction),
232.152 → 9.204 process CPU seconds (96.04% reduction); warm 339.592 → 4.066 GB,
227.696 → 8.366 CPU seconds. Medium cold load 32.522 → 0.065 GB, 29.104 → 4.486 CPU s.
Latency remains non-interactive on the medium/full shape despite the allocation reductions.
The two static caches and cold validation index retain exact canonical content and event/cut
fingerprints on all comparable synthetic runs, and the targeted existing byte/replay pins pass.
Do not treat success at genesis or the short driven prefixes as full campaign capacity.
The next Core-owned changes are the measured contact index and lightweight discovery seam,
followed by L10b verified working-set design once fixed reconstruction cost is reduced.

### Integrated-main repeat before final PR

After rebasing the final cold index on main `a4a0118f` (includes T3 #682 and Maproom #688),
repeat the same opt-in synthetic probes. Exact-head index tests 2/2, frozen identity 1/1,
turn boundary 21/21 and Host open-seat 3/3 passed; Release probe build zero warnings/errors.
All matched fingerprints again agree with fix 3, including 60 five-step full evidence/visible
cuts/discovery/reconstructions and medium/full genesis. Medium first opening hit the existing
30.869 s timeout, so the earlier successful 0/4/10 retained-event series is still the only
medium slope spanning those prefixes. No gate changed.

| Operation | Integrated 60 GB / CPU s | Integrated 250 GB / CPU s |
|---|---:|---:|
| Generate | 0.011 / 0.083 | 0.165 / 0.414 |
| Creation | 0.016 / 0.152 | 0.130 / 8.592 |
| Issue seats | 0.025 / 0.151 | 0.132 / 13.451 |
| First discovery | 0.123 / 0.338 | 4.100 / 11.072 |
| Warm discovery | 0.119 / 0.209 (n=20) | 4.066 / 10.686 |
| Cold load | 0.012 / 0.058 (n=21) | 0.065 / 6.385 (n=2) |
| Reconstruct | 0.022 / 0.065 (n=21) | 0.109 / 6.722 (n=2) |

Integrated 60 warm discovery p95 0.282 s, cold load 0.061 s, reconstruction 0.084 s;
60 cold-load slope 0.0110 GB / 0.0105 CPU s per retained event. Medium first/warm discovery
9.328/9.189 s elapsed, so RED independently of the previous run. 1,000 genesis 0.453 GB /
110.885 CPU s / 112.900 elapsed s, byte-identical; fixed-map growth is 1.87x allocation /
3.59x CPU per doubling. These measurements confirm the previous GREEN/RED classifications
while illustrating CPU and latency variation. No Postgres or full local solution gate run.
