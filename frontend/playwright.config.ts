import { defineConfig, devices } from '@playwright/test'

const productionUrl = process.env.DIYPLANNER_E2E_URL

export default defineConfig({
  testDir: './e2e',
  fullyParallel: true,
  workers: 2,
  timeout: productionUrl ? 90_000 : 30_000,
  expect: { timeout: productionUrl ? 10_000 : 5_000 },
  use: {
    baseURL: productionUrl ?? 'https://localhost:5173',
    // The disposable browser uses the generated localhost certificate.
    ignoreHTTPSErrors: true,
    trace: 'retain-on-failure',
  },
  projects: [
    { name: 'desktop', use: { ...devices['Desktop Chrome'], viewport: { width: 1440, height: 960 } } },
    { name: 'mobile', use: { ...devices['Pixel 7'] } },
  ],
})
