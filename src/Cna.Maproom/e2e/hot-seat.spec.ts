import geography from '../projects/maproom-alpha/src/app/hex-map/wells-v2.development.json';
import AxeBuilder from '@axe-core/playwright';
import { expect, Page, test } from '@playwright/test';

/**
 * The CI job has no .NET Host, so the v2 API is a route-level fake. Its response shapes were
 * captured from a live Cna.LocalCampaignSimulator run (Stage 1 synthetic campaign).
 */
const AXIS_SECRET = 'AXIS-SECRET-0123456789';
const CW_SECRET = 'CW-SECRET-9876543210';
const axisCredential = JSON.stringify({
  campaignId: 'campaign-local-simulator',
  audience: 'axis',
  epoch: 1,
  secret: AXIS_SECRET,
  expiresUnixMs: 1795589959493,
});
const cwCredential = JSON.stringify({
  campaignId: 'campaign-local-simulator',
  audience: 'commonwealth',
  epoch: 1,
  secret: CW_SECRET,
  expiresUnixMs: 1795589959517,
});
// Mock observation for the full-board North seat. Static layout never supplies placements.
const northStart = [
  'c02-r03',
  'c06-r03',
  'c10-r03',
  'c01-r01',
  'c03-r01',
  'c05-r01',
  'c07-r01',
  'c09-r01',
  'c11-r01',
  'c02-r01',
  'c04-r01',
  'c06-r01',
  'c08-r01',
  'c10-r01',
];
const AXIS_REF = 'act.a7c953015203e6f8635edcafa906e5683dcc2a94e3671e944df5ed16eacd9397';
const cut = (value: unknown) => Buffer.from(JSON.stringify(value)).toString('base64');

interface Seen {
  stage: string;
  secret: string;
  kind: 'discovery' | 'openings' | 'actions' | 'observation';
  publicActionRef?: string;
  openingRevision?: number;
}

