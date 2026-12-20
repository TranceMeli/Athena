// Builds the test dashboard from the Allure results: four self-contained HTML pages without external files.
//   npm run test:dashboard   (in web; also called by npm run test:report)
// Output in allure-report/ in the repository root: athena-dashboard.html, -tests.html, -coverage.html, -runs.html
//   data:   scripts/dashboard/data.mjs      reads the inputs and computes the figures
//   frame:  scripts/dashboard/layout.mjs    header, navigation, styles
//   pages:  scripts/dashboard/pages/*.mjs   one page each
import { mkdirSync, writeFileSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { root } from './dashboard/data.mjs'
import { PAGES } from './dashboard/layout.mjs'
import { coveragePage } from './dashboard/pages/coverage.mjs'
import { dashboardPage } from './dashboard/pages/dashboard.mjs'
import { runsPage } from './dashboard/pages/runs.mjs'
import { testsPage } from './dashboard/pages/tests.mjs'

// DASHBOARD_OUT: another output folder (for example a published site), relative to the repository root
const outDir = resolve(root, process.env.DASHBOARD_OUT || 'allure-report')
mkdirSync(outDir, { recursive: true })

const pages = { dashboard: dashboardPage, tests: testsPage, coverage: coveragePage, runs: runsPage }
for (const p of PAGES) {
  writeFileSync(join(outDir, p.file), pages[p.key]())
  console.log(`Dashboard: ${join(outDir, p.file)}`)
}
