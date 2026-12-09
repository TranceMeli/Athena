import { defineConfig, devices } from '@playwright/test'

// Erzeugt die Screenshots fuer docs/tests.md (npm run docs:screenshots). Braucht laufende API und Nuxt-Dev-Server.
const channel = process.env.E2E_BROWSER_CHANNEL

export default defineConfig({
  testDir: '.',
  timeout: 120_000,
  workers: 1,
  reporter: 'list',
  use: { baseURL: process.env.E2E_BASE_URL ?? 'http://localhost:3000', viewport: { width: 1280, height: 800 } },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'], viewport: { width: 1280, height: 800 }, ...(channel ? { channel } : {}) } }]
})