async function fakeHost(
  page: Page,
  wells = false,
  rejectMove = false,
  fullBoard = false,
  final?: {
    result: string;
    axisWells: number;
    commonwealthWells: number;
    turn: number;
    seat: string;
  },
): Promise<Seen[]> {
  const seen: Seen[] = [];
  let axisInitiativeDone = false;
  let movesEnded = false;
  const campaignId = wells ? 'campaign-wells-fixture' : 'campaign-local-simulator';
  const otherRef = 'act.' + 'b'.repeat(64);
  const endRef = 'act.' + 'c'.repeat(64);
  await page.route('**/api/v2/campaigns/**', async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const body = request.postDataJSON() as {
      credential: { audience: string; secret: string };
      stage: string;
      openingRevision?: number;
      publicActionRef?: string;
      actingElementId?: string;
    };
    const kind = path.endsWith('/observation')
      ? 'observation'
      : path.endsWith('/actions')
        ? 'actions'
        : path.endsWith('/openings/open')
          ? 'discovery'
          : 'openings';
    seen.push({
      stage: body.stage,
      secret: body.credential.secret,
      kind,
      publicActionRef: body.publicActionRef,
      openingRevision: body.openingRevision,
    });
    const unavailable = {
      status: 409,
      json: { contractVersion: 2, code: 'unavailable', requestId: 'rq' },
    };
    if (kind === 'observation') {
      const inline = fullBoard && !wells;
      const binding = {
        version: 1,
        campaignId,
        audience: body.credential.audience,
        observationRevision: (axisInitiativeDone ? 'b' : 'a').repeat(64),
      };
      const totals = {
        turn: 1,
        axis: { wellsHeld: 1, cumulativeLosses: 0 },
        commonwealth: { wellsHeld: 0, cumulativeLosses: 2 },
      };
      await route.fulfill({
        json: {
          contractVersion: 2,
          campaignId,
          audience: body.credential.audience,
          terminal:
            axisInitiativeDone && final?.seat === body.credential.audience
              ? {
                  result: final.result,
                  turn: final.turn,
                  axisWells: final.axisWells,
                  commonwealthWells: final.commonwealthWells,
                }
              : null,
          observationRevision: (axisInitiativeDone ? 'b' : 'a').repeat(64),
          position: {
            gameTurn: inline ? 2 : 1,
            operationStage: 1,
            positionId: 'mock-position',
            activeSide: body.credential.audience,
          },
          worldAvailable: true,
          deadline: null,
          ...(inline
            ? {
                layoutVersion: 1,
                layoutHash: geography.layoutHash,
                layout: { ...binding, ...geography },
                tally: {
                  ...binding,
                  wells: geography.markers.map(({ hexId }, i) => ({
                    hexId,
                    holder: ['axis', 'unknown', 'unheld'][i],
                  })),
                  current: totals,
                  history: [totals],
                  endSummary: null,
                },
                turnCard: {
                  ...binding,
                  turn: 2,
                  totalTurns: 3,
                  initiative: 'Axis',
                  weather: 'Clear',
                },
              }
            : {}),
          ownElements: [
            ...(fullBoard
              ? northStart.slice(1).map((currentLocationId, i) => ({
                  elementId: 'foot-' + (i + 2),
                  displayLabel: 'Foot-' + String(i + 2).padStart(2, '0'),
                  currentLocationId,
                }))
              : []),
            {
              elementId: body.credential.audience + '-own',
              ...(inline ? { strength: 7 } : {}),
              currentLocationId: inline
                ? northStart[0]
                : wells
                  ? axisInitiativeDone && body.credential.audience === 'axis'
                    ? 'c02-r04'
                    : fullBoard
                      ? northStart[0]
                      : 'c01-r01'
                  : 'mock-location',
              displayLabel: fullBoard ? 'Foot-01' : body.credential.audience + '-own',
            },
          ],
          visibleLocations: fullBoard
            ? geography.hexes.map(({ id }) => ({ locationId: id, label: id }))
            : wells
              ? ['c01-r01', 'c02-r04', 'c02-r08'].map((locationId) => ({
                  locationId,
                  label: locationId,
                }))
              : [{ locationId: 'mock-location', label: 'Mock location' }],
          visibleEdges: [],
          apparentContacts:
            wells && body.credential.audience === 'axis'
              ? [
                  {
                    handle: 'report-7',
                    observerFormationId: 'mock',
                    apparentLocationId: fullBoard ? 'c07-r08' : 'c02-r04',
                    identification: 'presence',
                    access: 'observer',
                    isCurrent: false,
                  },
                  {
                    handle: 'outside-cut',
                    observerFormationId: 'mock',
                    apparentLocationId: 'off-board',
                    identification: 'presence',
                    access: 'observer',
                    isCurrent: true,
                  },
                ]
              : [],
        },
      });
      return;
    }
    if (path.endsWith('/openings/open')) {
      await route.fulfill({
        json: {
          contractVersion: 2,
          campaignId,
          audience: body.credential.audience,
          open:
            wells && movesEnded && body.credential.audience === 'commonwealth'
              ? [
                  {
                    openingStage: 'movement-segment-completion',
                    actionStage: 'movement-segment-completion',
                    actingElementIds: ['completion'],
                    ruleNotImplemented: false,
                  },
                ]
              : wells
                ? body.credential.audience === 'axis' && !movesEnded
                  ? [
                      ...(!axisInitiativeDone
                        ? [
                            {
                              openingStage: 'movement',
                              actionStage: 'movement',
                              actingElementIds: ['axis-own'],
                              ruleNotImplemented: false,
                            },
                          ]
                        : []),
                      {
                        openingStage: 'movement-segment-completion',
                        actionStage: 'movement-segment-completion',
                        actingElementIds: ['completion'],
                        ruleNotImplemented: false,
                      },
                    ]
                  : []
                : body.credential.audience === 'axis' && !axisInitiativeDone
                  ? [
                      {
                        openingStage: 'initiative-order',
                        actionStage: 'initiative-order',
                        actingElementIds: ['land.initiative-order'],
                        ruleNotImplemented: false,
                      },
                    ]
                  : [],
        },
      });
      return;
    }
    if (wells && kind === 'actions') {
      if (rejectMove) {
        await route.fulfill({
          status: 409,
          json: { contractVersion: 2, code: 'rule-not-implemented', requestId: 'rq' },
        });
        return;
      }
      if (
        body.credential.audience !== 'axis' ||
        ![AXIS_REF, otherRef, endRef].includes(body.publicActionRef ?? '')
      ) {
        await route.fulfill(unavailable);
        return;
      }
      if (body.publicActionRef === endRef) movesEnded = true;
      else axisInitiativeDone = true;
      await route.fulfill({
        json: {
          contractVersion: 2,
          accepted: true,
          openingRevision: 1,
          publicActionRef: body.publicActionRef,
        },
      });
      return;
    }
    if (
      wells &&
      (body.credential.audience === 'axis' || movesEnded) &&
      ['movement', 'movement-segment-completion'].includes(body.stage)
    ) {
      const move = body.stage === 'movement';
      await route.fulfill({
        json: {
          contractVersion: 2,
          campaignId,
          audience: body.credential.audience,
          stage: body.stage,
          actingElementId: move ? 'axis-own' : 'completion',
          revision: 1,
          visibleCutBase64: cut(
            move
              ? {
                  movementOffers: [3, 4].map((totalCostNumerator) => ({
                    elementId: 'axis-own',
                    originLocationId: fullBoard ? northStart[0] : 'c01-r01',
                    destinationLocationId: 'c02-r04',
                    totalCostNumerator,
                    totalCostDenominator: 2,
                    costBreakdown: ['Fixture cost'],
                  })),
                }
              : { choices: ['complete'] },
          ),
          publicActionRefs: move ? [AXIS_REF, otherRef] : [endRef],
        },
      });
      return;
    }
    if (kind === 'actions') {
      if (body.credential.audience !== 'axis' || body.publicActionRef !== AXIS_REF) {
        await route.fulfill(unavailable);
        return;
      }
      axisInitiativeDone = true;
      await route.fulfill({
        json: { contractVersion: 2, accepted: true, openingRevision: 1, publicActionRef: AXIS_REF },
      });
      return;
    }
    if (
      body.credential.audience === 'axis' &&
      body.stage === 'initiative-order' &&
      !axisInitiativeDone
    ) {
      await route.fulfill({
        json: {
          contractVersion: 2,
          campaignId: 'campaign-local-simulator',
          audience: 'axis',
          stage: 'initiative-order',
          actingElementId: 'land.initiative-order',
          revision: 1,
          visibleCutBase64: cut({
            contractVersion: 1,
            campaignId: 'campaign-local-simulator',
            positionId: 'land.position.operation-1.initiative-declaration',
            choices: ['act-first', 'act-last'],
          }),
          publicActionRefs: [
            AXIS_REF,
            'act.fb537fdd79245af1a826178d78e5fbb5293733a3cf2d5e33af1eb6e36552a24a',
          ],
        },
      });
      return;
    }
    await route.fulfill(unavailable);
  });
  return seen;
}

