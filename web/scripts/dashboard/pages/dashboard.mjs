// Page "Dashboard": key figures, pyramid, duration by suite, trend, slowest tests and quality
import {
  accessibility, coverage, failures, flaky, isOk, npmAudit, nugetAudit, perLayer, perSuite, rate, slowest, suiteOf, total, totalSeconds, trend
} from '../data.mjs'
import { dateText, esc, page, percent, timeText } from '../layout.mjs'

function pyramid() {
  const max = Math.max(...perLayer.map((l) => l.count), 1)
  return perLayer.map((l) => {
    // Square root keeps the small layers readable; at least 45 % for the label and the rate
    const width = Math.max(45, Math.round(Math.sqrt(l.count / max) * 100))
    const r = l.count ? (l.ok / l.count) * 100 : 0
    return `<div class="pyr ${l.key}" style="width:${width}%"><span>${esc(l.name)} · ${l.count}</span><small>${l.count ? percent(r) : 'not run'}</small></div>`
  }).join('')
}

function suiteBars() {
  const max = Math.max(...perSuite.map((s) => s.seconds), 1)
  return perSuite.map((s) => `
    <div class="row"><span>${esc(s.name)}</span>
      <span class="bar"><i style="width:${Math.max(2, (s.seconds / max) * 100)}%"></i></span>
      <b>${s.count ? timeText(s.seconds) : 'not run'}</b></div>`).join('')
}

