import { defineConfig, devices } from '@playwright/test';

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
    baseURL: 'http://127.0.0.1:4300',
    trace: 'off', // Owner credentials are present in request bodies.
    video: 'on',
  },
});