const axe = (page: Page) =>
  new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa']).analyze();

async function startSession(page: Page, wells = false) {
  await page.goto(wells ? '/hot-seat-wells' : '/hot-seat');
  await page
    .getByLabel('Axis seat credential (JSON)')
    .fill(
      wells
        ? axisCredential.replace('campaign-local-simulator', 'campaign-wells-fixture')
        : axisCredential,
    );
  await page
    .getByLabel('Commonwealth seat credential (JSON)')
    .fill(
      wells
        ? cwCredential.replace('campaign-local-simulator', 'campaign-wells-fixture')
        : cwCredential,
    );
  await page.getByRole('button', { name: 'Start session' }).click();
}

for (const final of [
  { seat: 'axis', result: 'axis', title: 'Axis win', axisWells: 2, commonwealthWells: 1 },
  {
    seat: 'commonwealth',
    result: 'commonwealth',
    title: 'Commonwealth win',
    axisWells: 0,
    commonwealthWells: 2,
  },
  { seat: 'axis', result: 'draw', title: 'Draw', axisWells: 1, commonwealthWells: 1 },
]) {
  test('shared final score for ' + final.title, async ({ page }, testInfo) => {
    const seen = await fakeHost(page, false, false, false, { ...final, turn: 3 });
    await startSession(page);
    await page.getByRole('button', { name: /I am the Axis player/ }).click();
    await page.getByRole('radio', { name: 'act-first' }).check();
    await page.getByRole('button', { name: 'Submit choice' }).click();
    if (final.seat === 'commonwealth') {
      await expect(page.getByText('Waiting for Axis: operation stage 1')).toBeVisible();
      await page.getByRole('button', { name: /hand the device to the Commonwealth/ }).click();
      await page.getByRole('button', { name: /I am the Commonwealth player/ }).click();
    }
    await expect(page.getByRole('heading', { name: final.title })).toBeFocused();
    await expect(page.getByText(/Game over · Turn 3/)).toBeVisible();
    await expect(page.locator('dt')).toHaveText(['Axis', 'Commonwealth']);
    await expect(page.locator('dd')).toHaveText([
      String(final.axisWells),
      String(final.commonwealthWells),
    ]);
    await expect(page.getByRole('button')).toHaveCount(1);
    await expect(page.locator('mr-opening-form, mr-seat-map, input')).toHaveCount(0);
    expect(await page.content()).not.toMatch(
      /axis-own|commonwealth-own|act-first|Choice accepted|Waiting for/,
    );
    expect(seen.filter((r) => r.kind === 'actions')).toHaveLength(1);
    if (final.result === 'axis') {
      expect((await axe(page)).violations).toEqual([]);
      await page.screenshot({ path: testInfo.outputPath('result.png') });
    }
    await page.getByRole('button', { name: 'Start new game' }).press('Enter');
    await expect(page.getByRole('heading', { name: 'Start a hot-seat session' })).toBeFocused();
    await expect(page.getByLabel('Axis seat credential (JSON)')).toHaveValue('');
  });
}

