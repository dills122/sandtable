# L10b — verified working-set design and T9 follow-ups

**Status: design only.** The measured 60-element synthetic shape (the scale of Route B) is
within the genesis repeat latency guard. Full-scale content and the follow-up indices, discovery seam and
incremental verification design are deferred. No implementation or interface change is proposed
in this documentation PR.

See the [T9 performance profile and fixes](2026-11-performance-profile-and-fixes.md) for complete
before/after tables, managed stack rankings and integrated-main repeats; see the
[T2 capacity baseline](2026-11-capacity-probe-results.md) for original synthetic shape measurements.
The medium post-cache managed trace had 30,068 domain-stack samples; the counts below are
sampled managed thread-time shares, not kernel on-CPU attribution. Actual process CPU was measured
separately. After all implemented fixes and main integration, 250 first discovery was 4.100 GB /
11.072 CPU seconds; cold load 0.065 GB / 6.385 CPU seconds. The 1,000 genesis was 0.453 GB /
110.885 CPU seconds. Allocation growth is GREEN (1.87x per doubling), CPU RED (3.59x), latency
and replay slope still RED for the full-shape target.

## Measured Core handoffs: deferred, not implemented

These proposals are measured follow-ups, **not implemented** in T9. At the time of the
profiling runs, the relevant call sites required Core ownership coordination.
The full-shape route is deferred; this is a design handoff, not authorization to implement it.

1. **Contact adjacency and occupancy index.** `src/Cna.Core/Visibility/CampaignContactAdjacencySource.cs`,
   `Derive`, repeatedly scans opposing representations, calls `Adjacent` and then
   `CampaignElementMovedV3Factory.FindEdge` (`src/Cna.Core/Campaigns/CampaignElementMovedV3Factory.cs`),
   which scans the entire static edge collection by undirected endpoint pair; the analogous
   `CampaignElementMovedV2Factory.FindEdge` should use the same immutable index. It also calls
   `CampaignContactKnowledge.FindPrivateContact` (`src/Cna.Core/Visibility/CampaignContactKnowledge.cs`),
   which scans all contacts' values by a three-part key. In a coordinated change, build a static
   immutable endpoint-pair index per validated exact content artifact, and a per-authoritative-world
   location/representation index; maintain the secondary contact key index alongside `Apply` and
   `Copy`. For the edge index, use an immutable dictionary keyed by the ordinally normalized
   endpoint tuple, with `ConditionalWeakTable<ContentPackDefinition, ...>` lifetime; both V2
   and V3 `FindEdge` retain the existing signature. For occupancy, build a location-keyed
   grouping of representation IDs per immutable world instance, plus representation-ID lookup;
   use it within `Derive` and discard it with that world. For secondary contact lookup, key by
   `(BoundRepresentationId, ObserverKind, ObserverFormationId)` inside each knowledge instance;
   maintain every mutation and clone consistently with the existing primary contact map. Sort
   outputs in existing ordinal order and keep the same changed-representation,
   prior/current-state, handle-allocation and duplicate-rejection semantics. The operands must be
   scoped to their exact immutable content, world and knowledge instances, never just a world
   version shared across different campaigns or seats. The three contact-related active method
   leaves account for 9,329 of 30,068 domain-stack samples (31.0%) and the associated safe-point stack for
   another 17,926 (59.6%); target the observed ~6.8 CPU s fixed load cost at medium and 121.3 CPU s at 1,000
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

   Proposed discovery-only signatures (names are illustrative, not shipped contracts):

   ```csharp
   // CampaignExercises: reuse each full query's admissibility and action derivation.
   internal static bool HasContactOwnerMovementActions(
       ExerciseSession session, LandSide side, string actingElementId);
   internal static bool HasContactOwnerCombatActions(
       ExerciseSession session, LandSide side, string actingElementId);

   // CampaignHostAdapter: preserve the existing audience validation and side mapping.
   public static bool HasContactOwnerMovementActions(
       ExerciseSession session, CampaignActionAudience audience, string actingElementId);
   public static bool HasContactOwnerCombatActions(
       ExerciseSession session, CampaignActionAudience audience, string actingElementId);
   ```

   Keep the underlying action availability semantics and exception paths identical to the full
   draft query. In `CampaignDurableAuthorityJournal.OwnerOpeningQueries.cs`, add a discovery-only
   availability delegate for each of these registry entries; `QueryDiscoveryDraft` can dispatch to
   availability instead of materializing `OwnerOpeningDraft.VisibleBytes` on discovery. Existing
   opening/revalidation paths retain the original draft factory. A false result means no actions;
   it must never absorb unsupported-stage exceptions or authority failures. Preserve the existing
   fallback for stages without an availability delegate until parity is verified. Test the exact
   ordered `Open` entries (including `RuleNotImplemented`) against the broad reference for both
   seats, with canonical opening bytes and replay fingerprints unchanged.

The contact index should likewise be introduced through a scan-vs-index parity test: synthetic
randomized and 60/250/1,000 shapes, both endpoint orders, absent and duplicate endpoints,
co-located elements, changed and unchanged worlds, and both contact observer kinds. Preserve
existing ordinal iteration and duplicate rejection; index lookup order must not determine output.
Use `CampaignSourceInitialContacts` only if its existing scan has identical input semantics.
Keep secondary contact lookup keys synchronized on `CampaignContactKnowledge.Apply` and `Copy`;
never share mutable knowledge or per-world state across seats or campaigns.

## L10b — incremental verified working set (design, not a cheap fix)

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
