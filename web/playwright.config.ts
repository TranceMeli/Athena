import { defineConfig, devices } from '@playwright/test'

// Expects a running environment (npm run dev or docker compose). Default: the Nuxt development server.
const baseURL = process.env.E2E_BASE_URL ?? 'http://localhost:3100'

// Test locally without a browser download: E2E_BROWSER_CHANNEL=msedge (or chrome) uses the installed browser.
const channel = process.env.E2E_BROWSER_CHANNEL

export default defineConfig({
  testDir: './e2e',
  timeout: 30_000,
  retries: process.env.CI ? 1 : 0,
  // The tests create accounts and read mails from a shared folder: run them one after another.
  workers: 1,
  reporter: [
    ...(process.env.CI ? [['github'], ['html', { open: 'never' }]] : [['list']]),
    // Allure results only on request (npm run test:report sets ALLURE_RESULTS_DIR)
    ...(process.env.ALLURE_RESULTS_DIR ? [['allure-playwright', { resultsDir: process.env.ALLURE_RESULTS_DIR }]] : [])
  ] as import('@playwright/test').ReporterDescription[],
  use: {
    baseURL,
    trace: 'on-first-retry'
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'], ...(channel ? { channel } : {}) } }]
})
