import { expect, test } from '@playwright/test';
import { readFile } from 'node:fs/promises';
import { pathToFileURL } from 'node:url';

const wells = process.env['MAPROOM_DEMO_WELLS'] === '1';
const route = wells
  ? 'Wells v2 accepts Turn 1 choices from both seats'
  : 'synthetic hot-seat completes Turn 1 and leaves next Reserve open';

test(route, async ({ page }) => {
  page.setDefaultTimeout(15000);
  const path = process.env['MAPROOM_DEMO_CREDENTIAL_FILE'];
  if (!path) throw new Error('Set MAPROOM_DEMO_CREDENTIAL_FILE to fresh launcher credentials.');
  // Credentials stay in memory and never appear in a test title, trace, or video.
  const seats: { audience: string }[] = (await readFile(path, 'utf8'))
    .trim()
    .split('\n')
    .map((line) => JSON.parse(line));
  expect(seats.map((seat) => seat.audience).sort()).toEqual(['axis', 'commonwealth']);
  let externalRequests = 0;
  const embeddedOrigin = process.env['MAPROOM_DEMO_BASE_URL'];
  if (embeddedOrigin) {
    await page.route(/^https?:/, async (route) => {
      if (new URL(route.request().url()).origin === embeddedOrigin) await route.continue();
      else {
        externalRequests++;
        await route.abort();
      }
    });
  }
  let accepted = 0;
  let rejected = 0;
  page.on('response', (response) => {
    if (response.url().endsWith('/actions')) {
      if (response.status() === 200) accepted++;
      else rejected++;
    }
  });
  const launchFile = process.env['MAPROOM_DEMO_LAUNCH_FILE'];
  await page.goto(launchFile ? pathToFileURL(launchFile).href : '/hot-seat', {
    waitUntil: 'commit',
  });
  if (launchFile) {
    await expect(page.getByRole('heading', { name: /Pass the device/ })).toBeVisible();
    expect(new URL(page.url()).hash.length).toBe(0);
    // A refreshed tab must still support the original local file picker.
    if (process.env['MAPROOM_DEMO_RESUME'] === '1') await page.reload();
  }
  const mask = await page.addStyleTag({
    content:
      'html::after { content: "Maproom · preparing private local session"; position:fixed; inset:0; background:#161d23; color:white; display:grid; place-items:center; font:24px system-ui; z-index:2147483647; pointer-events:none; } textarea,input { -webkit-text-security:disc !important; }',
  });
  if (process.env['MAPROOM_DEMO_BASE_URL']) {
    if (!launchFile || process.env['MAPROOM_DEMO_RESUME'] === '1')
      await page.getByLabel('Open local seat file').setInputFiles(path);
  } else {
    for (const seat of seats) {
      // Browser-local assignment keeps credentials out of Playwright fill failure messages.
      await page
        .getByLabel(
          seat.audience === 'axis'
            ? 'Axis seat credential (JSON)'
            : 'Commonwealth seat credential (JSON)',
        )
        .evaluate((element: HTMLTextAreaElement, value: string) => {
          element.value = value;
        }, JSON.stringify(seat));
    }
    await page.getByRole('button', { name: 'Start session' }).click();
  }
  await expect(page.getByRole('heading', { name: /Pass the device/ })).toBeVisible();
  await mask.evaluate((element) => element.parentNode?.removeChild(element));
  if (process.env['MAPROOM_DEMO_RESUME'] === '1') {
    await page.getByRole('button', { name: /I am the .* player/ }).click();
    await expect(page.getByTestId('state-turn')).toHaveText('2');
    await expect(page.locator('.state-summary')).toContainText(
      'operation-1.first-player.reserve-designation',
    );
    await expect(page.locator('mr-opening-form').last().getByRole('radio').first()).toBeVisible();
    expect(externalRequests).toBe(0);
    expect(accepted).toBe(0);
    expect(rejected).toBe(0);
    return;
  }
  let decisions = 0;
  let reviews = 0;
  let reveals = 0;
  const first = process.env['MAPROOM_DEMO_CHOICE'] === 'first';
  const stages = new Set<number>();
  const owners = new Set<string>();
  const handoff = page.getByRole('button', { name: /I am the .* player/ });
  const ready = page.locator('.decision-list[aria-busy="false"]');
  const forms = ready.locator('mr-opening-form');
  const review = ready.getByRole('button', { name: 'Review and end phase' });
  for (let step = 0; step < 150; step++) {
    await expect(handoff.or(review).or(forms.first()).first()).toBeVisible();
    expect(rejected).toBe(0);
    if (await handoff.isVisible()) {
      const departing = page.getByRole('button', { name: await handoff.innerText(), exact: true });
      await departing.click();
      await expect(departing).toHaveCount(0);
      reveals++;
      continue;
    }
    const position = await page
      .locator('.state-summary dt')
      .filter({ hasText: /^Position ID$/ })
      .evaluate((term) => term.nextElementSibling?.textContent?.trim() ?? '');
    const stage = /land\.position\.operation-(\d)/.exec(position);
    if (stage) stages.add(Number(stage[1]));
    if (
      (await page.getByTestId('state-turn').innerText()) === '2' &&
      position.endsWith('operation-1.first-player.reserve-designation')
    ) {
      expect([...stages].sort()).toEqual([1, 2, 3]);
      expect([...owners].sort()).toEqual(['Axis seat', 'Commonwealth seat']);
      expect(externalRequests).toBe(0);
      expect(accepted).toBe(first ? 68 : 60);
      expect(reviews).toBe(6);
      await expect(forms.last().getByRole('radio').first()).toBeVisible();
      console.log(
        JSON.stringify({
          policy: first ? 'first' : 'last',
          accepted,
          manualDecisions: decisions,
          phaseReviews: reviews,
          automaticOutsideBatches: accepted - decisions - 4 * reviews,
          seatChanges: reveals - 1,
          manualFinds: 0,
          playerClicksIncludingSetup: 1 + reveals + 2 * decisions + reviews,
        }),
      );
      await page.waitForTimeout(3000);
      return;
    }
    owners.add(await page.getByRole('heading', { name: /^(Axis|Commonwealth) seat$/ }).innerText());
    if (wells) {
      await expect(page.getByTestId('state-turn')).toHaveText('1');
      await expect(page.locator('.state-summary dd div')).toHaveCount(14);
    }
    const action = page.waitForResponse((r) => r.url().endsWith('/actions'));
    if (await review.isVisible()) {
      await review.click();
      reviews++;
    } else {
      const opening = forms.last();
      const radios = opening.getByRole('radio');
      await (first ? radios.first() : radios.last()).check();
      await opening.getByRole('button', { name: 'Submit choice' }).click();
      decisions++;
    }
    expect((await action).status()).toBe(200);
    await expect(
      handoff.or(page.getByRole('status').filter({ hasText: 'Choice accepted.' })).first(),
    ).toBeVisible();
    await expect(page.locator('.decision-list[aria-busy="true"]')).toHaveCount(0);
    if (wells && owners.size === 2) {
      expect([...owners].sort()).toEqual(['Axis seat', 'Commonwealth seat']);
      expect(externalRequests).toBe(0);
      expect(rejected).toBe(0);
      console.log(
        JSON.stringify({ accepted, manualDecisions: decisions, seatChanges: reveals - 1 }),
      );
      return;
    }
  }
  throw new Error('The synthetic checkpoint did not open within the bounded UI run.');
});