test('setup, hand-off and seat screens have no WCAG A/AA violations', async ({ page }) => {
  await fakeHost(page);
  await page.goto('/hot-seat');
  expect((await axe(page)).violations).toEqual([]);
  await startSession(page);
  await expect(
    page.getByRole('heading', { name: /Pass the device to the Axis player/ }),
  ).toBeFocused();
  expect((await axe(page)).violations).toEqual([]);
  await page.getByRole('button', { name: /I am the Axis player/ }).click();
  await expect(page.getByRole('heading', { name: 'Axis seat' })).toBeFocused();
  await expect(page.getByRole('radio', { name: 'act-first' })).toBeVisible();
  expect((await axe(page)).violations).toEqual([]);
});

test('hand-off removes the prior seat from DOM, live regions, storage and later requests', async ({
  page,
}) => {
  const seen = await fakeHost(page);
  await startSession(page);
  // Setup inputs are cleared once the credentials are taken.
  await page.getByRole('button', { name: /I am the Axis player/ }).click();
  await page.getByRole('radio', { name: 'act-first' }).check();
  await page.getByRole('button', { name: 'Submit choice' }).click();
  await expect(page.getByRole('status').filter({ hasText: 'Choice accepted' })).toBeVisible();
  await expect(page.getByText('axis-own — Mock location')).toBeVisible();

  await page.getByRole('button', { name: /hand the device to the Commonwealth player/ }).click();
  await expect(
    page.getByRole('heading', { name: /Pass the device to the Commonwealth player/ }),
  ).toBeFocused();

  // Privacy negatives: nothing of the Axis seat survives in the page.
  const text = await page.locator('body').innerText();
  const html = await page.content();
  for (const leaked of [
    'act-first',
    'act-last',
    'Choice accepted',
    'initiative-declaration',
    'Axis seat',
  ]) {
    expect(text).not.toContain(leaked);
  }
  for (const leaked of [AXIS_SECRET, CW_SECRET, AXIS_REF, 'act-first'])
    expect(html).not.toContain(leaked);
  await expect(page.locator('mr-opening-form')).toHaveCount(0);
  await expect(page.getByText('axis-own — Mock location')).toHaveCount(0);
  for (const region of await page.getByRole('status').all()) {
    expect(await region.innerText()).toMatch(
      /^Screen cleared\. Waiting for the Commonwealth player\.$/,
    );
  }
  expect(await page.title()).toBe('Maproom · hand-off');
  expect(page.url()).not.toMatch(/SECRET|act\./);
  const storage = await page.evaluate(() => ({
    local: Object.keys(localStorage),
    session: Object.keys(sessionStorage),
    cookie: document.cookie,
  }));
  expect(storage).toEqual({ local: [], session: [], cookie: '' });

  // The Commonwealth seat sees only its own (empty) decisions and never reuses the Axis secret.
  const before = seen.length;
  await page.getByRole('button', { name: /I am the Commonwealth player/ }).click();
  // Before any lookup: no stale Axis decision, outcome or option may be on the Commonwealth screen.
  await expect(page.getByRole('heading', { name: 'Commonwealth seat' })).toBeVisible();
  await expect(page.locator('mr-opening-form')).toHaveCount(0);
  expect(await page.locator('body').innerText()).not.toMatch(/act-first|Choice accepted/);
  await expect(page.getByText('Waiting for Commonwealth: operation stage 1')).toBeVisible();
  const after = seen.slice(before);
  expect(after.length).toBeGreaterThan(0);
  expect(after.filter((r) => r.kind !== 'discovery').every((r) => r.secret === CW_SECRET)).toBe(
    true,
  );
  expect(await page.locator('body').innerText()).not.toContain('act-first');
  expect(
    await page.evaluate(() => [Object.keys(localStorage), Object.keys(sessionStorage)]),
  ).toEqual([[], []]);
});