// Two separate charts with their own scale: tests per run on top (stacked), duration per run below (area with dots)
function trendSvg() {
  if (trend.length < 2) return '<p class="empty">The trend needs at least two runs. Run <code>npm run test:report</code> again.</p>'
  const n = trend.length
  // A narrow canvas keeps the text readable on a phone
  const w = 360, left = 34, right = 10
  const col = (w - left - right) / n
  const mid = (i) => left + col * i + col / 2
  // With many runs only every nth label (always the last run), only the date and only the last value
  const dense = n > 4
  const step = Math.ceil(n / 5)
  const showX = (i) => (n - 1 - i) % step === 0
  const anchorFor = (x) => (x > w - 50 ? 'end' : x < left + 20 ? 'start' : 'middle')
  const xLabel = (v) => (dense ? dateText(v.time).split(',')[0] : dateText(v.time).replace(',', ''))

  const h1 = 120, top1 = 18, bottom1 = 6
  const maxTests = Math.max(...trend.map((v) => v.total), 1)
  const y1 = (v) => h1 - bottom1 - (v / maxTests) * (h1 - top1 - bottom1)
  const bars = trend.map((v, i) => {
    const bw = Math.min(46, col * 0.55), x = mid(i) - bw / 2
    const yOk = y1(v.ok), yFail = y1(v.ok + v.failed), yOther = y1(v.ok + v.failed + v.other)
    return `<rect x="${x}" y="${yOk}" width="${bw}" height="${h1 - bottom1 - yOk}" rx="3" fill="#10B981"/>`
      + (v.failed ? `<rect x="${x}" y="${yFail}" width="${bw}" height="${yOk - yFail}" fill="#EF4444"/>` : '')
      + (v.other ? `<rect x="${x}" y="${yOther}" width="${bw}" height="${yFail - yOther}" fill="#9CA3AF"/>` : '')
      // Failures are tiny next to the total, so the number stands in red above the bar
      + (v.failed ? `<text x="${mid(i)}" y="${yOther - 5}" text-anchor="middle" class="value bad">${v.failed} failed</text>`
        : (!dense || i === n - 1 ? `<text x="${mid(i)}" y="${yOther - 5}" text-anchor="${anchorFor(mid(i))}" class="value">${v.total}</text>` : ''))
      + `<title>${esc(xLabel(v))}: ${v.ok} of ${v.total} passed${v.failed ? `, ${v.failed} failed` : ''}</title>`
  }).join('')
  const axis1 = [0, maxTests].map((t) => `<line x1="${left}" y1="${y1(t)}" x2="${w - right}" y2="${y1(t)}" class="gridline"/><text x="${left - 6}" y="${y1(t) + 3}" text-anchor="end">${t}</text>`).join('')

  const h2 = 130, top2 = 22, bottom2 = 28
  const maxSec = Math.max(...trend.map((v) => v.seconds), 1) * 1.15
  const y2 = (s) => h2 - bottom2 - (s / maxSec) * (h2 - top2 - bottom2)
  const points = trend.map((v, i) => [mid(i), y2(v.seconds)])
  const line = points.map((p) => p.join(',')).join(' ')
  const area = `${points[0][0]},${y2(0)} ${line} ${points[n - 1][0]},${y2(0)}`
  const dots = points.map(([x, y], i) => `<circle cx="${x}" cy="${y}" r="${i === n - 1 ? 5 : 3.5}" class="time-dot"/>`
    + (!dense || i === n - 1 ? `<text x="${x}" y="${y - 9}" text-anchor="${anchorFor(x)}" class="value">${esc(timeText(trend[i].seconds))}</text>` : '')).join('')
  const xLabels = trend.map((v, i) => (showX(i) ? `<text x="${mid(i)}" y="${h2 - 8}" text-anchor="middle">${esc(xLabel(v))}</text>` : '')).join('')
  const axis2 = `<line x1="${left}" y1="${y2(0)}" x2="${w - right}" y2="${y2(0)}" class="gridline"/><text x="${left - 6}" y="${y2(0) + 3}" text-anchor="end">0</text>`

  const last = trend[n - 1], before = trend[n - 2]
  const dSec = last.seconds - before.seconds, dTests = last.total - before.total
  const dText = (v, unit) => (v === 0 ? 'unchanged' : `${v > 0 ? '+' : '−'}${unit(Math.abs(v))}`)
  const change = `Last run vs. the run before: ${last.ok} of ${last.total} passed (${dText(dTests, (x) => `${x} tests`)}), duration ${timeText(last.seconds)} (${dText(Math.round(dSec), timeText)}).`
  const describe = trend.map((v) => `${dateText(v.time)}: ${v.ok} of ${v.total} passed, ${timeText(v.seconds)}`).join('; ')

  return `
  <p class="part">Tests per run</p>
  <svg viewBox="0 0 ${w} ${h1}" role="img" aria-label="Tests per run: ${esc(describe)}">${axis1}${bars}</svg>
  <p class="legend"><i style="background:#10B981"></i>passed <i style="background:#EF4444"></i>failed <i style="background:#9CA3AF"></i>skipped or unknown</p>
  <p class="part">Duration per run</p>
  <svg viewBox="0 0 ${w} ${h2}" role="img" aria-label="Duration per run: ${esc(describe)}">${axis2}<polygon points="${area}" class="time-area"/><polyline points="${line}" class="time-line"/>${dots}${xLabels}</svg>
  <p class="note">${esc(change)} <a href="athena-runs.html">All runs</a></p>`
}

function slowTable() {
  return `<div class="scroll"><table><thead><tr><th scope="col">Test</th><th scope="col">Suite</th><th scope="col" class="num">Time</th></tr></thead><tbody>${
    slowest.map((t) => `<tr><td>${esc(t.group ? `${t.group} · ${t.name}` : t.name)}</td><td>${esc(t.suite)}</td><td class="num">${t.seconds.toFixed(1)} s</td></tr>`).join('')
  }</tbody></table></div><p class="note"><a href="athena-tests.html">All ${total} tests</a></p>`
}

const finding = (scan) => (scan ? (scan.total === 0 ? 'no findings' : `${scan.total} ${scan.total === 1 ? 'finding' : 'findings'} (${scan.severe} high or critical)`) : 'not available')

