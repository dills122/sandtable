# History: Maproom and product direction (August–December 2026)

**Era:** 2026-08-15 (product spikes) to 2026-12-18 (Maproom terminal verdict). **Status:** the
Maproom is the Technical Preview hot-seat client. Current truth is in the
[Maproom README](../../src/Cna.Maproom/README.md), the
[local server and Angular Maproom plan](../design/local-game-server-maproom-plan.md), the
[design system](../design/maproom-design-system-v0.md),
[hex map contract](../design/maproom-hex-map-contract.md) and
[scenario UI contract](../design/maproom-scenario-ui-contract.md). This page replaces the removed
product spikes, two draft Maproom plans and the October dependency triage. The originals are in the
`docs-archive-2026-12-19` tag.

## Product decisions (accepted 2026-08-16)

| ID | Decision |
| --- | --- |
| WEB-DEC-001 | Web-first and asynchronous-first; local hot-seat comes before hosted friend play |
| WEB-DEC-002 | TypeScript web client behind ASP.NET Core; **Blazor excluded in all forms** |
| WEB-DEC-003 | webDiplomacy informs product ideas and success factors only, never code, schemas or assets |
| WEB-DEC-004 | Vue 3 + Vite was chosen at the time. **Superseded:** the Maproom plan adopted Angular, Material/CDK, NgRx SignalStore and an OpenAPI-generated `HttpClient` |
| WEB-DEC-005 | Long campaigns default to low-frequency "Campaign Cruise". A faster Engagement Session needs explicit, time-boxed consent |
| WEB-DEC-006 | Human or deterministic Staff control per side, only through a versioned delegation |

The related research is the commander personas spike (a persona is a versioned Command policy), the
lightweight persona models spike (evaluation direction only; no model approved), and the web-play
shape and webDiplomacy studies. All were approved as direction and gated behind the gameplay
roadmap. The Player Intent Composer is in [foundation capabilities](foundation-capabilities.md).

## Delivery arc

- **MAP-00 to 17 (October–November):** Angular workspace and Storybook, the Field Atlas design system,
  and the style study at [`design/maproom-style-study/`](../design/maproom-style-study/index.html).
  Connected local read; trusted host protocol MAP-05
  ([spec](../specs/maproom-trusted-host-protocol-v1.md)). The October 24 dependency triage found
  production dependencies clean. Dev-toolchain advisories (vite nested under the Angular build,
  Storybook and vitest) were tracked separately.
- **November 17 to 25:** real action-submission adapter (#382), same-tab hot-seat privacy test
  (#383), typed v2 owner API client (#610), generic opening renderer (#612), hot-seat shell with
  hand-off and privacy negatives (#614).
- **November 28 to 30:** real local hot-seat demo (#678), seat-filtered observation consumed (#690),
  hex map prototype (#712), mocked Wells hot-seat UI (#715), fewer clicks through automatic discovery
  (#739), and the Race to the Wells v2 hex map (#745).
- **December 18:** shared terminal verdict and return to setup (#767), seat-bound geography with well
  tallies (#768), and the traced singleton Second reserve opening (#769).

## Draft plans that were not adopted as written

The November "play experience" and "local game API v1" plans were drafts for review. Their
recommendations were flagged as recommendations. Hot-seat, automatic discovery and phase review
shipped through the PRs above. Networked play is still a roadmap gate.

## Lessons

1. Seat privacy needs negative tests in the UI (no prior seat's draft in the DOM), not only in the
   Host.
2. The client renders engine offers and does not simulate rules. Offer drift is an engine bug,
   tracked as #726.

## Restoring a file

```bash
git show docs-archive-2026-12-19:docs/design/maproom-play-experience-plan.md
git show docs-archive-2026-12-19:docs/research/persona-models-and-web-play-synthesis.md
```
