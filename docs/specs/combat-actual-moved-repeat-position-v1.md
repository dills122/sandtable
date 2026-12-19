# Actual moved repeat Combat Position v1 (P01 contract design)

**Status:** private ordinal-two contract design, provisional read-only schema/reference/fixture,
and acceptance matrix; executable support certificate pending. This document grants no native admission, public action, or complete
source-legal Combat claim. R03 is the authenticated terminal predecessor; P01, P02 selection, and
P03 native consumption are separate gates.

## Evidence boundary and policy

Input catalogue is the 300 genuine R03 terminal rows (36 paid, 264 armed) at source commit
`ef0d0bac3deeb4ab86b04d3b90c3431810469051`. Retained evidence lives outside Git at
`/Users/dsteele/.codex/worktrees/combat-p01-inventory/p01-evidence`. Pin `summary.json` SHA-256
`847972f5eb9c12be2e7a1774d2acd61caa1dc603b43413f7fb9d30cbec80c45b`, `manifest.json`
`39cae77c405b83a793b3d806fcf4a67860b9ff8514e59c9bfa83384d7dfc2b35`, and
`bounded-profile-audit.json` `ba60a05a14ab907bb5be1e06509a5a24646a97759e564bcd525bdd7515bef429`.
The manifest pins each of 11 compressed chunks. Physical sources are Land Rules PDF SHA-256
`b362870368b9fb8abe6918195fdcf878d4a8041c557b835b9a1bdde3c8b76e99` and September
errata PDF SHA-256 `5db539e1fac4aea3ef152370fb732f1938307fe4b2d47ad93eb605db0a09f0fb`.
The common charts and adopted three-cell amendment remain pinned by
[source freeze](../research/combat-source-freeze-v1.md); the retained evidence folder does not
contain the original common-chart scan.

Accepted `CMB-POL-001` and DES-005 define a **bounded singleton infantry exercise**. Land §15.88
permits voluntary surrender. The owner accepted `CMB-POL-009` on 2026-10-17 to **exclude voluntary
surrender as a policy choice for the initial RC** because no typed decision, full-TOE custody
settlement, or fallback is defined for it. Report this exclusion as a limit of the exercise; no
result may be described as covering every source-legal
Combat action. Automatic ammunitionless surrender is a distinct source condition and cannot be
inferred from post-cost zero ammo. A profile requiring automatic surrender fails P01 admission
until that source condition has its own contract and proof.
Actual Reaction Before Assault movement is also outside this profile: RBA is explicit decline-only,
and a timeout or unavailable response cancels under `CMB-POL-004` rather than inventing a decline.
Gun, armor, Probe, Barrage, Anti-Armor, mandatory ZOC assault, multi-unit, partial TOE, hidden
participant, and unsupported Weather profiles fail closed.

## Proposed reference boundary

The provisional read-only assessor takes an original CreationRequest and **all eleven separate
R03 input ledgers**. A later executable P01 transition also needs a twelfth P01 input ledger. It reconstructs the entire R03 Source,
Control and Proof with the frozen R03 verifier. An R03 row, canonical hash, caller-supplied parsed
World, or sibling audit report is never an authority credential. Original ordinal-one MovementEnd
proof and active ordinal-two MovementEnd proof stay distinct. The R03 suffix, including exact
Combat Position Determination, active cycle, version, prefix, receipt and parent Source bytes,
must match byte for byte before P01 classifies or opens a decision. Owned input bytes and dependency
pins are rechecked on cold, warm, retry, readback and rejected paths.

The [private no-attack v0 inventory](combat-p01-no-attack-v0.md) specifies proposed twelfth-ledger
System input shapes and exact six-step order. Its disconnected reference rejects every event while
all assessments are unsupported; it does not turn the 256 provisional-empty physical shapes into
certified no-selection closures.
The separate [private explicit-RBA v1 successor](combat-p01-explicit-rba-v1.md) may prove zero
**assault** candidates for a nonadjacent subset without asserting absence of all Combat work.
It preserves the defender's source-legal post-Barrage RBA choice, accepts only an explicit decline
within this bounded profile, and replays cancellation without a synthetic decline. Its private
events do not change this provisional assessor's unsupported/admitted=false result or activate
P02/P03.

