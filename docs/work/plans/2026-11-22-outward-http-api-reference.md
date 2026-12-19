# The outward HTTP API (what the Maproom UI will actually consume)

> **2026-11-28 update:** Tables below describe the November 22 source cut. Since then
> #628 added read-only `POST /api/v2/campaigns/{id}/openings/open` (see [contract](2026-11-25-open-for-seat-contract.md));
> #640, #645, #648–#650 and #658 wire bounded Stage 2/3 progression and Combat across both roles.
> #651–#652 prove the synthetic next-turn opening without accepting it. E4b (#655) supersedes
> the #656/#666 refusals described in the historical tables: native Movement triggers open
> `reaction` for the reacting seat at both Stage 2/3 roles, using V59/V60 and accepted-step
> contract 150; empty windows auto-close. Reactor-opened chains remain unsupported.
> #660 adds operator-only read-only
> `GET /api/v2/campaigns/{id}/verification` behind the existing Development/loopback/origin
> and operator-secret checks. It reconstructs the persisted head without activating a grain,
> writing or draining timers. No public API certification or Turn 2 acceptance follows.

This documents every route in
`src/Cna.OrleansHost/Api/CampaignDurableOutwardApi.cs` (the real
`/api/v2/campaigns/...` HTTP surface) and every
`CampaignOwnerOpeningKind` in
`src/Cna.OrleansHost/Api/CampaignDurableAuthorityJournal.Openings.cs`. This
is the actual production path a real player's client would use — distinct
from `Cna.Core.Exercises.CampaignExercises`/`Cna.ExerciseRunner`, the
test-automation lane documented separately in
[`2026-11-22-core-public-api-surface.md`](../../history/foundation-capabilities.md "archived: docs/work/plans/2026-11-22-core-public-api-surface.md").

Checked directly against source and tests in this worktree (branch
`worktree-agent-a5fbd11f77786b3ac`), same commit as `main` as of
2026-11-22: `06a2141a`. Every Stable/Experimental entry below cites a
passing test name or a file:line; nothing here is taken on a prior doc's
word. See
[`2026-11-21-initial-engine-release-scope.md`](../../history/foundation-capabilities.md "archived: docs/work/plans/2026-11-21-initial-engine-release-scope.md")
and
[`2026-11-21-initial-engine-release-readiness-check.md`](../../history/foundation-capabilities.md "archived: docs/work/plans/2026-11-21-initial-engine-release-readiness-check.md")
for the fuller release-scope narrative this reference draws on.

## Shape common to every gameplay route

All gameplay routes share one request/response envelope (not repeated per
entry below):

- `POST /api/v2/campaigns/{campaignId}/openings` — body
  `{contractVersion: 2, credential, stage, actingElementId}`. `credential`
  is a `CampaignSeatCredential` (`campaignId`, `audience`: `"axis"` or
  `"commonwealth"`, `epoch`, `secret`, `expiresUnixMs`), obtained via
  `POST /{campaignId}/seats` redeeming a grant issued by
  `POST /{campaignId}/grants/{audience}` (operator-only). Response:
  `{contractVersion, campaignId, audience, stage, actingElementId, revision,
  visibleCutBase64, publicActionRefs}` — `visibleCutBase64` is the
  mechanic's own canonical visible-cut bytes (JSON, base64-encoded);
  `publicActionRefs` are opaque HMAC references, one per legal choice, that
  must be echoed back unchanged on submission (`CampaignDurableOutwardApi.cs:717-730`).
- `POST /api/v2/campaigns/{campaignId}/actions` — body
  `{contractVersion: 2, credential, stage, actingElementId, openingRevision,
  publicActionRef}`. Response on success: `{contractVersion, accepted: true,
  openingRevision, publicActionRef}` (HTTP 200). On rejection: HTTP 409 with
  `{contractVersion, code}` — `code` is `"unavailable"` (generic — covers
  both "no such opening" and most rule violations) or
  `"rule-not-implemented"` (a source-legal choice Core has not built yet,
  surfaced explicitly rather than silently omitted — see Experimental
  section) (`CampaignDurableOutwardApi.cs:731-827,923-956`).
