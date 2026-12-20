import { defineConfig } from 'allure'

// The Allure report of ATHENA, built by `npm run test:report` (in web) together with the dashboard pages
// (scripts/test-dashboard.mjs). Results, report and history live in the repository root and are not committed.
// The history file gives the trend between runs.
export default defineConfig({
  name: 'ATHENA tests',
  output: '../allure-report',
  historyPath: '../allure-history.jsonl',
  appendHistory: true,
  plugins: {
    awesome: {
      options: {
        reportName: 'ATHENA tests',
        singleFile: false,
        reportLanguage: 'en',
        // Tests are grouped by their level first, then by suite
        groupBy: ['layer', 'suite']
      }
    }
  }
})
