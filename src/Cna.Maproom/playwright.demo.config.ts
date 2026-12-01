import { defineConfig, devices } from '@playwright/test';

const baseURL = process.env['MAPROOM_DEMO_BASE_URL'] ?? 'http://127.0.0.1:4300';
if (!/^http:\/\/127\.0\.0\.1:\d+$/.test(baseURL))
  throw new Error('The demo requires an IPv4 loopback Host.');

export default defineConfig({
  testDir: './e2e',
  testMatch: 'demo.connected.ts',
  timeout: 360_000,
  expect: { timeout: 15_000 },
  workers: 1,
  retries: 0,
  outputDir: './test-results/demo',
  reporter: 'list',
  use: {
    ...devices['Desktop Chrome'],
    baseURL,
    trace: 'off', // Owner credentials are present in request bodies.
    video: 'on',
  },
});
