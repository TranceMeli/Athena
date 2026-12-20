// Page "Runs": a table of all runs saved in the history, newest first
import { SUITES, allRuns } from '../data.mjs'
import { dateLong, esc, page, percent, timeText } from '../layout.mjs'

const MAX = 50

const change = (v, unit) => (v === 0 ? '<span class="muted">no change</span>' : `${v > 0 ? '+' : '−'}${unit(Math.abs(v))}`)

export function runsPage() {
  const runs = allRuns.slice(-MAX)
  if (runs.length === 0) {
    return page({ title: 'Runs', active: 'runs', content: '<h2 class="page">Runs</h2><section class="card"><p class="empty">No runs recorded yet. Run <code>npm run test:report</code>.</p></section>' })
  }

  const rows = runs.map((r, i) => {
    // The run before: also for the first row shown, when the history is longer than the table
    const before = runs[i - 1] ?? allRuns[allRuns.length - runs.length - 1] ?? null
    const added = before ? [...r.ids].filter((id) => !before.ids.has(id)).length : 0
    const removed = before ? [...before.ids].filter((id) => !r.ids.has(id)).length : 0
    const rate = r.total ? (r.ok / r.total) * 100 : 0
    const result = r.failed ? `<span class="tag bad">${r.failed} failed</span>` : '<span class="tag ok">All passed</span>'
    const tests = before
      ? change(r.total - before.total, (x) => `${x}`) + (added || removed ? ` <span class="muted">(${added} new, ${removed} removed)</span>` : '')
      : '<span class="muted">first run</span>'
    const time = before ? change(Math.round(r.seconds - before.seconds), timeText) : '<span class="muted">–</span>'
    return `<tr>
      <td class="nowrap">${esc(dateLong(r.time))}</td>
      <td>${result}</td>
      <td class="num">${r.total}</td><td class="num">${r.ok}</td><td class="num">${r.failed}</td><td class="num">${r.other}</td>
      <td class="num">${percent(rate, rate === 100 ? 0 : 1)}</td>
      <td class="num">${timeText(r.seconds)}</td>
      ${SUITES.map((s) => `<td class="num muted">${timeText(r.perSuite.find((x) => x.key === s.key).seconds)}</td>`).join('')}
      <td>${tests}</td><td>${time}</td>
    </tr>`
  }).reverse()

  const content = `
  <h2 class="page">Runs</h2>
  <section class="card" aria-label="Recorded runs">
    <div class="scroll"><table>
      <thead><tr>
        <th scope="col">When</th><th scope="col">Result</th>
        <th scope="col" class="num">Tests</th><th scope="col" class="num">Passed</th><th scope="col" class="num">Failed</th><th scope="col" class="num">Other</th>
        <th scope="col" class="num">Success</th><th scope="col" class="num">Duration</th>
        ${SUITES.map((s) => `<th scope="col" class="num">${esc(s.short)}</th>`).join('')}
        <th scope="col">Tests vs. before</th><th scope="col">Duration vs. before</th>
      </tr></thead>
      <tbody>${rows.join('')}</tbody>
    </table></div>
    <p class="note">${runs.length} of ${allRuns.length} recorded runs, newest first. Every <code>npm run test:report</code> and every CI run adds one. Duration is the time from the first to the last test of each suite, added up.</p>
  </section>`
  return page({ title: 'Runs', active: 'runs', content })
}
