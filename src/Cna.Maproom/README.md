# Maproom Angular workspace

Angular CLI multi-project workspace for the browser client and Field Atlas. This implements
MAP-01, the MAP-02 foundation and the MAP-03A/B operational map and order fixtures: a synthetic operations
workspace, not a connected game.
The original [HTML study](../../docs/design/maproom-style-study/index.html) remains a design reference.

## Run locally

Use Node **22.23.3** (`.nvmrc`) and npm **10.x**. Dependencies are exact-pinned in `package.json`
and `package-lock.json`; use `npm ci` after checkout. Commands below run from `src/Cna.Maproom`.

```sh
npm ci
npm start
# In a second terminal:
npm run storybook
```

- App: <http://127.0.0.1:4200>
- Field Atlas workshop: <http://127.0.0.1:6006>

Both bind to loopback. Root shortcuts: `just maproom-setup`, `just maproom`,
`just field-atlas`, `just maproom-check`, `just maproom-browser-check`.
Aspire integration and complete connected play remain later MAP slices.

For read-only initial campaign mode in the main Maproom, start the development Orleans host
and `npm run start:connected`, then visit `http://127.0.0.1:4300/` and choose **Local campaign read mode**.
The URL `http://127.0.0.1:4300/?mode=campaign` opens that mode directly; `/connected` remains a
development deep link to the same audience view. The
[local connected-read recipe](../../docs/design/maproom-connected-local-read.md) gives exact
host command and process-local recovery limits. It leaves this 4200 fixture preview alone;
connected order submission and later-phase reads are not available.
The shared campaign workspace shows legal-action labels as disabled controls. Its
`campaign-action-flow.ts` defines the future receipt presentation and authorized-view refresh
state machine, but the shipped component supplies no action adapter or admitted capability. A
lost submit reply requires receipt readback with the same request ID; it never triggers a second
POST. Seat identity changes revoke that presentation capability. This adds no public action route.

## Hot-seat v2 lane (`/hot-seat`)

`projects/maproom-alpha/src/app/v2` is a typed client for the durable Host's `/api/v2/campaigns`
owner API (`/openings`, `/actions`, `/seats`, `/grants`, `/opening-kinds`) plus a generic opening form
that renders any opening from its `visibleCut` and public action refs. `hot-seat` shares one browser
between two seats: a neutral hand-off screen separates them, and the prior seat's decisions, outcome,
errors and live-region text are destroyed before it renders. Credentials live in memory only (no
storage, cookies or URL), and a reply that lands after a hand-off is discarded. Setup is operator
driven: from the repository root, `scripts/demo.sh` launches the real Development
Host with disposable PostgreSQL, prepares a fresh synthetic campaign, redeems both
seats, and serves this route at `http://127.0.0.1:4300/hot-seat`. Paste the two
seat credentials privately; alternatively enter a campaign ID and operator secret
for an existing host. No credentials appear in URLs or browser storage.
Maproom automatically discovers the first seat and prompts its player to take the device.
After confirmation or acceptance, it fetches that seat's advertised openings. Consecutive
decisions stay on screen for the same player. When only the other seat has an opening,
the screen clears before asking that player to take the device. While waiting, Maproom
checks read-only discovery every three seconds. Host rejection pauses advancement and
offers a manual retry. Unsupported openings show a warning.

An optional seat observation `terminal` carries `result`, `axisWells`, `commonwealthWells` and
`turn`. Maproom clears private facts and credentials and shows the shared Host verdict, even
when scores tie. **Start new game** returns to setup for another campaign. It leaves the
existing save intact. The provisional result mapping lives in `v2/terminal-result.ts`.

For the Technical Preview, Maproom automatically submits a traced forced choice only when
discovery advertises one form and its owner cut contains one matching option. Cycle Finish,
truck convoy pass, and eligible reserve and movement completions use the ordinary owner
submission path. Initiative, reserve release, combat selection, Reaction and competing
forms remain player decisions. At rail movement, **Review and end phase** confirms a sequence
of up to four post-combat passes. Maproom requests each new opening and stops on a rejection,
seat change, or change in expected position or options. The seat sees a completion note.