const meter = (title, value) => `<div class="row"><span>${esc(title)}</span><span class="bar"><i class="green" style="width:${value}%"></i></span><b>${percent(value, 1)}</b></div>`

function failedCard() {
  if (failures.length === 0) return ''
  return `<section class="card failed-card" aria-labelledby="h-failed"><h2 id="h-failed">${failures.length} failed ${failures.length === 1 ? 'test' : 'tests'}</h2><ul>${
    failures.slice(0, 12).map((t) => `<li><b>${esc(t.name)}</b> <small>${esc(suiteOf(t)?.name ?? '')}</small><pre>${esc((t.statusDetails?.message ?? '').slice(0, 400))}</pre></li>`).join('')
  }</ul><p class="note"><a href="athena-tests.html">Open the list of tests</a></p></section>`
}

// Tests that failed first and passed on the retry: not a failure of the run, but worth a look
function flakyCard() {
  if (flaky.length === 0) return ''
  return `<section class="card flaky-card" aria-labelledby="h-flaky"><h2 id="h-flaky">${flaky.length} flaky ${flaky.length === 1 ? 'test' : 'tests'} (passed on the retry)</h2><ul>${
    flaky.slice(0, 12).map((t) => `<li><b>${esc(t.name)}</b> <small>${esc(suiteOf(t)?.name ?? '')}</small></li>`).join('')
  }</ul></section>`
}

function quality() {
  const a11y = accessibility
  return `<ul class="list">
    <li><span>Accessibility checks (axe)</span><b>${a11y.filter(isOk).length} of ${a11y.length} passed</b></li>
    <li><span>npm audit (production dependencies)</span><b>${finding(npmAudit)}</b></li>
    <li><span>NuGet vulnerabilities (API and tests)</span><b>${finding(nugetAudit)}</b></li>
  </ul>`
}

export function dashboardPage() {
  const content = `
  <section class="kpis" aria-label="Key figures">
    <div class="kpi"><small>Tests</small><strong>${total}</strong></div>
    <div class="kpi"><small>Success rate</small><strong>${percent(rate, rate === 100 ? 0 : 1)}</strong></div>
    <div class="kpi"><small>Duration</small><strong>${timeText(totalSeconds)}</strong></div>
    <div class="kpi"><small>Frontend logic coverage</small><strong>${coverage ? percent(coverage.statements) : 'n/a'}</strong></div>
  </section>
  ${failedCard()}
  ${flakyCard()}
  <div class="grid">
    <section class="card" aria-labelledby="h-pyr"><h2 id="h-pyr">Testing pyramid</h2>${pyramid()}<p class="note">A wider bar means more tests, the percentage is the success rate of the layer.</p></section>
    <section class="card" aria-labelledby="h-time"><h2 id="h-time">Duration by suite</h2>${suiteBars()}<p class="note">Time from the first to the last test of a suite. API tests run against a real PostgreSQL database.</p></section>
  </div>
  <div class="grid">
    <section class="card" aria-labelledby="h-trend"><h2 id="h-trend">Trend over the runs</h2>${trendSvg()}</section>
    <section class="card" aria-labelledby="h-slow"><h2 id="h-slow">Slowest tests</h2>${slowTable()}</section>
  </div>
  <section class="card" aria-labelledby="h-qual"><h2 id="h-qual">Quality</h2>
    <div class="grid">
      <div>${coverage ? `${meter('Statements', coverage.statements)}${meter('Branches', coverage.branches)}${meter('Functions', coverage.functions)}${meter('Lines', coverage.lines)}<p class="note">Covers <code>web/app/utils</code> (the logic with unit tests). Pages and components are covered by the browser tests, the API does not measure coverage. <a href="athena-coverage.html">Coverage by file</a></p>` : '<p class="empty">No coverage data. Run <code>npm run test:report</code> in <code>web</code>.</p>'}</div>
      <div>${quality()}</div>
    </div>
  </section>`
  return page({ title: 'Dashboard', active: 'dashboard', content })
}