test('whole hand-off is operable from the keyboard', async ({ page }) => {
  await fakeHost(page);
  await page.goto('/hot-seat');
  await page.getByLabel('Axis seat credential (JSON)').fill(axisCredential);
  await page.getByLabel('Commonwealth seat credential (JSON)').fill(cwCredential);
  await page.keyboard.press('Enter');
  const proceed = page.getByRole('button', { name: /I am the Axis player/ });
  await proceed.focus();
  await page.keyboard.press('Enter');
  await page.getByRole('radio', { name: 'act-first' }).focus();
  await page.keyboard.press('Space');
  await expect(page.getByRole('radio', { name: 'act-first' })).toBeChecked();
  await expect(page.getByRole('button', { name: 'Submit choice' })).toBeEnabled();
  await page.getByRole('button', { name: 'Submit choice' }).focus();
  await page.keyboard.press('Enter');
  await expect(page.getByText('Choice accepted.')).toBeVisible();
});

test('a malformed or mismatched credential is refused without starting a session', async ({
  page,
}) => {
  await fakeHost(page);
  await page.goto('/hot-seat');
  await page.getByLabel('Axis seat credential (JSON)').fill('nope');
  await page.getByLabel('Commonwealth seat credential (JSON)').fill(cwCredential);
  await page.getByRole('button', { name: 'Start session' }).click();
  await expect(page.getByRole('alert')).toContainText('not valid credential JSON');
  await page.getByLabel('Axis seat credential (JSON)').fill(cwCredential);
  await page.getByRole('button', { name: 'Start session' }).click();
  await expect(page.getByRole('alert')).toContainText('one Axis and one Commonwealth');
  await expect(page.getByRole('heading', { name: 'Start a hot-seat session' })).toBeVisible();
});

test('ending the session forgets the credentials', async ({ page }) => {
  const seen = await fakeHost(page);
  await startSession(page);
  await page.getByRole('button', { name: 'End session' }).click();
  await expect(page.getByRole('heading', { name: 'Start a hot-seat session' })).toBeVisible();
  expect(await page.content()).not.toContain(AXIS_SECRET);
  expect(seen.every((request) => request.kind === 'discovery')).toBe(true);
});

test('normal hot-seat renders inline seat geography, wells and own strength', async ({
  page,
}, testInfo) => {
  await page.setViewportSize({ width: 1440, height: 1100 });
  await fakeHost(page, false, false, true);
  await startSession(page);
  await page.getByRole('button', { name: /I am the Axis player/ }).click();
  const map = page.getByRole('region', { name: 'Seat map', exact: true });
  await expect(map.locator('.coordinate')).toHaveCount(156);
  await expect(map.locator('.ridge')).toHaveCount(40);
  await expect(map.locator('.track')).toHaveCount(6);
  await expect(map.locator('.road')).toHaveCount(2);
  await expect(map.locator('.marker')).toHaveText([
    /Well 1 · Axis/,
    /Well 2 · unknown/,
    /Well 3 · unheld/,
  ]);
  await map.getByRole('button', { name: /Foot-01, own unit.*strength 7/ }).press('Enter');
  await expect(map.getByText(/Selected: Foot-01.*strength 7/)).toBeVisible();
  await expect(page.locator('.state-summary')).toContainText('Strength 7');
  const panel = page.getByRole('region', { name: 'Race to the Wells' });
  await expect(panel).not.toContainText('Mock scenario');
  await expect(panel).toContainText('Axis: 1/3 wells');
  await expect(panel).toContainText('Commonwealth: 0/3 wells');
  await panel.getByText('Completed turns').press('Enter');
  await expect(panel.getByRole('table')).toContainText('2 lost');
  expect((await axe(page)).violations).toEqual([]);
  await page.screenshot({ path: testInfo.outputPath('map.png'), fullPage: true });
  await page.setViewportSize({ width: 375, height: 800 });
  await expect(panel.getByRole('table')).toBeVisible();
  await expect(page.locator('.state-summary')).toContainText('Strength 7');
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(375);
  await page.getByRole('button', { name: /hand the device to the Commonwealth/ }).click();
  await expect(page.getByRole('heading', { name: /Pass the device/ })).toBeVisible();
  expect(await page.content()).not.toMatch(/Foot-01|Strength 7|Running tally|Well 1/);
});

