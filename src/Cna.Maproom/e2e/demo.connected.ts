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
  let empty = 0,
    accepted = 0;
  const stages = new Set<number>();
  const owners = new Set<string>();
  let turned = false;
  await page.getByRole('button', { name: /I am the .* player/ }).click();
  for (let step = 0; step < 150; step++) {
    const response = page.waitForResponse((r) => r.url().endsWith('/openings/open'));
    await page.getByRole('button', { name: 'Find my decisions' }).click();
    expect((await response).status()).toBe(200);
    await expect(page.locator('form.find')).toHaveAttribute('aria-busy', 'false');
    const forms = page.locator('mr-opening-form');
    if (!(await forms.count())) {
      expect(++empty, 'Both seats must not be empty before the checkpoint').toBeLessThan(2);
      await expect(page.getByRole('alert')).not.toContainText(/Host rejected|Unsupported v2/);
      await page.getByRole('button', { name: /Done: hand the device/ }).click();
      await expect(forms).toHaveCount(0);
      await page.getByRole('button', { name: /I am the .* player/ }).click();
      continue;
    }
    empty = 0;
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
      console.log('Open next-turn Reserve after', accepted, 'accepted UI submissions');
      // Hold the final open boundary on the masked demonstration video.
      await page.waitForTimeout(3000);
      return;
    }
    owners.add(await page.getByRole('heading', { name: /^(Axis|Commonwealth) seat$/ }).innerText());
    await opening.getByRole('radio').last().check();
    const action = page.waitForResponse((r) => r.url().endsWith('/actions'));
    await opening.getByRole('button', { name: 'Submit choice' }).click();
    expect((await action).status()).toBe(200);
    await expect(opening.getByRole('status').filter({ hasText: 'Choice accepted.' })).toBeVisible();
    accepted++;
    // A short presentation pause lets the recorded receipt remain readable.
    await page.waitForTimeout(350);
  }
  throw new Error('The synthetic checkpoint did not open within the bounded UI run.');
});