- Every route behind `/api/v2/campaigns` is gated to loopback + same-origin
  only, and only runs under `Development` hosting
  (`CampaignDurableOutwardApi.cs:23-48`) — this is not yet a publicly
  reachable API in any deployed sense; "real player" here means "real HTTP
  request through this code path," not "reachable over the public
  internet."
- `stage` is a fixed string key (e.g. `"movement"`, `"combat-selection"`)
  dispatched to a `CampaignOwnerOpeningKind` by
  `src/Cna.OrleansHost/Campaigns/CampaignGrain.cs:51-131`, which maps each
  stage to one `CampaignDurableAuthorityJournalStore`/`CampaignHostAdapter`
  method pair. The full `CampaignOwnerOpeningKind` enum lives at
  `CampaignDurableAuthorityJournal.Openings.cs:743-785`.

## Stable — verified reachable by a real HTTP player, cold-replay safe

| Stage / opening kind | Audience(s) | Core method (`CampaignHostAdapter`) | Citation |
| --- | --- | --- | --- |
| `movement` / `Movement` | axis, commonwealth | `QueryContactOwnerDraft` / `SubmitContactOwnerMovement` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.cs:1695` `ContactMovementReferenceCommitsOnceAndReplaysAfterRestart` — accepts, retries, cold-replays |
| `initiative-order` / `InitiativeOrder` | whichever side won initiative | `QueryInitiativeOrderOwnerDraft` / `SubmitInitiativeOrder` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.InitiativeOrder.cs:66,111,166` — HTTP accept, stale/forged/wrong-audience rejection, cold-restart survival |
| `reserve-designation` / `ReserveDesignation` | first acting side | `QueryReserveDesignationOwnerDraft` / `SubmitReserveDesignation` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.ReserveDesignation.cs:60,110,146` — same pattern as `InitiativeOrder` |
| `combat-selection` / `CombatSelection` | the side currently in Combat Selection (first or second) | `QueryContactCombatOwnerDraft` / `SubmitOwnerCombatSelection` → `CampaignHostAdapter.SubmitContactOwnerMovement`-sibling dispatch in `Submissions.cs:650-700` | First side: `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.cs:166` `ContactCombatOpeningCommitsOnceAndColdReplaysSelectedAuthority`. Second side, voluntary finish: `CampaignDurableAuthorityJournalTests.SecondSideCombat.cs:248` `SecondSideVoluntaryFinishCompletesOperationStageOne`. Second side, real assault: `Submissions.cs:925-939` auto-continues into Barrage and opens the defender's RBA round, exactly like the first side's — proven by `CampaignDurableAuthorityJournalTests.SecondSideCombat.cs:36-46` (`SecondSideAssaultThroughRba`), which asserts the position advances to `combat.retreat-before-assault` (not stuck at Selection) and a real RBA opening resolves for the defender |
| `rba-decline` / `RetreatBeforeAssault` | defender | `QueryContactRbaDeclineOwnerDraft` / `SubmitOwnerRbaDecline` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.cs:1142` `DefenderRbaOpeningIsDeclineOnlyAndExplicitStopColdReplaysThroughOwnerSeat` |
| `force-assignment` / `ForceAssignment` | both sides seal independently | `QueryContactForceOwnerDraft` / `SubmitOwnerForceSeal` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.cs:304,330` `CompletedInfantryForceRoundAdvancesAntiArmorAndColdReplays`, `SourceBackedTenToeForceRoundRetainsResultAndColdReplays`. Requires a pinned `CampaignDecisionTimingConfigurationV1` on the campaign or the opening query throws (`CampaignDurableAuthorityJournal.Openings.cs:220-221`) |
| `post-assault-retreat` / `PostAssaultRetreat` | defender | `QueryContactPostAssaultRetreatOwnerDraft` / `SubmitOwnerPostAssaultRetreat` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.cs:858` `PostResultDefenderRetreatUsesSeatOpeningAndColdReplay`; second side: `CampaignDurableAuthorityJournalTests.SecondSideCombat.cs:129` `SecondSideDefenderRetreatAfterAssaultUsesSeatOpeningAndColdReplay` |
| `custody` / `Custody` | captor | `QueryContactCustodyOwnerDraft` / `SubmitOwnerCustody` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.cs:900` `CaptorCustodyUsesSideSafeOpeningAndColdReceipt`; second side: `CampaignDurableAuthorityJournalTests.SecondSideCombat.cs:181` `SecondSideCaptorCustodyUsesSideSafeOpeningAndColdReceipt` |
| `reserve-release` / `ReserveRelease` | acting side | `QueryNativeReserveReleaseOwnerDraft` / `SubmitOwnerReserveRelease` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.cs:371` `SourceBackedReserveReleaseChoiceRetainsOwnerReceiptAfterRestart` |
| `cycle-control` / `CycleControl` — **Finish choice, both sides; Repeat choice, first side only** | axis, commonwealth | `QueryNativeCycleControlOwnerDraft` / `SubmitOwnerCycleControl` → `CampaignHostAdapter.SubmitNativeCycleControl` | First side (incl. Repeat): `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.cs:1217-1222` (within `VoluntaryCombatFinishHasNoPrivateTargetAndRetainsReceiptAcrossRestart`) and the Repeat chain in `CampaignDurableAuthorityJournalTests.IntegratedCampaign.cs:19-181` `IntegratedCampaignDurableSaveResumeMatchesUninterruptedAuthority`. **Sub-caveat, confirmed in code:** second side's Repeat choice stays visible in the legal set but is explicitly refused — `src/Cna.Core/Campaigns/CampaignNativeCycleControlV28.cs:50-55` ("Owner ruling 2026-11-21: the second acting side's Repeat edge is source-legal but not built this release. It stays offered and is refused explicitly, never silently dropped from the legal set."), proven by `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.SecondSideCombat.cs:309` `SecondSideRepeatIsOfferedButRefusedAsRuleNotImplemented` |
| `truck-convoy-pass` / `TruckConvoyPass` | acting side | `QueryTruckConvoyPassOwnerDraft` / `SubmitOwnerTruckConvoyPass` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.cs:1226-1238` (within `VoluntaryCombatFinishHasNoPrivateTargetAndRetainsReceiptAcrossRestart`) — side-safety (opponent query throws), idempotent retry, cold replay |
| `post-combat-pass` / `PostCombatPass` | acting side | `QueryPostCombatPassOwnerDraft` / `SubmitOwnerPostCombatPass` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.cs:1239-1259` (same test, continues through 4 repeated passes) |
| `second-reserve` / `SecondReserve` | second acting side | `QuerySecondReserveOwnerDraft` / `SubmitOwnerSecondReserve` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.cs:1260-1282` (same test) — side-safety, idempotent retry, cold replay, cross-process verification |
| `second-movement` / `SecondMovement` | second acting side | `QuerySecondMovementOwnerDraft` / `SubmitSecondMovement` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.cs:1405-1426` (same test: probes via `CampaignHostAdapter` directly to find a real non-Reaction-blocked adjacent-enemy move, then exercises the actual `QuerySecondMovementOwnerOpening`/`SubmitOwnerSecondMovement` journal methods — the same layer the HTTP route calls); HTTP-level second-side exercise also in `CampaignDurableAuthorityJournalTests.SecondCombatSelection.cs:55-150` (`AdvanceToSecondCombatSelectionWithAdjacentEnemy` helper) |
| `second-movement-completion` / `SecondMovementCompletion` | second acting side | `QuerySecondMovementCompletionOwnerDraft` / `SubmitOwnerSecondMovementCompletion` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.cs:1290-1360` (same test) — includes a real end-to-end HTTP round trip through `MapDurableCampaignApi()` with an actual `HttpClient`, not just the in-process journal call |
| `repeat-movement` / `RepeatMovement` — **first side only** | axis, commonwealth (first acting side only) | `QueryNativeRepeatMovementOwnerDraft` / `SubmitOwnerRepeatMovement` | `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.IntegratedCampaign.cs:19-181`. **Confirmed in code the second side has no Repeat edge here either:** `src/Cna.Core/Hosting/CampaignHostAdapter.cs:2536-2538` throws `InvalidOperationException` when `session.CurrentSecondAssault is not null` ("The second acting side has no Repeat edge this release") |
| `repeat-combat-selection` / `RepeatCombatSelection` — **first side only, by construction** | axis, commonwealth (first acting side) | `QueryNativeRepeatCombatOwnerDraft` / `SubmitOwnerRepeatCombat` → `CampaignHostAdapter.SubmitNativeRepeatCombat` | Same `IntegratedCampaign` test — reached only via `repeat-movement`, which the second side cannot reach (see above), so this stage is not independently second-side-gated but is unreachable by the second side this release |

Determinism/replay (DET-001/DET-002) is not a separate opening kind — it is
a property every accepted step above is independently checked for in the
cited tests (`Assert.True(CampaignExercises.Reconstruct(...).IsVerified)`
appears throughout `CampaignDurableAuthorityJournalTests.cs`, e.g. lines
1210, 1238, 1258, 1282, 1310).

## Experimental / in-flux

### Stage 2 and 3 entry and both-side owner openings

The Stage 2 and Stage 3 declarations are available only at their respective
`land.position.operation-2.initiative-declaration` and `land.position.operation-3.initiative-declaration`
checkpoints, to the resolved initiative holder. Weather, Organization, Naval Convoy Arrival, Fleet Assignment,
and Fleet Repair then auto-drain in the durable owner-opening path; the read-only open-for-seat
route previews the same transitions without committing them. Each side's movement completion
attempts its existing obligation-free Breakdown transition and arms that occurrence's Selection
round. The V46 round binding is the canonical event digest and state version. No-attack and
empty Reserve Release then use the existing slot-dispatched System continuations from W4.
None of these System steps is a player or operator HTTP action.

| Stage / opening kind | `actingElementId` | Core adapter query / submit |
| --- | --- | --- |
| `stage-entry-reserve` / `StageEntryReserve` | `land.stage-entry-reserve` | `QueryStageEntryReserveOwnerDraft` / `SubmitStageEntryReserve` |
| `stage-entry-movement` / `StageEntryMovement` | own independently placed non-vehicle element ID | `QueryStageEntryMovementOwnerDraft` / `SubmitStageEntryMovement` |
| `stage-entry-movement-completion` / `StageEntryMovementCompletion` | `land.stage-entry-movement-completion` | `QueryStageEntryMovementCompletionOwnerDraft` / `SubmitStageEntryMovementCompletion` |

Only the currently acting side may open or submit these kinds. Both roles and stages share the same wire
names: the checkpoint position and occurrence table select the matching authority. The movement cut uses visible contract
version 3, including the position ID to distinguish it from retained Stage 1 per-element cuts;
the reserve and completion cuts use the existing native V43/V45 shape. Accepted-step contract
versions 125–130 identify the six first-side/preamble System transitions, and 131–133 identify
the three shared owner kinds. Version 134 identifies second-side Breakdown; the other four
role-specific no-attack and Reserve Release transitions use the existing W4 replay contracts.
Stage 3 reuses the declaration (116), owner openings (131–133), combat selection, no-attack
(first and second role), empty Reserve Release, Selection timeout, Cycle Control, Truck Convoy
and Post-Combat pass contracts. Seven new System accepted-step contracts identify Stage 3's
authoritative completions:

| Version | Accepted-step kind |
| --- | --- |
| 135 | `native-stage-three-weather` |
| 136 | `native-stage-three-organization` |
| 137 | `native-stage-three-naval-convoy-arrival` |
| 138 | `native-stage-three-fleet-assignment` |
| 139 | `native-stage-three-fleet-repair` |
| 140 | `native-stage-three-breakdown` |
| 141 | `native-stage-three-second-breakdown` |

`CampaignDurableAuthorityJournalTests.StageEntryFirstSide.cs` verifies the actual HTTP declaration
fence, read-only preamble preview, durable System advancement, reserve and movement-completion
submission/retry/rejection, and cold replay to Breakdown. The movement endpoint originally
returned an empty cut because the retained ledger still reported operation stage 1. The D-B
ledger rollover now provides valid current-stage movement offers.
`CampaignDurableAuthorityJournalTests.StageTwoHttp.cs` exercises a fresh campaign through Stage 1
and both Stage 2 roles on the no-attack path, verifying read-only seat discovery and cold replay.
The position-aware catalog selects candidates from the checkpoint rather than retained prior-role
state. `CampaignDurableAuthorityJournalTests.StageThreeHttp.cs` extends that synthetic trace
through both Stage 3 roles with cold replay and seat discovery, stopping at End of Turn for
setups without an admitted later-turn policy.
Later-stage movement offers are available after the per-stage ledger rollover (D-B).
The existing combat owner and System kinds also apply to all four Stage 2/3 role
occurrences; Selection continuation and seat discovery resolve the current occurrence.
No wire names, accepted-step versions, or synthetic content identities change.
`CampaignDurableAuthorityJournalTests.LaterStageCombatHttp.cs` exercises these
occurrences over the public HTTP API. Later-stage Reaction remains rejected (D-E).
For the opt-in turn-boundary synthetic setups, the same Host drain advances End of Turn and the
successor prelude. The successor Stage 1 declaration uses `stage-entry-initiative-declaration`
(contract 116); the read-only `stage-entry-reserve` opening uses the same owner cut as the earlier
stages, but its submission is refused. The current turn is derived from accepted history, not the
initial setup. The following additive accepted-step contracts are replayed from the exact cursor:

| Version | Accepted-step kind |
| --- | --- |
| 142 | `native-end-of-turn` |
| 143 | `native-turn-initiative` |
| 144 | `native-no-obligation-turn-phase` (two positions) |
| 145 | `native-turn-start-weather` |
| 146 | `native-turn-start-organization` |
| 147 | `native-turn-start-convoy-arrival` |
| 148 | `native-turn-start-fleet-assignment` |
| 149 | `native-turn-start-fleet-repair` |

After the final End of Turn of a Wells pack, discovery and both observations carry the same
`terminal` result, and openings and new submissions return HTTP 409 `game-over`
(see [the terminal result](../wells-terminal-result.md)).
A refused boundary System step returns HTTP 409 `rule-not-implemented` and is logged for the
operator. A retry of an already accepted and authenticated owner submission returns its retained
receipt before trying to drain the new boundary. No existing route or Maproom stage name changes.

Maproom's fixed stage catalog is outside this Host-only slice.

Discovery correction for #637: the catalog's rows describe retained event types, not always the
next action. Include the successor openings after the first and second sides' close-out passes,
reserve completion, and breakdown. The fixed Stage 1 load-harness trace reaches Stage 2 with 21
submissions, 25 openings, and no fallback probes; its test now asserts that last property.

| Stage / opening kind | Audience(s) | Core method | Caveat |
| --- | --- | --- | --- |
| `reaction` / `Reaction` | whichever side has the open window | `QueryReactionOwnerDraft` / `SubmitReaction` | **Real and HTTP-reachable, but resolves to an explicit rejection, not real resolution.** A Reaction window opened by a second-side Movement throws `CampaignHostAdapter.CampaignReactionWindowRuleNotImplementedException`, caught at `CampaignDurableAuthorityJournal.Openings.cs:527-534` / `.Submissions.cs:304-305` and surfaced by the outward API as HTTP 409 `rule-not-implemented` (`CampaignDurableOutwardApi.cs:934-935,948-949`). This is intentional, tracked design debt, not a bug: PR #502 (merged, commit `1cf5d7c5`) converted what used to be an unhandled crash into this explicit FID-002-style rejection. The real fix (#394 "Gap 3" — no existing Core method converts a second-side native result into a queryable `CampaignSnapshotV11`) is its own future design decision per `docs/work/plans/2026-11-18-combat-continuation-second-side-design-proposal.md`. Tests: `tests/Cna.OrleansHost.Tests/CampaignDurableAuthorityJournalTests.Reaction.cs:118` `ReactionOpenedBySecondSideMovementIsRejectedAsRuleNotImplementedNotUnavailable`, `:160` `ReactionOpenedBySecondSideMovementReturnsHttp409RuleNotImplementedNotACrash` (genuine HTTP round trip, not just in-process). |

D-E / T12: V44 native Movement outside the initial turn's Stage 1 second side deliberately returns HTTP 409 `rule-not-implemented` if its detached result would open a Reaction window. The move is not accepted, no event is appended, and both Movement and Movement Completion remain discoverable for the moving seat. A synthetic driver can try another offer or finish Movement; full later-stage Reaction resolution is deferred to #655 (E4b).

**Correction (verified directly against current code, not assumed):** an earlier draft of this doc listed second-side `combat-selection`'s real-assault path here, claiming it doesn't auto-advance into Barrage. That was wrong — it misread stale historical comment labels ("#394 extra-3" in `Submissions.cs:879-904` documents *why a guard condition exists*, not a present-tense unfixed gap) without checking the actual branch below them. `Submissions.cs:925-939` has a real, working continuation: a second-side assault pick enters Barrage and opens the defender's RBA round, exactly like the first side's — proven by `CampaignDurableAuthorityJournalTests.SecondSideCombat.cs:36-46` (`SecondSideAssaultThroughRba`), whose own comment states "Barrage completes automatically and opens the first side's RBA round." This path is **Stable**, and has been moved to the Stable table above; it no longer appears in this Experimental table.

## `CampaignActionAudience.System` — not yet an HTTP route (known gap, in progress elsewhere)

`CampaignActionAudience.System` (`src/Cna.Core/Actions/CampaignActionAudience.cs`)
covers automatic dice-roll/resolution steps with no human decision — e.g.
`ResolveInitiativeAction`, the very first step after campaign creation.
**Confirmed in this pass: System still has no HTTP path.** The outward
API's `Audience(string)` helper
(`CampaignDurableOutwardApi.cs:892-897`) only maps `"axis"` and
`"commonwealth"` — there is no third case, so a System-audience seat or
submission cannot be represented at all over this HTTP surface as of this
commit (`06a2141a`, same as `main`). This matches the "New, foundational
finding 2026-11-22" item (#0) in
`2026-11-21-initial-engine-release-scope.md`: a separate agent, in a
different worktree, is actively building a general auto-drain mechanism so
the Host transparently resolves System-only steps whenever they would
otherwise block a real player, rather than exposing System as its own HTTP
audience. **As of this commit that fix has not merged to `main`** (`git log
origin/main` and `git log main` both show `06a2141a`/`8fcda223` as the tip,
matching this worktree exactly — no new commit has landed). This document
treats it as a known gap in progress, not as done, and does not guess at
its eventual HTTP shape.

## Omit — content-ingestion / setup plumbing, not gameplay actions

These routes exist on `CampaignDurableOutwardApi` but are operator-driven
setup/admission plumbing (require `X-Sandtable-Operator`, not a player seat
credential), not turn-by-turn gameplay actions a UI player submits. Listed
for completeness, not documented as part of the player-facing surface:

- `POST /source`, `POST /pregame-source`, `POST /pregame-source/graziani` —
  create a campaign from raw or pinned source content (operator-only,
  up to 24 MB body).
- `POST /{campaignId}/source-axis-supplement`,
  `/source-commonwealth-supplement`, `/source-priority-motorization`,
  `/source-attached-initial-loads`, `/source-initial-wrecks`,
  `/source-axis-free-setup`, `/source-axis-corps-setup`,
  `/source-maletti-hierarchy`, `/source-gt2-correction`,
  `/source-cw-priority-catalog`, `/source-compact-checkpoint`,
  `/source-fourth-indian-world`, `/source-matruh-grouped-world`,
  `/source-maletti-grouped-world`, `/source-libyan-grouped-world`,
  `/source-italian-divisions-grouped-world`,
  `/source-seventh-armored-grouped-world`,
  `/source-sixteenth-brigade-grouped-world`,
  `/source-catanzaro-grouped-world`, `/source-turn/*` (start, initiative,
  the `complete-gt1-*`/`gt1-*` family), `/source-seventh-shell-correction`,
  `/source-axis-minor-garrisons-activation`,
  `/source-axis-garrison-remainder-activation`,
  `/source-giarabub-motor-machine-gun-activation`,
  `/source-cw-frontline-activation`,
  `/source-giarabub-motor-placement-policy`,
  `/source-tobruk-bardia-garrison-admission`,
  `/source-tobruk-bardia-garrison-activation`,
  `/source-bardia-garrison-remainder-admission`,
  `/source-bardia-garrison-remainder-activation`,
  `/source-tripoli-tank-regiment-admission`,
  `/source-tripoli-tank-regiment-activation`,
  `/source-cw-attached-artillery-admission`,
  `/source-cw-attached-artillery-activation`,
  `/source-matruh-formation`, `/source-cw-free-guns`,
  `/source-axis-priority-motorization`, `/source-axis-minor-garrisons`,
  `/source-battlefield`, `/source-cairo-setup`, `/source-profiles`,
  `/source-cairo-world`, `/source-maletti-world`,
  `/source-independent-world`, `/source-expanded-independent-world`,
  `/source-axis-free-world`, `/source-axis-corps-world`,
  `/source-certified-maletti-world`, `/source-matruh-detached-world`,
  `/source-cw-priority-world`, `/source-cw-free-guns-world`,
  `/source-local-map` — each admits one named slice of the Graziani
  scenario's canonical source content into the campaign during setup
  (`CampaignDurableOutwardApi.cs:131-562`). These are scenario-content
  admission steps, not player decisions.
- `GET /{campaignId}/source-initialization` — read-only status of
  source-based initialization.
- `POST /{campaignId}/source-counter-contacts` — a player-credentialed
  observation query (not an action submission) used during the source-setup
  window; included here for completeness since it sits structurally between
  setup and gameplay, but it is a read, not a turn action.
- The `pregame-axis-supply`/`pregame-axis-supply-finish` openings and the
  `source-*` openings reachable via `/openings`/`/actions` with those
  `stage` values (`CampaignOwnerOpeningKind.PregameAxisSupply` through
  `SourceCairoSetup`, 22 enum values in
  `CampaignDurableAuthorityJournal.Openings.cs:762-784`) are the player-seat
  side of the same pregame/source-setup process (e.g. the Axis player
  confirming a supply draft during pregame). They use the same owner-opening
  mechanics as gameplay stages but belong to setup, not to the repeatable
  turn loop a UI would drive after the campaign is underway, so they are
  noted here rather than in the Stable/Experimental tables above.

## Summary

- **Stable (18 opening kinds / stages):** `Movement`, `InitiativeOrder`,
  `ReserveDesignation`, `CombatSelection`, `RetreatBeforeAssault`,
  `ForceAssignment`, `PostAssaultRetreat`, `Custody`, `ReserveRelease`,
  `CycleControl` (with the second-side-Repeat sub-caveat), `TruckConvoyPass`,
  `PostCombatPass`, `SecondReserve`, `SecondMovement`,
  `SecondMovementCompletion`, `RepeatMovement` (first side only),
  `RepeatCombatSelection` (first side only, unreachable by second side this
  release).
- **Experimental (1 opening kind, 2 caveats):** `Reaction` (explicit
  `rule-not-implemented` rejection, not real resolution — #394 Gap 3, future
  design decision) and second-side `CombatSelection`'s real-assault
  continuation past Selection (persists, but no auto-advance to
  Barrage/Reserve Release yet — #394 extra-2).
- **Not yet a route:** `CampaignActionAudience.System` — confirmed absent
  from the outward API as of commit `06a2141a`; a fix is reported in
  progress in a different worktree per the scope doc, not yet merged to
  `main` as of this check.
- **Omit (content-ingestion/setup plumbing):** ~50 `source-*`/`pregame-*`
  routes and their matching owner-opening kinds, all operator- or
  setup-driven, not part of the repeatable gameplay loop.

## What this doc does not cover

It does not re-verify item 1 (turn-to-turn looping across a `GameTurn`
boundary) or item 5 (second-side Combat resolving past Selection to a
result) from the frozen scope doc beyond what's captured above — those
remain Unverified/Open per
`2026-11-21-initial-engine-release-readiness-check.md`, and nothing found
in this pass changes that. It also does not cover the Exercise Harness's
own HTTP surface, because the Harness has none — see
[`2026-11-22-core-public-api-surface.md`](../../history/foundation-capabilities.md "archived: docs/work/plans/2026-11-22-core-public-api-surface.md").

## Seat-filtered world observation (v2)

`POST /api/v2/campaigns/{campaignId}/observation` accepts
`{contractVersion:2, credential}` under the existing v2 gates. Returns a coherent,
committed, side-scoped position and display cut (visible topology, own placed elements,
apparent contacts, and a currently exposed deadline when available). The opaque
`observationRevision` identifies only the published view. No coordinates are exposed;
render a read-only state panel when `worldAvailable` is false. For actionable
destinations, continue using opening discovery and the visible opening choices.
See [seat observation v2](../../specs/campaign-seat-observation-v2.md) for the full
contract and availability semantics.
