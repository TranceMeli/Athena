import { defineConfig, devices } from '@playwright/test'

// Erwartet eine laufende Umgebung (npm run dev oder docker compose). Standard: Nuxt-Entwicklungsserver.
const baseURL = process.env.E2E_BASE_URL ?? 'http://localhost:3000'

// Lokal ohne Browser-Download testen: E2E_BROWSER_CHANNEL=msedge (oder chrome) nutzt den installierten Browser.
const channel = process.env.E2E_BROWSER_CHANNEL

export default defineConfig({
  testDir: './e2e',
  timeout: 30_000,
  retries: process.env.CI ? 1 : 0,
  // Die Tests legen Konten an und lesen Mails aus einem gemeinsamen Ordner: nacheinander ausfuehren.
  workers: 1,
  reporter: process.env.CI ? [['github'], ['html', { open: 'never' }]] : 'list',
  use: {
    baseURL,
    trace: 'on-first-retry'
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'], ...(channel ? { channel } : {}) } }]
})
