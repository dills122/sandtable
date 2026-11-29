import { expect, test } from '@playwright/test';
import AxeBuilder from '@axe-core/playwright';

test('hex lab supports keyboard selection, offered destinations and accessible map controls', async ({
  page,
}) => {
  await page.goto('/hex-lab');
  await expect(page.locator('polygon.hex')).toHaveCount(180);
  await expect(page.locator('.marker')).toHaveCount(3);
  const first = page.getByRole('button', { name: /^north-rifle-01,/ });
  await first.focus();
  await page.keyboard.press('Enter');
  await expect(page.locator('.destination')).toHaveCount(2);
  const board = page.getByRole('region', { name: 'Hex map board' });
  await board.focus();
  await page.keyboard.press('ArrowDown');
  await page.keyboard.press('Enter');
  await expect(page.getByText('Demo destination chosen: c02-r04')).toBeVisible();
  await expect(page.locator('body')).not.toContainText('south-rifle');
  expect(
    (await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag21aa']).analyze())
      .violations,
  ).toEqual([]);
});

test('7,000-cell canvas benchmark measures zoom and pan interaction frames', async ({ page }) => {
  await page.goto('/hex-lab');
  const before = await page
    .locator('mr-hex-map')
    .evaluate((node) => node.querySelectorAll('*').length);
  const start = Date.now();
  await page.getByRole('button', { name: 'Show 7,000 hexes' }).click();
  const canvas = page.locator('mr-hex-map canvas');
  await expect(canvas).toBeVisible();
  const mountMs = Date.now() - start;
  await expect(page.locator('polygon.hex')).toHaveCount(0);
  const result = await page.locator('mr-hex-map').evaluate(async (node) => {
    const raf = () => new Promise<number>((resolve) => requestAnimationFrame(resolve));
    const timings: number[] = [];
    const frames: number[] = [];
    for (let i = 0; i < 20; i++) {
      const button = node.querySelector<HTMLButtonElement>(
        `[aria-label="Zoom ${i % 2 ? 'out' : 'in'}"]`,
      )!;
      const start = performance.now();
      button.click();
      const a = await raf();
      const b = await raf();
      timings.push(b - start);
      frames.push(b - a);
    }
    const p95 = (samples: number[]) =>
      [...samples].sort((a, b) => a - b)[Math.ceil(samples.length * 0.95) - 1];
    return {
      nodes: node.querySelectorAll('*').length,
      zoomPaintP95Ms: p95(timings),
      frameP95Ms: p95(frames),
    };
  });
  await page.getByRole('button', { name: 'Zoom in' }).click();
  const board = page.getByRole('region', { name: 'Hex map board' });
  const bounds = (await board.boundingBox())!;
  const panStart = Date.now();
  await page.mouse.move(bounds.x + bounds.width * 0.4, bounds.y + bounds.height * 0.4);
  await page.mouse.down();
  await page.mouse.move(bounds.x + bounds.width * 0.5, bounds.y + bounds.height * 0.5, {
    steps: 10,
  });
  await page.mouse.up();
  const panMs = Date.now() - panStart;
  await expect(page.locator('.scene')).not.toHaveAttribute('style', /translate\(-12.5%, -12.5%\)/);
  await page.getByRole('button', { name: /^Lab-01,/ }).click();
  await page.locator('.destination').click();
  await expect(page.getByText('Demo destination chosen: lab-3531')).toBeVisible();
  expect(result.nodes).toBeLessThan(100);
  console.log(JSON.stringify({ svgNodes: before, mountMs, panMs, ...result }));
});