The initial P01 output is an **assessment**, with exactly one of `bounded-positive`,
`supported-empty`, or `unsupported`. Assessment is derived from authenticated current World,
Content, Weather, prior history and current segment; it never consumes RNG or mutates World.
`unsupported` is a hard stop, never an empty candidate list. The private reference now carries a
same-stage Normal Weather fact from the reauthenticated original positive-entry event, bound to
its exact receipt and event hash before physical classification. This fact does not prove all
source-legal actions or change provisional assessment bytes. Only `bounded-positive` permits a
private selection opening by the later P02 contract. A P01 reference must not append a selection
event, spend CP/ammo, roll dice, settle a result, or invoke native ordinal-two admission.

For a positive assessment, freeze one directional attacker and defender UnitKey, one component and
independent representation per side, their current locations, the exact adjacent target hex and
its full occupant set, the current ordinal-two segment and `voluntary-adjacent` basis. Internal
candidate identity uses the existing `CMB-ID-001`–`007` domain-separated canonical base: creation
scope, authoritative cycle/position, current prefix/version, target and exact participant bindings.
The eventual outward reference must derive solely from the owner's authorized visible facts and
decision revision. No internal Source/Proof hash, hidden opponent identity, raw CP/TOE/ammo, RNG,
event count, or blocker reason may salt or order it. The provisional schema fixes private ID field
order, domain tag and hash encoding, with one golden preimage/hash vector. This private digest is
neither an outward reference nor an admission credential. Outward mapping and complete caps remain
open P01 gates.

## Terminal partition and complete bounded support

The retained predicate audit proposes 44 positive shapes, indices `36+6n` for `0 ≤ n < 44`,
`r012-c01` through `r055-c01`; 22 have Axis as actor and 22 Commonwealth. Each is a fresh adjacent
two-battalion state with current CP 4/0, ammo 10/10, TOE 10/10, Cohesion 0/0, normal Weather,
clear geometry, no current target use, prior attack or mandatory ZOC obligation. Original World
equals the present World except current CP. These remain **provisional**, not admitted actions.

The other 256 proposed empty rows comprise 244 with no adjacent opposing target and 12 adjacent
paid rows whose acting battalion has zero ammo. Historical Contact and Settlement in 36 paid rows
do not create a new loaded assault. Both battalions have one stacking point, below Land §10.11's
ZOC threshold. A supported-empty result requires complete authenticated participant, content,
obligation and current-segment checks; neither a missing public candidate nor an empty caller list
proves emptiness. An unexpected third unit, alternate weapon/action, mandatory obligation, hidden
blocker, malformed ancestry or unproven physical path returns `unsupported` for that input.

Every positive choice must cover the entire adopted Morale/assault/result surface without seed
filtering: 1,296 Morale pairs, 6,480 joint chart coordinates, all 360 selected role/differential
cells (357 printed and three explicit `CMB-SRC-RUL-001` amendments), and 8,840 normalized
result/refusal/capture cases. Proof must cover both capture roles, zero-loss Engaged, Retreat
priority, accepted and refused one-hex retreat, custody guard and escape, exact loss/CP/Cohesion/
RP arithmetic, all receipts, conservation, and retained future obligations. The bounded chart
branches exclude the expressly unsupported voluntary-surrender option. The bounded executable
AC-004 result/settlement verifier merged in PR #234, and the AC-005 geometry verifier introduced
in PR #236 checks authenticated R03 rows. They cover those slices, but neither grants a
complete P01 support certificate. The geometry proof checks two actor orientations, both retreat
dispositions, both capture roles and eight placement cases for the selected six-hex content graph.
No particular RNG seed may reduce this matrix.

## Acceptance matrix

