// Page "Tests": every test as a searchable, filterable and sortable list.
// The rows are in the HTML already; the script only hides them, so without JavaScript the whole list stays visible.
import { LAYERS, SUITES, duration, failures, group, isFailed, isOk, label, results, suiteOf, total } from '../data.mjs'
import { esc, page } from '../layout.mjs'

const SLOW = 2 // from this many seconds on a test counts as slow

const rows = results
  .map((t) => ({
    status: isOk(t) ? 'passed' : isFailed(t) ? 'failed' : 'other',
    flaky: t.flaky,
    name: t.name,
    group: group(t),
    suite: suiteOf(t),
    layer: label(t, 'layer') ?? '',
    seconds: duration(t) / 1000,
    message: t.statusDetails?.message ?? ''
  }))
  // Failures first, then by suite and name
  .sort((a, b) => (a.status === 'failed') !== (b.status === 'failed') ? (a.status === 'failed' ? -1 : 1)
    : (SUITES.indexOf(a.suite) - SUITES.indexOf(b.suite)) || `${a.group}${a.name}`.localeCompare(`${b.group}${b.name}`))

const slowCount = rows.filter((r) => r.seconds >= SLOW).length

function row(r) {
  const statusText = r.status === 'passed' ? (r.flaky ? 'Passed on retry' : 'Passed') : r.status === 'failed' ? 'Failed' : 'Skipped'
  const dot = r.status === 'passed' ? 'ok' : r.status === 'failed' ? 'bad' : 'other'
  const text = `${r.group} ${r.name} ${r.suite?.name ?? ''}`.toLowerCase()
  return `<tr data-suite="${esc(r.suite?.key ?? '')}" data-layer="${esc(r.layer)}" data-status="${r.status}" data-slow="${r.seconds >= SLOW ? 1 : 0}" data-time="${r.seconds}" data-text="${esc(text)}">
    <td class="nowrap"><span class="dot ${dot}" aria-hidden="true"></span>${statusText}</td>
    <td>${esc(r.group ? `${r.group} · ${r.name}` : r.name)}${r.status === 'failed' ? `<details open><summary>Failure message</summary><pre>${esc(r.message.slice(0, 600))}</pre></details>` : ''}</td>
    <td>${esc(r.suite?.short ?? '')}</td>
    <td>${r.layer ? `<span class="tag ${esc(r.layer)}">${esc(LAYERS.find((l) => l.key === r.layer)?.name ?? r.layer)}</span>` : ''}</td>
    <td class="num">${r.seconds.toFixed(r.seconds < 10 ? 2 : 1)} s</td>
  </tr>`
}

const SCRIPT = `
(() => {
  const q = document.getElementById('q'), suite = document.getElementById('suite'), layer = document.getElementById('layer')
  const buttons = [...document.querySelectorAll('.segment button')]
  const tbody = document.querySelector('#tests tbody'), count = document.getElementById('count')
  const rows = [...tbody.rows]
  let status = ''
  function filter() {
    const text = q.value.trim().toLowerCase()
    let visible = 0
    for (const r of rows) {
      const d = r.dataset
      const show = (!text || d.text.includes(text)) && (!suite.value || d.suite === suite.value) && (!layer.value || d.layer === layer.value)
        && (!status || (status === 'slow' ? d.slow === '1' : d.status === status))
      r.hidden = !show
      if (show) visible++
    }
    count.textContent = 'Showing ' + visible + ' of ' + rows.length + ' tests'
  }
  q.addEventListener('input', filter); suite.addEventListener('change', filter); layer.addEventListener('change', filter)
  for (const b of buttons) b.addEventListener('click', () => {
    status = b.dataset.status
    for (const x of buttons) x.setAttribute('aria-pressed', String(x === b))
    filter()
  })
  // Sort by time (descending, ascending); a third click restores the original order
  const sortButton = document.getElementById('sortTime')
  const original = rows.slice()
  let direction = 0
  sortButton.addEventListener('click', () => {
    direction = (direction + 1) % 3
    const list = direction === 0 ? original : rows.slice().sort((a, b) => (a.dataset.time - b.dataset.time) * (direction === 1 ? -1 : 1))
    tbody.append(...list)
    sortButton.setAttribute('aria-sort', direction === 0 ? 'none' : direction === 1 ? 'descending' : 'ascending')
  })
  filter()
})()
`

export function testsPage() {
  const options = (list) => list.map((o) => `<option value="${esc(o.key)}">${esc(o.name)}</option>`).join('')
  const content = `
  <h2 class="page">All tests</h2>
  <section class="card" aria-label="List of tests">
    <div class="filter" role="search">
      <label class="sr-only" for="q">Search tests</label><input id="q" type="search" placeholder="Search tests" autocomplete="off">
      <label class="sr-only" for="suite">Suite</label><select id="suite"><option value="">All suites</option>${options(SUITES)}</select>
      <label class="sr-only" for="layer">Layer</label><select id="layer"><option value="">All layers</option>${options(LAYERS)}</select>
      <div class="segment" role="group" aria-label="Status">
        <button type="button" data-status="" aria-pressed="true">All ${total}</button>
        <button type="button" data-status="failed" aria-pressed="false">Failed ${failures.length}</button>
        <button type="button" data-status="slow" aria-pressed="false">Slow (${SLOW} s or more) ${slowCount}</button>
      </div>
    </div>
    <p id="count" class="note" role="status" aria-live="polite">Showing ${total} of ${total} tests</p>
    <div class="scroll">
      <table id="tests">
        <thead><tr><th scope="col">Status</th><th scope="col">Test</th><th scope="col">Suite</th><th scope="col">Layer</th><th scope="col" class="num"><button type="button" class="sort" id="sortTime" aria-label="Sort by time">Time</button></th></tr></thead>
        <tbody>${rows.map(row).join('')}</tbody>
      </table>
    </div>
    <p class="note">Steps, attachments and Playwright traces of a test are in the <a href="${process.env.REPORT_LINK || 'index.html'}">Allure test report</a>.</p>
  </section>`
  return page({ title: 'Tests', active: 'tests', content, script: SCRIPT })
}