Two fresh connected runs reached the open Turn 2 Reserve checkpoint. Both picked the last
open form. The first-option run kept the singleton Second reserve confirmation manual.
Each phase review authorized four individually accepted submissions.

Maproom now also submits that single Second reserve completion in Turn 1, operation
stage 1 when the second player has one matching owner form, one completion and one
reference. Any designation alternative still requires a player choice. The connected
measurements above predate this change.

| Selected option | Accepted submissions | Manual choices | Phase reviews | Seat changes | Find clicks | Total clicks before → after |
| --------------- | -------------------- | -------------- | ------------- | ------------ | ----------- | --------------------------- |
| Last            | 60                   | 19             | 6             | 8            | 0           | 210 → 54                    |
| First           | 68                   | 23             | 6             | 5            | 0           | 225 → 59                    |

Click totals include starting the session, revealing each seat, and selecting and submitting
each manual choice. They exclude credential entry. Baseline clicks also include manual
discovery and the outgoing player's hand-off control. Counts describe these two synthetic
paths. Other legal branches may still be unsupported.

### Embedded local play

From the repository root, run `scripts/build-play.sh` once and `scripts/play.sh` to play.
The browser opens Race to the Wells v2 with both seats. If needed, open the printed URL,
select **Open local seat file**, and choose the file named by the launcher.
The browser reads the two credentials into the hot-seat session. The Host serves the production
bundle and existing v2 API from the same loopback port. See [save recovery, verification and
packaging](../../docs/work/embedded-local-play.md).

### Real demo verification (opt-in)

In terminal 1, from the repository root:

```sh
scripts/demo.sh --credentials-file /tmp/maproom-demo-seat-credentials.jsonl
```

In terminal 2, once the launcher reports readiness:

```sh
cd src/Cna.Maproom
npx playwright install chromium
MAPROOM_DEMO_CREDENTIAL_FILE=/tmp/maproom-demo-seat-credentials.jsonl npm run test:e2e:demo
```

Set `MAPROOM_DEMO_CHOICE=first` to exercise the first-option policy on a fresh campaign.

Use a new absolute path per launch. The private file is mode 0600, contains both
fresh seat credentials, and is removed when the launcher stops. The connected
test is separate from ordinary PR Playwright runs and executes nightly/on demand
in the Maproom live demo workflow. It drives owner choices through the UI and
stops before submitting the open next-turn Reserve choice. Video is collected in
`test-results/demo`; credential setup is masked and traces disabled (request
bodies contain bearer credentials). Do not record the setup terminal.

Interactive launch prints the one-run operator secret privately. To renew
expired or rejected seats, end the browser session, enter the same campaign ID
and operator secret in operator setup, then issue both seats again. The seat
expiry and any exposed decision deadline are displayed in local time; the Host
still determines actual expiry/timeout. Refresh discovery after a choice or timeout.

### State-of-play scope

The read-only panel uses `POST /api/v2/campaigns/{campaignId}/observation` (T6),
with the existing seat credential, after explicit discovery and accepted
receipts. The typed client validates campaign/seat identity, revision and
shape; hand-off removes the previous seat's observation. It displays current
turn, operation stage, active side, position, own elements/locations and
deadline when the Host exposes them. If the observation fails without a seat
authorization error, opening-specific facts remain available and are labelled
as such. Missing data is never inferred from proposed choices.

On current Hosts, the T6 observation carries visible location IDs and labels without
coordinates. Maproom retains the read-only panel when inline layout data is absent or
invalid. It never guesses positions. On the normal `/hot-seat` route, an authorized
inline layout enables the map. Own strength appears in State of play even without a map.

### Mock Wells hot-seat (development only)

`/hot-seat-wells` uses a development fixture for the fake campaign ID
`campaign-wells-fixture` in `e2e/hot-seat.spec.ts`. The scenario card, well
holders and running tally are labelled sample data. End my moves appears only
for an offered completion.

The development Wells hot-seat route uses the 12-column, 13-row v2 board. Its
committed fixture contains public terrain, ridge, track and road edges, and
three well markers. The separate 180-cell v1 lab remains available at
`/hex-lab`. Regenerate both from the invented packs with
`python3 scripts/generate-wells-layout.py` from this directory.

