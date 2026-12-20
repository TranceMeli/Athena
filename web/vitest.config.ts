import { defineConfig } from 'vitest/config'

// Allure results only on request: npm run test:report sets ALLURE_RESULTS_DIR
const allureDir = process.env.ALLURE_RESULTS_DIR

export default defineConfig({
  test: {
    environment: 'happy-dom',
    include: ['tests/**/*.test.ts'],
    setupFiles: allureDir ? ['allure-vitest/setup'] : [],
    reporters: allureDir ? ['default', ['allure-vitest/reporter', { resultsDir: allureDir }]] : ['default'],
    coverage: {
      provider: 'v8',
      // The logic under test lives in app/utils; pages and components are covered by the browser tests
      include: ['app/utils/**/*.ts'],
      reporter: ['text-summary', 'json-summary']
    }
  }
})