| ID | Required executable evidence | Current state |
| --- | --- | --- |
| `P01-AC-001` | Recreate every original source from CreationRequest plus 11 independent ledgers; verify all parent bytes, R03 Source/Control/Proof, source pins and exact ordinal-two suffix before inspection. Tampered, missing, reordered or substituted ledger rejects. | Provisional assessor replays all 300 genuine ancestors through frozen R03; complete mutation/cut/retry proof remains open. |
| `P01-AC-002` | Enumerate exactly 300 unique contiguous row keys and compare every output with authenticated R03 terminal vectors: 44 positive, 256 supported-empty only after all gates pass. | All 300 provisional shapes match 44/256; all assessments remain `unsupported`, never supported-empty or admitted. |
| `P01-AC-003` | Prove complete original-unit and representation binding, acting side, target membership, current versus prior segment target use, ZOC/obligation absence, Weather and no alternate selected-content action. | Provisional assessor and Weather bridge cover selected facts. The private explicit-RBA successor proves zero **assault** candidates for authenticated nonadjacent singleton rows, retaining the defender RBA choice; complete source-legal action exhaustiveness remains open. |
| `P01-AC-004` | For all 44 positives, certify every adopted result coordinate, cost, loss, capture share, retreat/refusal and immediate settlement path, including source amendment, zero-loss effects and retained duties. | Merged bounded executable proof in PR #234: 44 authentic positives, 1,296 Morale pairs, 6,480 joint coordinates, 8,840 result cases and 9,728 settlement Worlds per side. It does not admit P01. |
| `P01-AC-005` | Certify both one-hex retreat orientations and all eight custody/reunion placement cases from current post-move World and CP. Reject any new blocker, overlong path or donor/guard shortage. | Bounded executable proof in PR #236: all 300 authentic ancestors; 44 positive rows × four placement shapes, 16 source-reachable projected paths, bounded donor/lot quantities and fail-sensitive negatives. This does not admit P01. |
| `P01-AC-006` | Enforce accepted `CMB-POL-009`: exclude voluntary surrender for the initial RC, distinguish automatic ammunitionless surrender, and fail closed on a state requiring surrender handling. Decline-only RBA and its cancellation fallback remain explicit. Never claim full source-legal action coverage. | Source-condition diagnostic and private typed boundary (archived: `docs/specs/combat-p01-surrender-rba-boundary-v0.md`) cover pretrigger classification. The [private nonadjacent successor](combat-p01-explicit-rba-v1.md) and merged PR #272 [selected-assault successor](combat-p01-selected-assault-v1.md) replay bounded defender-owned ordinal-two decline/cancellation paths; selected transition tests use two representative positive roots, including post-open unavailable-clock System cancellation replayed at every cut with no decline receipt, while its 300-root audit only classifies 44 candidates and 256 absent rows. Merged PR #273 [Force Assignment successor](combat-p01-force-assignment-v1.md) continues those bounded histories to Prepared at Close Assault or cancels with zero/one seal; full RBA/profile authority and automatic-surrender trigger/settlement remain open. No admission follows. |
| `P01-AC-007` | Freeze canonical private candidate ID and audience-visible mapping; equal authorized histories preserve visible bytes, IDs and accept/reject behavior under hidden changes. | Private preimage/order/hash fixed in provisional schema with a golden vector. A disconnected [private owner projection draft](combat-p01-owner-projection-v0.md) demonstrates separate alias/map mechanics; owner fields, authentic hidden-variant twins, and outward mapping/privacy proof remain pending. |
| `P01-AC-008` | Test 300 row classifications, all nonterminal cuts, retries, source/ledger/field mutations, both acting sides, physical negatives, dependency faults, and exact output hashes with a frozen schema and caps. | All 300 original terminal roots still classify as 44 provisional positive, 256 candidate absent, zero admitted/public. The all-prefix rejection proof (archived: `docs/specs/combat-p01-all-prefix-reject-v1.md`) rejects 11,816 truncated-ancestor and 300 missing-own-input trials against terminal Source; it does not prove matching midstream recovery. The all-44 TEST defender-decline proof (archived: `docs/specs/combat-p01-all44-rba-decline-fresh-v1.md`) cold-reads RBA-open cuts through same-slot Force Assignment; the all-44 TEST System-cancellation proof (archived: `docs/specs/combat-p01-all44-rba-cancel-fresh-v1.md`) cold-reads deadline cancellation through same-slot Reserve Release, 22 roots per side. Both use separate interpreters and frozen exact-head shard outputs, without an authenticated owner decision, hosted clock or durable host restart. Complete all-row nonterminal cuts, physical negatives, dependency faults, caps, full output proof and the support certificate remain open. |
| `P01-AC-009` | Separately review P01 reference, then define P02 selection transitions and P03 native consumer with exact-head tests and hosted CI before any activation. | Bounded private P01 reference slices through PR #273 are merged after separate review and exact-head CI. Full P01 support review, P02 selection and P03 native consumer remain open; no activation. |

## Freeze decision

Contract intent, acceptance matrix and provisional private assessor are reviewable. Bounded
AC-004 result/settlement proof is merged, and bounded AC-005 geometry proof is included.
Executable P01 **freeze and admission** remain unsupported:
complete participant/action proof, automatic-surrender and decline-only RBA handling, full P01
transition/input/event/capacity gates, outward identity and equal-authorized-history privacy tests
are absent. No provisional reference may publish a supported action, open P02 selection, or enter
native ordinal-two consumption before those gates close on one reviewed head. P02 and P03 remain
separate even after P01 passes.
