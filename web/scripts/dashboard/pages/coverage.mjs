// Page "Coverage": coverage of the frontend by file and by folder (the backend does not measure it)
import { coverage, coverageFiles } from '../data.mjs'
import { esc, page, percent } from '../layout.mjs'

const THRESHOLD = 80 // below this a file counts as weakly covered

const tone = (p) => (p === null ? '' : p < 50 ? 'red' : p < THRESHOLD ? 'weak' : '')
// Bar and value sit at the left of the cell, the value has a fixed width: the bars line up
const cell = (p) => (p === null
  ? '<td class="pct muted" data-value="-1">n/a</td>'
  : `<td class="pct" data-value="${p}"><span class="mini" aria-hidden="true"><i class="${tone(p)}" style="width:${p}%"></i></span><span class="pw">${percent(p, 1)}</span></td>`)

// Folder summary: sums of the counters of the files, not averages of percentages
function perFolder() {
  const folders = new Map()
  for (const f of coverageFiles) {
    const parts = f.file.split('/')
    const name = parts.length > 2 ? `${parts[0]}/${parts[1]}` : parts[0]
    const o = folders.get(name) ?? { name, files: 0, st: [0, 0], br: [0, 0], fn: [0, 0] }
    o.files++
    for (const [key, m] of [['st', f.m.statements], ['br', f.m.branches], ['fn', f.m.functions]]) { o[key][0] += m.covered; o[key][1] += m.total }
    folders.set(name, o)
  }
  const p = ([ok, all]) => (all ? (ok / all) * 100 : null)
  return [...folders.values()].map((o) => ({ ...o, st: p(o.st), br: p(o.br), fn: p(o.fn) })).sort((a, b) => a.name.localeCompare(b.name))
}

const SCRIPT = `
(() => {
  const tbody = document.querySelector('#files tbody'), count = document.getElementById('count')
  const rows = [...tbody.rows], original = rows.slice()
  const onlyWeak = document.getElementById('weak'), q = document.getElementById('q')
  function filter() {
    const text = q.value.trim().toLowerCase()
    let n = 0
    for (const r of rows) {
      const show = (!text || r.dataset.text.includes(text)) && (!onlyWeak.checked || r.dataset.weak === '1')
      r.hidden = !show; if (show) n++
    }
    count.textContent = 'Showing ' + n + ' of ' + rows.length + ' files'
  }
  q.addEventListener('input', filter); onlyWeak.addEventListener('change', filter)
  // Sort by clicking a column heading (ascending, descending, third click = original order)
  for (const b of document.querySelectorAll('#files .sort')) {
    let direction = 0
    b.addEventListener('click', () => {
      for (const x of document.querySelectorAll('#files .sort')) if (x !== b) x.setAttribute('aria-sort', 'none')
      direction = (direction + 1) % 3
      const i = Number(b.dataset.column)
      const value = (r) => (i === 0 ? r.cells[0].textContent.toLowerCase() : Number(r.cells[i].dataset.value))
      const list = direction === 0 ? original : rows.slice().sort((a, b2) => {
        const x = value(a), y = value(b2)
        return (x < y ? -1 : x > y ? 1 : 0) * (direction === 1 ? 1 : -1)
      })
      tbody.append(...list)
      b.setAttribute('aria-sort', direction === 0 ? 'none' : direction === 1 ? 'ascending' : 'descending')
    })
  }
  filter()
})()
`

export function coveragePage() {
  if (!coverage) {
    return page({ title: 'Coverage', active: 'coverage', content: '<h2 class="page">Coverage</h2><section class="card"><p class="empty">No coverage data. Run <code>npm run test:report</code> in <code>web</code>.</p></section>' })
  }
  const s = coverage.sums
  const kpi = (title, m) => `<div class="kpi"><small>${title}</small><strong>${percent(m.pct, 1)}</strong><span>${m.covered} of ${m.total}</span></div>`
  // Default order: weakest files first
  const files = [...coverageFiles].sort((a, b) => (a.statements ?? 101) - (b.statements ?? 101) || a.file.localeCompare(b.file))
  const weak = files.filter((f) => (f.statements ?? 100) < THRESHOLD).length

  const content = `
  <h2 class="page">Frontend logic coverage</h2>
  <section class="kpis" aria-label="Totals">
    ${kpi('Statements', s.statements)}${kpi('Branches', s.branches)}${kpi('Functions', s.functions)}${kpi('Lines', s.lines)}
  </section>
  <section class="card" aria-labelledby="h-folder"><h2 id="h-folder">By folder</h2>
    <div class="scroll"><table>
      <thead><tr><th scope="col">Folder</th><th scope="col" class="num">Files</th><th scope="col">Statements</th><th scope="col">Branches</th><th scope="col">Functions</th></tr></thead>
      <tbody>${perFolder().map((o) => `<tr><td>${esc(o.name)}</td><td class="num">${o.files}</td>${cell(o.st)}${cell(o.br)}${cell(o.fn)}</tr>`).join('')}</tbody>
    </table></div>
  </section>
  <section class="card" aria-labelledby="h-files"><h2 id="h-files">By file</h2>
    <div class="filter">
      <label class="sr-only" for="q">Search files</label><input id="q" type="search" placeholder="Search files" autocomplete="off">
      <label><input type="checkbox" id="weak"> Only files below ${THRESHOLD} % statements (${weak})</label>
    </div>
    <p id="count" class="note" role="status" aria-live="polite">Showing ${files.length} of ${files.length} files</p>
    <div class="scroll"><table id="files">
      <thead><tr>
        <th scope="col"><button type="button" class="sort" data-column="0">File</button></th>
        <th scope="col"><button type="button" class="sort" data-column="1">Statements</button></th>
        <th scope="col"><button type="button" class="sort" data-column="2">Branches</button></th>
        <th scope="col"><button type="button" class="sort" data-column="3">Functions</button></th>
        <th scope="col"><button type="button" class="sort" data-column="4">Lines</button></th>
        <th scope="col" class="num"><button type="button" class="sort" data-column="5">Uncovered statements</button></th>
      </tr></thead>
      <tbody>${files.map((f) => `<tr data-text="${esc(f.file.toLowerCase())}" data-weak="${(f.statements ?? 100) < THRESHOLD ? 1 : 0}">
        <td>${esc(f.file)}</td>${cell(f.statements)}${cell(f.branches)}${cell(f.functions)}${cell(f.lines)}<td class="num" data-value="${f.open}">${f.open} of ${f.all}</td></tr>`).join('')}</tbody>
    </table></div>
    <p class="note">The report counts <code>web/app/utils</code> (Vitest); pages and components are checked by the browser tests, the API does not measure coverage. Files without a value for branches or functions have none. Bars: brown from ${THRESHOLD} %, amber below, red below 50 %.</p>
  </section>`
  return page({ title: 'Coverage', active: 'coverage', content, script: SCRIPT })
}
