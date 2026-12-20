// Turns the .trx files of `dotnet test` into Allure result files. This replaces an xUnit adapter: it needs no
// package in the test projects and works the same for every test runner that can write TRX.
import { mkdirSync, readdirSync, readFileSync, writeFileSync } from 'node:fs'
import { createHash, randomUUID } from 'node:crypto'
import { basename, join, resolve } from 'node:path'
import { pathToFileURL } from 'node:url'

const unescapeXml = (s = '') => s.replace(/&lt;/g, '<').replace(/&gt;/g, '>').replace(/&quot;/g, '"').replace(/&apos;/g, "'").replace(/&amp;/g, '&')
const attr = (tag, name) => unescapeXml(tag.match(new RegExp(`\\b${name}="([^"]*)"`))?.[1])

function seconds(duration) {
  const [h, m, s] = duration.split(':').map(Number)
  return h * 3600 + m * 60 + s
}

/**
 * Reads every *.trx in trxDir and writes one Allure result per test into resultsDir. Returns the number of tests;
 * onFailed (optional) is called with every failed test.
 */
export function convertTrx(trxDir, resultsDir, onFailed) {
  let count = 0
  for (const file of readdirSync(trxDir).filter((f) => f.endsWith('.trx'))) {
    const xml = readFileSync(join(trxDir, file), 'utf8')
    const defs = new Map()
    for (const m of xml.matchAll(/<UnitTest\b[^>]*\bid="([^"]+)"[\s\S]*?<TestMethod\b([^>]*)\/?>/g)) {
      defs.set(m[1], { codeBase: attr(m[2], 'codeBase'), className: attr(m[2], 'className') })
    }
    for (const m of xml.matchAll(/<UnitTestResult\b([^>]*?)(?:\/>|>([\s\S]*?)<\/UnitTestResult>)/g)) {
      const head = m[1]
      const def = defs.get(attr(head, 'testId'))
      if (!def) continue
      const project = basename(def.codeBase ?? '').replace(/\.dll$/, '')
      const className = def.className
      // xUnit writes the full name (namespace.Class.Method(args)); the class is shown separately, so keep the method
      const testName = attr(head, 'testName')
      const method = testName.startsWith(`${className}.`) ? testName.slice(className.length + 1) : testName
      const name = method.replace(/^([^(]*)/, (m) => m.replace(/_/g, ' '))
      const start = Date.parse(attr(head, 'startTime'))
      const stop = start + Math.round(seconds(attr(head, 'duration')) * 1000)
      const outcome = attr(head, 'outcome')
      const status = outcome === 'Passed' ? 'passed' : outcome === 'Failed' ? 'failed' : 'skipped'
      const message = unescapeXml(m[2]?.match(/<Message>([\s\S]*?)<\/Message>/)?.[1])
      const trace = unescapeXml(m[2]?.match(/<StackTrace>([\s\S]*?)<\/StackTrace>/)?.[1])
      const fullName = testName
      const result = {
        uuid: randomUUID(),
        historyId: createHash('md5').update(`${project}:${fullName}`).digest('hex'),
        name,
        fullName,
        status,
        stage: 'finished',
        start,
        stop,
        ...(status === 'passed' ? {} : { statusDetails: { message, trace } }),
        labels: [
          { name: 'framework', value: 'xUnit.net' },
          { name: 'language', value: 'csharp' },
          { name: 'parentSuite', value: project },
          { name: 'testClass', value: className },
          { name: 'subSuite', value: className.split('.').pop() }
        ]
      }
      writeFileSync(join(resultsDir, `${result.uuid}-result.json`), JSON.stringify(result))
      if (status === 'failed') onFailed?.({ className, name, message, trace })
      count++
    }
  }
  return count
}

// Command line (used in CI): node scripts/trx-to-allure.mjs <trx folder> <allure-results folder>
// In GitHub Actions every failed test also becomes an error annotation on the run.
if (process.argv[1] && import.meta.url === pathToFileURL(resolve(process.argv[1])).href) {
  const [trxDir, resultsDir] = process.argv.slice(2)
  mkdirSync(resultsDir, { recursive: true })
  const escape = (v) => String(v ?? '').replace(/%/g, '%25').replace(/\r/g, '%0D').replace(/\n/g, '%0A')
  let failed = 0
  const count = convertTrx(trxDir, resultsDir, (t) => {
    failed++
    if (process.env.GITHUB_ACTIONS) console.log(`::error title=${escape(`${t.className.split('.').pop()}: ${t.name}`).replace(/[:,]/g, ' ')}::${escape(`${t.message}\n${t.trace}`.slice(0, 4000))}`)
  })
  console.log(`${count} API tests converted, ${failed} failed`)
}