test('technical preview draws the full v2 board from mocked seat facts', async ({
  page,
}, testInfo) => {
  await page.setViewportSize({ width: 1440, height: 1100 });
  await page.emulateMedia({ reducedMotion: 'reduce' });
  await fakeHost(page, true, false, true);
  await startSession(page, true);
  await page.getByRole('button', { name: /I am the Axis player/ }).click();
  const map = page.getByRole('region', { name: 'Seat map', exact: true });
  await expect(map.locator('.coordinate')).toHaveCount(156);
  await expect(map.getByText('The Ledge (escarpment as ridge)', { exact: true })).toBeVisible();
  await expect(map.locator('.ridge')).toHaveCount(40);
  await expect(map.locator('.marker')).toHaveCount(3);
  await expect(map.locator('fa-unit-counter')).toHaveCount(14);
  await expect(map.getByRole('img', { name: /Last known contact report-7/ })).toBeVisible();
  expect(await page.content()).not.toContain('outside-cut');
  await map.getByRole('button', { name: /Foot-01, own unit/ }).press('Enter');
  await expect(map.locator('.offer')).toHaveCount(1);
  await expect(page.getByRole('heading', { name: 'Running tally' })).toBeVisible();
  const screenshot = testInfo.outputPath('mocked-wells-map.png');
  await map.screenshot({ path: screenshot });
  await testInfo.attach('mocked-wells-map', {
    path: screenshot,
    contentType: 'image/png',
  });
  await page.getByRole('button', { name: /hand the device to the Commonwealth player/ }).click();
  await expect(
    page.getByRole('heading', { name: /Pass the device to the Commonwealth player/ }),
  ).toBeVisible();
  expect(await page.content()).not.toContain('report-7');
});

test('fixture map reviews explicit offers, completes movement and clears seat facts', async ({
  page,
}) => {
  await page.addInitScript(() => {
    let count = 0;
    document.addEventListener('click', (event) => {
      if ((event.target as HTMLElement).closest('button'))
        document.body.dataset['playerActions'] = String(++count);
    });
  });
  const seen = await fakeHost(page, true);
  await startSession(page, true);
  await page.getByRole('button', { name: /I am the Axis player/ }).click();
  await expect(page.locator('mr-hex-map')).toBeVisible();
  await expect(page.getByText('Turn 1 of 3')).toBeVisible();
  await expect(page.locator('[data-hex-id]')).toHaveCount(3);
  await expect(
    page.locator('mr-hex-map').getByText('north-rifle-01', { exact: false }),
  ).toHaveCount(0);
  await page.getByRole('button', { name: /axis-own, own unit/ }).click();
  const offer = page.getByRole('button', { name: /c02-r04, 3\/2 or 4\/2 CP/ });
  await expect(offer).toBeVisible();
  await offer.click();
  await expect(page.getByRole('button', { name: 'Confirm choice' })).toBeDisabled();
  await page.getByRole('button', { name: 'Choose alternative 2' }).click();
  expect(seen.filter((s) => s.kind === 'actions')).toHaveLength(0);
  expect((await axe(page)).violations).toEqual([]);
  await page.getByRole('button', { name: 'Confirm choice' }).click();
  await expect(page.getByRole('button', { name: /axis-own, own unit, c02-r04/ })).toBeVisible();
  await expect(offer).toHaveCount(0);
  await expect(page.getByRole('status').filter({ hasText: 'Choice accepted.' })).toBeVisible();
  expect(seen.filter((s) => s.kind === 'actions')[0]).toMatchObject({
    publicActionRef: 'act.' + 'b'.repeat(64),
    openingRevision: 1,
  });
  await page.getByRole('button', { name: 'End my moves' }).click();
  await page.getByRole('button', { name: 'Confirm choice' }).click();
  await expect(page.getByRole('button', { name: 'End my moves' })).toHaveCount(0);
  expect(seen.filter((s) => s.kind === 'actions').map((s) => s.stage)).toEqual([
    'movement',
    'movement-segment-completion',
  ]);
  await expect(
    page.getByRole('heading', { name: /Pass the device to the Commonwealth player/ }),
  ).toBeVisible();
  await expect(page.locator('mr-hex-map, mr-scenario-panel, mr-seat-map')).toHaveCount(0);
  expect(await page.content()).not.toContain('axis-own');
  await page.getByRole('button', { name: /I am the Commonwealth player/ }).click();
  await expect(page.getByRole('button', { name: /commonwealth-own, own unit/ })).toBeVisible();
  expect(await page.content()).not.toContain('axis-own');
  await expect(page.getByRole('button', { name: 'Confirm choice' })).toHaveCount(0);
  await expect(page.locator('body')).toHaveAttribute('data-player-actions', '9');
  expect((await axe(page)).violations).toEqual([]);
});