The seat observation supplies every own counter and apparent contact. A dashed
question mark identifies contact reports, and its label distinguishes current
from last-known information. The decision form remains available alongside the
map. Selecting an own counter highlights explicitly offered movement, retreat
or contact-target hexes. Reviewing a hex preserves each alternative's action ref.

#### Inline observation adapter

The Host follow-up is tracked in [issue #748](https://github.com/dills122/sandtable/issues/748).
See `projects/maproom-alpha/src/app/hot-seat/layout-provider.ts` for `ScenarioFields` and
`inlineScenario`. Send `layoutVersion: 1`, `layoutHash`, `layout`, optional `tally` and optional
`turnCard` alongside the existing observation fields. Each envelope carries its own binding.

- **Layout identity.** Bind `layoutVersion` and `layoutHash` to the observation's
  `campaignId`, `audience` and `observationRevision`. The layout envelope uses
  `version: 1` and `gridOrientation: "pointy-odd-row-one-based"`.
- **Authorized geography.** Supply `hexes[] {id, col, row, terrain}`,
  `hexsides[] {from, to, kind}` and `markers[] {hexId, kind, label}` for the seat.
  The Ledge's escarpment uses `kind: "ridge"` along shared boundaries. The v2
  pack has no distinct escarpment enum or cliff direction.
- **Wells.** Expose authorized `tally.wells[] {hexId, holder}`, `current`,
  completed `history[]` and nullable `endSummary` under the same binding.
  Each row contains `turn` and both sides' `wellsHeld` and `cumulativeLosses`.
  Core supplies the derived tally.
- **Own strength.** The map and seat panel accept nonnegative finite numbers, including zero.
  The Host still needs to define the source and unit for an optional
  `ownElements[].strength` wire field. An absent value means unknown.

## Hex map lab (development only)

Open `http://127.0.0.1:4200/hex-lab` after `npm start` to explore the invented
Race to the Wells layout, select own counters and choose supplied fixture
destinations. The 7,000-cell toggle exercises the canvas terrain path. Storybook
includes the same component under Workspace / Hex map. No Host connection or
authority changes are involved. See the
[layout contract proposal](../../docs/design/maproom-hex-map-contract.md) for
geometry, fixture generation, fog-of-war boundaries and benchmark reproduction.

## Project boundaries

| Path                                          | Responsibility                                                                                      |
| --------------------------------------------- | --------------------------------------------------------------------------------------------------- |
| `projects/maproom-alpha/src/app`              | Lazy route, feature-local SignalStore, synthetic formations and app-owned Formly pattern            |
| `projects/field-atlas/src/lib`                | Exported panel, status label and interactive unit counter                                           |
| `projects/field-atlas/src/styles`             | Semantic tokens, public Material theme overrides, global type/interaction rules and Tailwind bridge |
| `projects/field-atlas/stories`                | Design overview, foundations, Material controls and component states                                |
| `projects/maproom-alpha/src/app/*.stories.ts` | App-owned composition patterns shown in the same workshop                                           |
| `.storybook`                                  | Shared Storybook configuration, Angular/Vite renderer and accessibility addon                       |
| `e2e`                                         | Browser, responsive, accessibility and Storybook smoke checks                                       |

**Storybook is the living implementation reference.** Start here explains ownership; Foundations
shows live tokens and typography; Material demonstrates upstream controls; Components documents
our reusable API; Patterns and Workspace show actual app compositions. Update stories alongside
component changes. The library never imports app code. There is no speculative core/utils package;
extract shared logic only when a second consumer needs it.

Use `@sandtable/field-atlas` imports, not deep library paths. App and Storybook resolve the public
API to source for live reload. `npm run build:lib` separately verifies Angular package compilation.
The internal package is private. Its styles are copied to `dist/field-atlas/styles`; consumers need
Material and the font packages declared as peers, plus Tailwind/PostCSS when using `utilities.css`.

## Stack and compatibility

Angular/CLI/Material/CDK 22.2.3; Formly core/material 10.0.1; NgRx Signals 22.0.1;
Storybook Angular/Vite 10.6.2; Tailwind 4; TypeScript 6; zoneless standalone components.
The lockfile records all tooling versions. No `--force` or `--legacy-peer-deps` install is needed.

Formly is the official `@ngx-formly` package. Its guide still links the v6→v7 migration,
but [the official v10.0.1 release](https://github.com/ngx-formly/ngx-formly/releases/tag/v10.0.1)
and npm's `latest` tag agree. The specimen checks required validation, typed value narrowing,
initially disabled fields, re-enabling and reviewed-state invalidation. Fixed-form examples use
typed Reactive Forms; the app also provides an explicitly typed control for its Formly field.

The current Lucide package is `@lucide/angular` (standalone, signal based). The older
`lucide-angular` package's published peers do not include Angular 22. Storybook's documentation
renderer has development-only React dependencies; the app has no React runtime. Deprecated
`@angular/animations` is a Storybook framework peer, installed as a dev dependency; app motion
uses CSS and reduced-motion preferences.

[Angular compatibility](https://angular.dev/reference/versions),
[Storybook Angular/Vite](https://storybook.js.org/docs/get-started/frameworks/angular-vite),
[Formly setup](https://formly.dev/docs/guide/getting-started/).

## Verification

```sh
npm run check
npx playwright install chromium
npm run test:e2e
# If another Maproom app already occupies 4200, use a separate app port:
MAPROOM_E2E_PORT=4210 npm run test:e2e
```

`check` runs formatting, ESLint (including Angular template accessibility rules), strict TypeScript,
Angular TestBed/Vitest tests, production app/library builds and a static Storybook build.
Playwright starts the two loopback servers when needed and checks selection parity, keyboard
operation, form validation, initial disabled state, six viewport widths, 200% text and axe WCAG A/AA.
For a machine with Chrome installed, `PLAYWRIGHT_CHANNEL=chrome npm run test:e2e` is also supported.
The CI workflow installs pinned Playwright Chromium. Reports go to ignored `playwright-report/`
and traces to `test-results/` on failure.

Build outputs: `dist/maproom-alpha/browser`, `dist/field-atlas` and `dist/storybook`.
App budgets: 500kB initial warning / 1MB error, 9.5kB component CSS warning / 10kB error.
The workspace component compiles to 9.06kB after adding its scoped map overlay and responsive
panel rules; other components remain below the shared limit.
Storybook may report large development-documentation chunks; those are not shipped with the app.

## Design and current limits

Newsreader and IBM Plex Sans ship locally through Fontsource; licenses live under
`projects/field-atlas/licenses`. `_tokens.scss` is the canonical implemented palette/spacing/type
source. Both consumers load the same `styles.scss` and `utilities.css`; Tailwind's preflight is
excluded so Material and Field Atlas own control styling. Use public Material Sass overrides.

The shell has eight synthetic formations and coherent map/list/ledger selection. Its map supports
bounded mouse, pen and touch drag at the selected zoom; the fitted 100% view stays fixed during
drag. Hex overlay geometry keeps its proportions across panel sizes. Arrow keys pan a focused
zoomed map; locate/fit and zoom controls remain available. The full-screen map keeps selection
and camera state, traps focus,
closes with Escape, and links the selected formation back to its orders. Formations and Orders
show/hide controls live in their panel headers. The order inspector has more space for the selected
formation, its last known position, draft, review, issue and recovery controls. MAP-03B stages per-formation
drafts, explicit review, delayed accepted/rejected/stale results, a lost-reply readback and an
unsupported Combat-entry stop. Confirmed positions move only after a staged acceptance; a pending
result remains tied to its submitted formation even if selection changes. Refresh after a stale or
rejected result requires new review. One unresolved fixture result blocks another issue; its
recovery control remains available when inspecting a different formation. The pending formation's
destination is locked until the result is known. MAP-03C adds searchable/sortable four-field ledger
rows, an expanded records view and selected/all-visible fixture War Diary entries with map locate.
War Diary scope and Fixture result use the Field Atlas choice control: its open option list is
themed and keyboard accessible, including at narrow widths and in forced-colors mode.
Accepted examples update map, roster, inspector, ledger and diary from the same local result.
Narrow widths stack panels; keyboard focus pans clipped counters into view when zoomed. No legal
actions, authoritative turn resolution, network receipt, persistence or real reconnect exists.
Connected play remains open.
