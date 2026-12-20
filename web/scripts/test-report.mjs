// Runs every test with Allure results and builds one report plus the dashboard pages.
//   npm run test:report                   API, frontend and browser tests
//   npm run test:report -- --no-e2e       without the browser tests (they need the running environment)
//   npm run test:report -- --report-only  only rebuild the report from existing results
// The report goes to allure-report/, the raw data to allure-results/ (both in the repository root, not committed).
import { spawnSync } from 'node:child_process'
import { mkdirSync, mkdtempSync, rmSync } from 'node:fs'
import { tmpdir } from 'node:os'
import { join, resolve } from 'node:path'
import { addLayers } from './allure-layers.mjs'
import { convertTrx } from './trx-to-allure.mjs'

const web = resolve(import.meta.dirname, '..')
const root = resolve(web, '..')
const results = join(root, 'allure-results')
const report = join(root, 'allure-report')
const noE2e = process.argv.includes('--no-e2e')
const reportOnly = process.argv.includes('--report-only')

if (!reportOnly) {
  rmSync(results, { recursive: true, force: true })
  mkdirSync(results, { recursive: true })
}

const tmp = mkdtempSync(join(tmpdir(), 'athena-report-'))

function run(title, command, cwd, env = {}) {
  console.log(`\n=== ${title} ===`)
  const r = spawnSync(command, { cwd, stdio: 'inherit', shell: true, env: { ...process.env, ...env } })
  return { title, ok: r.status === 0 }
}

const runs = []
if (!reportOnly) {
  // --artifacts-path builds into a folder of its own, so a running API (which locks its files) does not get in the way
  const artifacts = join(tmpdir(), 'athena-test-artifacts')
  const trx = join(tmp, 'trx')
  runs.push(run('API (xUnit)', `dotnet test api/Athena.sln --artifacts-path "${artifacts}" --logger trx --results-directory "${trx}"`, root))
  try { console.log(`API: ${convertTrx(trx, results)} tests read from the TRX files`) } catch { console.log('API: no TRX files found') }
  runs.push(run('Frontend (Vitest)', 'npx vitest run --coverage', web, { ALLURE_RESULTS_DIR: results }))
  if (!noE2e) {
    runs.push(run('Browser (Playwright)', 'npx playwright test', web, { ALLURE_RESULTS_DIR: results }))
  }
}

// The report is built even when a run failed: that is when it is needed most
console.log('\n=== Allure report ===')
addLayers(results)
const built = spawnSync(`npx allure generate "${results}" --config allurerc.mjs --clean`, { cwd: web, stdio: 'inherit', shell: true })
rmSync(tmp, { recursive: true, force: true })
const dashboard = built.status === 0 ? spawnSync('node scripts/test-dashboard.mjs', { cwd: web, stdio: 'inherit', shell: true }) : { status: 1 }

console.log('\nResult:')
for (const r of runs) console.log(`  ${r.ok ? 'ok    ' : 'FAILED'} ${r.title}`)
if (built.status === 0) console.log(`\nReport:    ${join(report, 'index.html')}\nDashboard: ${join(report, 'athena-dashboard.html')}\nShow it:   npm run test:open`)
process.exit(runs.every((r) => r.ok) && built.status === 0 && dashboard.status === 0 ? 0 : 1)