test('handoff destroys open map review and offers without submitting', async ({ page }) => {
  const seen = await fakeHost(page, true);
  await startSession(page, true);
  await page.getByRole('button', { name: /I am the Axis player/ }).click();
  await page.getByRole('button', { name: /axis-own, own unit/ }).click();
  await page.getByRole('button', { name: /c02-r04, 3\/2 or 4\/2 CP/ }).click();
  await page.getByRole('button', { name: 'Choose alternative 1' }).click();
  await expect(page.getByRole('region', { name: 'Review choice' })).toBeVisible();
  await page.getByRole('button', { name: /hand the device to the Commonwealth player/ }).click();
  await expect(page.locator('mr-seat-map, mr-hex-map, mr-scenario-panel')).toHaveCount(0);
  for (const text of ['axis-own', 'Fixture cost', 'Review before submitting', AXIS_REF])
    expect(await page.content()).not.toContain(text);
  expect(seen.filter((s) => s.kind === 'actions')).toHaveLength(0);
  await page.getByRole('button', { name: /I am the Commonwealth player/ }).click();
  await expect(
    page.getByRole('heading', { name: /Pass the device to the Axis player/ }),
  ).toBeVisible();
  await expect(page.getByRole('region', { name: 'Review choice' })).toHaveCount(0);
  await expect(page.locator('.destination, .tooltip')).toHaveCount(0);
  expect(await page.content()).not.toContain('axis-own');
});

test('rejected map choice displays Host rejection and invalidates offers', async ({ page }) => {
  await fakeHost(page, true, true);
  await startSession(page, true);
  await page.getByRole('button', { name: /I am the Axis player/ }).click();
  await page.getByRole('button', { name: /axis-own, own unit/ }).click();
  await page.getByRole('button', { name: /c02-r04, 3\/2 or 4\/2 CP/ }).click();
  await page.getByRole('button', { name: 'Choose alternative 1' }).click();
  await page.getByRole('button', { name: 'Confirm choice' }).click();
  await expect(page.getByRole('status').filter({ hasText: /not built yet/ })).toBeVisible();
  await expect(page.getByText(/No decision is open for the Axis seat/)).toHaveCount(0);
  await expect(page.locator('.destination')).toHaveCount(0);
  await expect(page.getByRole('button', { name: 'End my moves' })).toHaveCount(0);
  await page.getByRole('button', { name: /hand the device to the Commonwealth player/ }).click();
  await expect(
    page.getByRole('heading', { name: /Pass the device to the Commonwealth player/ }),
  ).toBeVisible();
  await expect(page.locator('mr-seat-map, mr-hex-map, mr-scenario-panel')).toHaveCount(0);
  expect(await page.content()).not.toContain('not built yet');
});

