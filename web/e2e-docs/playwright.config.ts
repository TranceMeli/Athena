import { defineConfig, devices } from '@playwright/test'

// Generates the screenshots for docs/tests.md (npm run docs:screenshots). Needs a running API and Nuxt dev server.
const channel = process.env.E2E_BROWSER_CHANNEL

export default defineConfig({
  testDir: '.',
  timeout: 120_000,
  workers: 1,
  reporter: 'list',
  use: { baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:3000', viewport: { width: 1280, height: 800 } },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'], viewport: { width: 1280, height: 800 }, ...(channel ? { channel } : {}) } }]
})
