// Reads everything the test dashboard needs and computes the figures the pages share.
// Inputs: allure-results/ and allure-history.jsonl in the repository root, web/coverage/coverage-summary.json,
//         npm audit and dotnet list package --vulnerable
import { spawnSync } from 'node:child_process'
import { existsSync, readdirSync, readFileSync } from 'node:fs'
import { join, resolve } from 'node:path'

export const frontend = resolve(import.meta.dirname, '..', '..')
export const root = resolve(frontend, '..')
// DASHBOARD_DATA: another folder with allure-results/ and allure-history.jsonl (for a preview), default: the repository root
const dataDir = process.env.DASHBOARD_DATA ? resolve(process.env.DASHBOARD_DATA) : root
const resultsDir = join(dataDir, 'allure-results')
const historyFile = join(dataDir, 'allure-history.jsonl')
const coverageFile = join(frontend, 'coverage', 'coverage-summary.json')

export const SUITES = [
  { key: 'xUnit.net', name: 'API (xUnit)', short: 'API' },
  { key: 'vitest', name: 'Frontend (Vitest)', short: 'Frontend' },
  { key: 'playwright', name: 'Browser (Playwright)', short: 'Browser' }
]
export const LAYERS = [
  { key: 'e2e', name: 'End-to-end' },
  { key: 'integration', name: 'API integration' },
  { key: 'unit', name: 'Unit' },
  { key: 'architecture', name: 'Architecture rules' }
]

export const label = (t, name) => t.labels?.find((l) => l.name === name)?.value
export const duration = (t) => Math.max(0, (t.stop ?? t.start ?? 0) - (t.start ?? 0))
export const isOk = (t) => t.status === 'passed'
export const isFailed = (t) => t.status === 'failed' || t.status === 'broken'

// First start to last stop of a group of tests (some of them run side by side)
const span = (list) => (list.length ? Math.max(...list.map((t) => t.stop ?? 0)) - Math.min(...list.map((t) => t.start ?? 0)) : 0)

// A readable group (file or describe block) of a test: the adapters keep it in different labels
export const group = (t) => {
  const fw = label(t, 'framework')
  if (fw === 'playwright') return label(t, 'subSuite') ?? label(t, 'suite') ?? ''
  // xUnit: the test class (subSuite) is the readable group, the namespace is not
  if (fw === 'xUnit.net') return label(t, 'subSuite') ?? label(t, 'testClass')?.split('.').pop() ?? ''
  return label(t, 'suite') ?? label(t, 'parentSuite') ?? ''
}
export const suiteOf = (t) => SUITES.find((s) => s.key === label(t, 'framework'))

// ---------- Results of this run ----------
const attempts = existsSync(resultsDir)
  ? readdirSync(resultsDir).filter((f) => f.endsWith('-result.json')).map((f) => JSON.parse(readFileSync(join(resultsDir, f), 'utf8')))
  : []

// A retried test (only Playwright retries, once in CI) has one result per attempt: only the last attempt counts, and a
// test that failed first and then passed is marked as flaky instead of being counted twice. Other frameworks are left
// alone, because two different tests there can share a name.
function lastAttempts(list) {
  const byTest = new Map()
  for (const t of list) {
    const key = label(t, 'framework') === 'playwright' ? `pw:${t.historyId ?? t.fullName ?? t.name}` : t.uuid
    byTest.set(key, [...(byTest.get(key) ?? []), t])
  }
  return [...byTest.values()].map((tries) => {
    tries.sort((x, y) => (x.stop ?? x.start ?? 0) - (y.stop ?? y.start ?? 0))
    const last = tries.at(-1)
    return { ...last, retries: tries.length - 1, flaky: isOk(last) && tries.some(isFailed) }
  })
}
export const results = lastAttempts(attempts)
export const flaky = results.filter((t) => t.flaky)
if (results.length === 0) {
  console.error('No results in allure-results/. Run npm run test:report (in web) first.')
  process.exit(1)
}

export const total = results.length
export const failures = results.filter(isFailed)
export const rate = (results.filter(isOk).length / total) * 100

export const perSuite = SUITES.map((s) => {
  const list = results.filter((t) => label(t, 'framework') === s.key)
  return { ...s, count: list.length, ok: list.filter(isOk).length, seconds: span(list) / 1000 }
})
export const totalSeconds = perSuite.reduce((sum, s) => sum + s.seconds, 0)

export const perLayer = LAYERS.map((l) => {
  const list = results.filter((t) => label(t, 'layer') === l.key)
  return { ...l, count: list.length, ok: list.filter(isOk).length }
})