test('two automatic choices and one phase review leave combat for the player', async ({ page }) => {
  const phases = [
    ['cycle-control', 'movement-and-combat.reserve-release', 'Finish'],
    ['truck-convoy-pass', 'truck-convoy-movement', 'pass'],
    ...['commonwealth-rail-movement', 'repair.towing', 'repair.maintenance', 'patrol'].map(
      (phase) => ['post-combat-pass', phase, 'finish-without-activity'],
    ),
    ['combat-selection', 'movement-and-combat.combat.position-determination', 'attack'],
  ];
  const campaignId = 'campaign-local-simulator';
  const submitted: string[] = [];
  await page.route('**/api/v2/campaigns/**', async (route) => {
    const body = route.request().postDataJSON();
    const path = new URL(route.request().url()).pathname;
    const revision = submitted.length + 1;
    const [stage, phase, option] = phases[submitted.length];
    const positionId = 'land.position.operation-1.first-player.' + phase;
    const envelope = { contractVersion: 2, campaignId, audience: 'axis' };
    const ref = 'act.' + revision.toString().repeat(64);
    if (path.endsWith('/openings/open')) {
      await route.fulfill({
        json: {
          ...envelope,
          open: [
            {
              openingStage: stage,
              actionStage: stage,
              actingElementIds: ['seat'],
              ruleNotImplemented: false,
            },
          ],
        },
      });
    } else if (path.endsWith('/observation')) {
      await route.fulfill({
        json: {
          ...envelope,
          observationRevision: 'a'.repeat(64),
          position: { positionId, gameTurn: 1, operationStage: 1, activeSide: 'axis' },
          worldAvailable: false,
          deadline: null,
          ownElements: [],
          visibleLocations: [],
          visibleEdges: [],
          apparentContacts: [],
        },
      });
    } else if (path.endsWith('/actions')) {
      expect(body.stage).toBe(stage);
      expect(body.openingRevision).toBe(revision);
      expect(body.publicActionRef).toBe(ref);
      submitted.push(stage);
      await route.fulfill({
        json: {
          contractVersion: 2,
          accepted: true,
          openingRevision: revision,
          publicActionRef: ref,
        },
      });
    } else {
      const multiple = stage === 'combat-selection';
      const choices = multiple
        ? { choices: ['attack', 'finish-without-attack'] }
        : stage === 'cycle-control'
          ? { choices: [option] }
          : { choice: option };
      await route.fulfill({
        json: {
          ...envelope,
          stage,
          actingElementId: 'seat',
          revision,
          visibleCutBase64: cut({ campaignId, positionId, ...choices }),
          publicActionRefs: multiple ? [ref, AXIS_REF] : [ref],
        },
      });
    }
  });
  await page.addInitScript(() => {
    let count = 0;
    document.addEventListener('click', (event) => {
      if ((event.target as HTMLElement).closest('button,input[type=radio]'))
        document.body.dataset['actions'] = String(++count);
    });
  });
  await startSession(page);
  await page.getByRole('button', { name: /I am the Axis player/ }).click();
  await expect(
    page.getByText(/Automatically completed: Cycle control, Truck convoy pass/),
  ).toBeVisible();
  expect(submitted).toEqual(['cycle-control', 'truck-convoy-pass']);
  await page.getByRole('button', { name: 'Review and end phase' }).click();
  await expect(page.getByRole('radio', { name: 'attack', exact: true })).toBeVisible();
  expect(submitted).toEqual(phases.slice(0, 6).map((row) => row[0]));
  await expect(page.locator('body')).toHaveAttribute('data-actions', '3');
  await expect(page.getByRole('button', { name: 'Submit choice' })).toBeDisabled();
});

test('sole Second reserve completion uses its advertised ref without a player click', async ({
  page,
}, testInfo) => {
  const campaignId = 'campaign-local-simulator';
  const envelope = { contractVersion: 2, campaignId, audience: 'axis' };
  const stage = 'second-reserve';
  const actingElementId = 'land.second-reserve';
  const positionId = 'land.position.operation-1.second-player.reserve-designation';
  const submissions: string[] = [];
  await page.route('**/api/v2/campaigns/**', async (route) => {
    const request = route.request();
    const path = new URL(request.url()).pathname;
    const body = request.postDataJSON();
    if (path.endsWith('/openings/open')) {
      await route.fulfill({
        json: {
          ...envelope,
          audience: body.credential.audience,
          open: submissions.length
            ? []
            : [
                {
                  openingStage: stage,
                  actionStage: stage,
                  actingElementIds: [actingElementId],
                  ruleNotImplemented: false,
                },
              ],
        },
      });
    } else if (path.endsWith('/observation')) {
      await route.fulfill({
        json: {
          ...envelope,
          observationRevision: (submissions.length ? 'b' : 'a').repeat(64),
          position: {
            positionId: submissions.length ? 'movement' : positionId,
            gameTurn: 1,
            operationStage: 1,
            activeSide: 'axis',
          },
          deadline: null,
          worldAvailable: false,
          ownElements: [],
          visibleLocations: [],
        },
      });
    } else if (path.endsWith('/actions')) {
      expect(body.stage).toBe(stage);
      expect(body.openingRevision).toBe(8);
      expect(body.credential.secret).toBe(AXIS_SECRET);
      submissions.push(body.publicActionRef);
      await route.fulfill({
        json: { contractVersion: 2, accepted: true, openingRevision: 8, publicActionRef: AXIS_REF },
      });
    } else {
      await route.fulfill({
        json: {
          ...envelope,
          stage,
          actingElementId,
          revision: 8,
          visibleCutBase64: cut({
            campaignId,
            side: 'Axis',
            positionId,
            choices: [{ kind: 'complete', elementId: null }],
          }),
          publicActionRefs: [AXIS_REF],
        },
      });
    }
  });
  await startSession(page);
  await page.getByRole('button', { name: /I am the Axis player/ }).click();
  await expect(page.getByText('Automatically completed: Second reserve.')).toBeVisible();
  await expect(page.getByText('Waiting for Axis: operation stage 1')).toBeVisible();
  await expect(page.locator('mr-opening-form')).toHaveCount(0);
  expect(submissions).toEqual([AXIS_REF]);
  await page.screenshot({ path: testInfo.outputPath('second-reserve.png'), fullPage: true });
});
