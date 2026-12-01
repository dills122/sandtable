import { expect, test } from '@playwright/test';
import { readFile } from 'node:fs/promises';

test('synthetic hot-seat completes Turn 1 and leaves next Reserve open', async ({ page }) => {
  const path = process.env['MAPROOM_DEMO_CREDENTIAL_FILE'];
  if (!path) throw new Error('Set MAPROOM_DEMO_CREDENTIAL_FILE to fresh launcher credentials.');
  // Credentials stay in memory and never appear in a test title, trace, or video.
  const seats: { audience: string }[] = (await readFile(path, 'utf8'))
    .trim()
    .split('\n')
    .map((line) => JSON.parse(line));
  expect(seats.map((seat) => seat.audience).sort()).toEqual(['axis', 'commonwealth']);
  await page.goto('/hot-seat');
  const mask = await page.addStyleTag({
    content:
      'html::after { content: "Maproom · preparing private local session"; position:fixed; inset:0; background:#161d23; color:white; display:grid; place-items:center; font:24px system-ui; z-index:2147483647; pointer-events:none; } textarea,input { -webkit-text-security:disc !important; }',
  });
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
  await expect(page.getByRole('heading', { name: /Pass the device/ })).toBeVisible();
  await mask.evaluate((element) => element.parentNode?.removeChild(element));
  let accepted = 0;
  let playerActions = 1; // Start session, excluding credential entry.
  const stages = new Set<number>();
  const owners = new Set<string>();
  let turned = false;
  const handoff = page.getByRole('button', { name: /I am the .* player/ });
  const forms = page.locator('mr-opening-form');
  for (let step = 0; step < 150; step++) {
    await expect(handoff.or(forms.first()).first()).toBeVisible();
    if (await handoff.isVisible()) {
      await handoff.click();
      playerActions++;
      continue;
    }
    const opening = forms.last();
    const text = await opening.innerText();
    const stage = /land\.position\.operation-(\d)/.exec(text);
    if (stage) stages.add(Number(stage[1]));
    if (stages.has(3) && text.includes('operation-1.initiative-declaration')) turned = true;
    if (turned && text.includes('operation-1.first-player.reserve-designation')) {
      expect([...stages].sort()).toEqual([1, 2, 3]);
      expect([...owners].sort()).toEqual(['Axis seat', 'Commonwealth seat']);
      expect(accepted).toBeGreaterThan(0);
      await expect(page.getByTestId('state-turn')).toHaveText('2');
      await expect(opening.getByRole('radio').first()).toBeVisible();
      console.log(
        'Open next-turn Reserve after',
        playerActions,
        'player actions and',
        accepted,
        'accepted UI submissions',
      );
      // Hold the final open boundary on the masked demonstration video.
      await page.waitForTimeout(3000);
      return;
    }
    owners.add(await page.getByRole('heading', { name: /^(Axis|Commonwealth) seat$/ }).innerText());
    await opening.getByRole('radio').last().check();
    const action = page.waitForResponse((r) => r.url().endsWith('/actions'));
    await opening.getByRole('button', { name: 'Submit choice' }).click();
    expect((await action).status()).toBe(200);
    // Acceptance can replace the form or mask it for hand-off. Wait for the successor discovery.
    await expect(
      handoff.or(page.getByRole('status').filter({ hasText: 'Choice accepted.' })).first(),
    ).toBeVisible();
    await expect(page.locator('.decision-list[aria-busy="true"]')).toHaveCount(0);
    playerActions += 2; // Select and submit.
    accepted++;
    // A short presentation pause lets the recorded receipt remain readable.
    await page.waitForTimeout(350);
  }
  throw new Error('The synthetic checkpoint did not open within the bounded UI run.');
});