export const slowest = [...results].sort((a, b) => duration(b) - duration(a)).slice(0, 8).map((t) => ({
  name: t.name, group: group(t), suite: suiteOf(t)?.name ?? '', seconds: duration(t) / 1000
}))

export const accessibility = results.filter((t) => /accessib|axe/i.test(`${group(t)} ${t.fullName ?? ''} ${t.name}`))

// ---------- Earlier runs ----------
function runOf(testResults, time) {
  const list = Object.values(testResults)
  const secs = (s) => span(list.filter((t) => label(t, 'framework') === s.key)) / 1000
  return {
    time,
    ids: new Set(Object.keys(testResults)),
    total: list.length,
    ok: list.filter(isOk).length,
    failed: list.filter(isFailed).length,
    other: list.filter((t) => !isOk(t) && !isFailed(t)).length,
    perSuite: SUITES.map((s) => ({ ...s, seconds: secs(s) })),
    seconds: SUITES.reduce((sum, s) => sum + secs(s), 0)
  }
}
const history = existsSync(historyFile)
  ? readFileSync(historyFile, 'utf8').split('\n').filter(Boolean).map((l) => JSON.parse(l))
  : []
export const allRuns = history.map((h) => runOf(h.testResults ?? {}, h.timestamp))
export const trend = allRuns.slice(-15)

// ---------- Coverage (frontend only) ----------
function readCoverage() {
  if (!existsSync(coverageFile)) return { coverage: null, coverageFiles: [] }
  const raw = JSON.parse(readFileSync(coverageFile, 'utf8'))
  const z = raw.total
  const prefix = (frontend + '/').replace(/\\/g, '/')
  const pct = (m) => (typeof m.pct === 'number' ? m.pct : null)
  return {
    coverage: { statements: z.statements.pct, branches: z.branches.pct, functions: z.functions.pct, lines: z.lines.pct, sums: z },
    coverageFiles: Object.entries(raw)
      .filter(([path]) => path !== 'total')
      .map(([path, m]) => ({
        file: path.replace(/\\/g, '/').replace(prefix, ''),
        statements: pct(m.statements), branches: pct(m.branches), functions: pct(m.functions), lines: pct(m.lines),
        open: m.statements.total - m.statements.covered,
        all: m.statements.total,
        m
      }))
  }
}
export const { coverage, coverageFiles } = readCoverage()

// ---------- Security scans (production dependencies, no network needed beyond the registries) ----------
function npmScan() {
  const r = spawnSync('npm audit --omit=dev --json', { cwd: frontend, encoding: 'utf8', shell: true })
  try {
    const m = JSON.parse(r.stdout).metadata.vulnerabilities
    return { total: m.total, severe: m.critical + m.high }
  } catch {
    return null
  }
}
function nugetScan() {
  let total = 0
  let severe = 0
  try {
    const r = spawnSync('dotnet', ['list', join(root, 'api', 'Athena.sln'), 'package', '--vulnerable', '--include-transitive', '--format', 'json'],
      { cwd: root, encoding: 'utf8', maxBuffer: 64 * 1024 * 1024 })
    const out = JSON.parse(r.stdout)
    const seen = new Set()
    for (const project of out.projects ?? []) {
      for (const f of project.frameworks ?? []) {
        for (const pk of [...(f.topLevelPackages ?? []), ...(f.transitivePackages ?? [])]) {
          for (const v of pk.vulnerabilities ?? []) {
            const key = `${pk.id}@${pk.resolvedVersion}:${v.advisoryurl}`
            if (seen.has(key)) continue
            seen.add(key)
            total++
            if (/high|critical/i.test(v.severity)) severe++
          }
        }
      }
    }
    return { total, severe }
  } catch {
    return null
  }
}
export const npmAudit = npmScan()
export const nugetAudit = nugetScan()

// ---------- Metadata ----------
const git = (...args) => spawnSync('git', args, { cwd: root, encoding: 'utf8' }).stdout.trim()
export const branch = process.env.GITHUB_HEAD_REF || process.env.GITHUB_REF_NAME || git('rev-parse', '--abbrev-ref', 'HEAD')
export const commit = git('rev-parse', '--short', 'HEAD')
export const runUrl = process.env.GITHUB_RUN_ID
  ? `${process.env.GITHUB_SERVER_URL}/${process.env.GITHUB_REPOSITORY}/actions/runs/${process.env.GITHUB_RUN_ID}`
  : null
export const generated = new Date()
