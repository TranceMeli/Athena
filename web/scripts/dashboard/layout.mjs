// The frame all dashboard pages share: header with navigation, footer, styles and small formatters.
import { branch, commit, failures, generated, perSuite, runUrl } from './data.mjs'

export const PAGES = [
  { key: 'dashboard', file: 'athena-dashboard.html', name: 'Dashboard' },
  { key: 'tests', file: 'athena-tests.html', name: 'Tests' },
  { key: 'coverage', file: 'athena-coverage.html', name: 'Coverage' },
  { key: 'runs', file: 'athena-runs.html', name: 'Runs' }
]

// Where the Allure report is: next to the pages, or in a folder on GitHub Pages (REPORT_LINK=report/index.html)
const REPORT = process.env.REPORT_LINK || 'index.html'

export const esc = (s) => String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;')
export const percent = (n, digits = 0) => `${n.toFixed(digits).replace(/\.0+$/, '')} %`
export const timeText = (s) => {
  if (s < 59.5) return `${s.toFixed(s < 10 ? 1 : 0)} s`
  // Round the whole seconds first, so 719.6 s reads 12 min 00 s and never 11 min 60 s
  const t = Math.round(s)
  return `${Math.floor(t / 60)} min ${String(t % 60).padStart(2, '0')} s`
}
export const dateText = (ms) => new Date(ms).toLocaleString('en-GB', { day: '2-digit', month: 'short', hour: '2-digit', minute: '2-digit' })
export const dateLong = (ms) => new Date(ms).toLocaleString('en-GB', { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' })

// The palette of the app: plum on graphite (dark by default, light when the system asks for it)
const STYLES = `
  :root { color-scheme:dark; --bg:#131216; --card:#1c1b20; --line:#2f2d36; --text:#ececf0; --muted:#b1aeba; --nav:#1c1b20; --primary:#b45fb1; --accent:#8e2f8c; --accent-deep:#6a1f68; --track:#26242b; --stripe:#211f26; --time:#d9a0d8; --bad:#fca5a5; --ok:#10B981; }
  @media (prefers-color-scheme: light) {
    :root { color-scheme:light; --bg:#f4f3f6; --card:#ffffff; --line:#dedce4; --text:#1f1d24; --muted:#5d5a68; --nav:#ffffff; --primary:#7a2278; --accent:#7a2278; --accent-deep:#5a1658; --track:#ebe9f0; --stripe:#f8f7fa; --time:#7a2278; --bad:#b91c1c; }
  }
  * { box-sizing: border-box; }
  body { margin:0; background:var(--bg); color:var(--text); font:15px/1.5 system-ui, -apple-system, "Segoe UI", Roboto, sans-serif; }
  :focus-visible { outline:2px solid var(--primary); outline-offset:2px; }
  .sr-only { position:absolute; width:1px; height:1px; overflow:hidden; clip-path:inset(50%); white-space:nowrap; }
  header { background:var(--nav); color:var(--text); padding:14px 24px 10px; display:flex; flex-wrap:wrap; gap:8px 16px; align-items:center; border-bottom:3px solid var(--accent); }
  header h1 { margin:0; font-size:18px; font-weight:600; letter-spacing:.02em; }
  header .meta { color:var(--muted); font-size:13px; flex:1; }
  .tabs { flex-basis:100%; display:flex; flex-wrap:wrap; gap:4px; margin-top:4px; }
  .tabs a { color:var(--muted); font-size:14px; padding:6px 12px; border-radius:8px; text-decoration:none; }
  .tabs a:hover { background:var(--track); color:var(--text); }
  .tabs a[aria-current="page"] { background:var(--accent); color:#fff; font-weight:600; }
  .tabs a.external { color:var(--primary); } .tabs a.right { margin-left:auto; } .tabs a.external + a.external { margin-left:0; }
  .pill { font-size:12px; font-weight:600; padding:3px 12px; border-radius:999px; background:#047857; color:#fff; }
  .pill.red { background:#B91C1C; }
  .pill.amber { background:#B45309; }
  main { max-width:1100px; margin:0 auto; padding:20px 16px 32px; display:grid; gap:12px; }
  h2.page { margin:0; font-size:20px; font-weight:600; }
  .kpis { display:grid; grid-template-columns:repeat(auto-fit,minmax(180px,1fr)); gap:12px; }
  .kpi { background:var(--card); border:1px solid var(--line); border-left:4px solid var(--primary); border-radius:10px; padding:10px 14px; }
  .kpi:nth-child(2) { border-left-color:#10B981; } .kpi:nth-child(3) { border-left-color:#F59E0B; } .kpi:nth-child(4) { border-left-color:var(--accent-deep); }
  .kpi small { display:block; font-size:11px; letter-spacing:.05em; text-transform:uppercase; color:var(--muted); }
  .kpi strong { font-size:26px; font-weight:600; } .kpi span { display:block; font-size:12px; color:var(--muted); }
  .grid { display:grid; grid-template-columns:repeat(auto-fit,minmax(320px,1fr)); gap:12px; }
  .card { background:var(--card); border:1px solid var(--line); border-radius:12px; padding:14px 16px; }
  .card h2 { margin:0 0 10px; font-size:12px; letter-spacing:.05em; text-transform:uppercase; color:var(--muted); font-weight:600; }
  .pyr { margin:0 auto 5px; border-radius:5px; padding:6px 10px; display:flex; justify-content:space-between; gap:8px; font-size:13px; white-space:nowrap; }
  .pyr.e2e { background:var(--accent-deep); color:#fff; } .pyr.integration { background:var(--primary); color:#1b0d1a; } .pyr.unit { background:#e6c4e5; color:#2a1229; } .pyr.architecture { background:#4a4655; color:#f1eff5; }
  .row { display:grid; grid-template-columns:150px 1fr 80px; gap:10px; align-items:center; font-size:13px; margin:7px 0; }
  .row b { text-align:right; font-weight:600; }
  .bar { background:var(--track); border-radius:5px; height:10px; display:block; overflow:hidden; }
  .bar i { display:block; height:100%; background:var(--primary); border-radius:5px; } .bar i.green { background:var(--primary); } .bar i.amber { background:#F59E0B; } .bar i.red { background:#EF4444; }
  svg { width:100%; height:auto; color:var(--muted); }
  svg text { fill:var(--muted); font-size:11px; }
  svg text.value { fill:var(--text); font-size:12px; font-weight:600; }
  svg text.bad { fill:var(--bad); }
  svg .gridline { stroke:var(--line); stroke-width:1; }
  svg .time-line { fill:none; stroke:var(--time); stroke-width:2.5; stroke-linejoin:round; }
  svg .time-area { fill:var(--time); opacity:.15; }
  svg .time-dot { fill:var(--card); stroke:var(--time); stroke-width:2.5; }
  .part { margin:10px 0 2px; font-size:13px; font-weight:600; }
  .legend { display:flex; flex-wrap:wrap; gap:4px 14px; align-items:center; font-size:12px; color:var(--muted); margin:2px 0 0; }
  .legend i { display:inline-block; width:10px; height:10px; border-radius:2px; margin-right:5px; vertical-align:-1px; }
  .note, .empty { font-size:12px; color:var(--muted); margin:8px 0 0; }
  .scroll { overflow-x:auto; }
  table { width:100%; border-collapse:collapse; font-size:13px; }
  th { text-align:left; font-weight:600; color:var(--muted); font-size:12px; padding:6px 8px; border-bottom:1px solid var(--line); white-space:nowrap; }
  td { padding:6px 8px; border-bottom:1px solid var(--line); vertical-align:top; } tbody tr:nth-child(even) td { background:var(--stripe); }
  .num { text-align:right; white-space:nowrap; }
  .sort { font:inherit; color:inherit; background:none; border:0; padding:0; cursor:pointer; font-weight:600; }
  .sort::after { content:" \\2195"; content:" \\2195" / ""; opacity:.6; }
  .sort[aria-sort="ascending"]::after { content:" \\2191"; content:" \\2191" / ""; opacity:1; }
  .sort[aria-sort="descending"]::after { content:" \\2193"; content:" \\2193" / ""; opacity:1; }
  .list { list-style:none; margin:0; padding:0; font-size:13px; }
  .list li { display:flex; justify-content:space-between; gap:12px; padding:6px 0; border-bottom:1px solid var(--line); } .list li:last-child { border-bottom:0; }
  .flaky-card { border-color:#B45309; } .flaky-card ul { margin:0; padding-left:18px; }
  .failed-card { border-color:#B91C1C; } .failed-card ul { margin:0; padding-left:18px; } .failed-card pre, td pre { white-space:pre-wrap; font-size:12px; background:var(--stripe); padding:6px 8px; border-radius:6px; margin:6px 0 0; }
  code { background:var(--stripe); padding:1px 5px; border-radius:4px; }
  .filter { display:flex; flex-wrap:wrap; gap:8px; align-items:center; margin-bottom:10px; }
  .filter input[type=search], .filter select { height:36px; border:1.5px solid var(--line); border-radius:8px; background:var(--card); color:var(--text); padding:0 10px; font:inherit; font-size:13px; }
  .filter input[type=search] { flex:1; min-width:180px; }
  .segment { display:inline-flex; border:1.5px solid var(--line); border-radius:8px; overflow:hidden; }
  .segment button { font:inherit; font-size:13px; padding:7px 12px; border:0; background:var(--card); color:var(--muted); cursor:pointer; }
  .segment button[aria-pressed="true"] { background:var(--accent); color:#fff; font-weight:600; }
  .dot { display:inline-block; width:9px; height:9px; border-radius:50%; margin-right:6px; }
  .dot.ok { background:#10B981; } .dot.bad { background:#EF4444; } .dot.other { background:#9CA3AF; }
  .tag { display:inline-block; font-size:11px; padding:1px 8px; border-radius:999px; background:var(--track); color:var(--text); white-space:nowrap; }
  .tag.ok { background:#064E3B; color:#A7F3D0; } .tag.bad { background:#450A0A; color:#FECACA; }
  .tag.e2e { background:var(--accent-deep); color:#fff; } .tag.integration { background:var(--primary); color:#1b0d1a; } .tag.unit { background:#e6c4e5; color:#2a1229; } .tag.architecture { background:#4a4655; color:#f1eff5; }
  @media (prefers-color-scheme: dark) { .tag.ok { background:#064E3B; color:#A7F3D0; } .tag.bad { background:#450A0A; color:#FECACA; } }
  @media (prefers-color-scheme: light) { .tag.ok { background:#D1FAE5; color:#065F46; } .tag.bad { background:#FEE2E2; color:#991B1B; } }
  .mini { display:inline-block; width:70px; height:8px; background:var(--track); border-radius:4px; vertical-align:middle; margin-right:8px; overflow:hidden; }
  .mini i { display:block; height:100%; background:var(--primary); } .mini i.weak { background:#F59E0B; } .mini i.red { background:#EF4444; }
  td.pct { white-space:nowrap; } .pw { display:inline-block; min-width:3.9em; text-align:right; }
  .muted { color:var(--muted); } td.nowrap { white-space:nowrap; }
  footer { text-align:center; font-size:12px; color:var(--muted); padding:0 16px 24px; }
  footer a, .card a { color:var(--primary); }
  .kpi.na strong { color:var(--muted); }
  @media (max-width:520px) { .row { grid-template-columns:100px 1fr 64px; } header { padding:12px 16px 8px; } }
`

// A page with header, navigation and footer; "script" is optional inline JavaScript of the page
// Failed tests come first; a suite without any result (for example the browser tests after a failed CI job) is not "passed"
function statusPill() {
  if (failures.length) return `<span class="pill red">${failures.length} failed</span>`
  const missing = perSuite.filter((s) => !s.count).map((s) => s.short)
  if (missing.length) return `<span class="pill amber">Passed, ${esc(missing.join(' and '))} tests not run</span>`
  return '<span class="pill">All passed</span>'
}

export function page({ title, active, content, script = '' }) {
  const tabs = PAGES.map((p) => `<a href="${p.file}"${p.key === active ? ' aria-current="page"' : ''}>${p.name}</a>`).join('')
  return `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>ATHENA test dashboard · ${esc(title)}</title>
<style>${STYLES}</style>
</head>
<body>
<header>
  <h1>ATHENA · Test dashboard</h1>
  <span class="meta">${esc(branch)} @ ${esc(commit)} · ${esc(generated.toLocaleString('en-GB', { dateStyle: 'medium', timeStyle: 'short' }))}</span>
  ${statusPill()}
  <nav class="tabs" aria-label="Pages">${tabs}<a class="external right" href="${REPORT}">Allure test report</a>${runUrl ? `<a class="external" href="${esc(runUrl)}">CI run</a>` : ''}</nav>
</header>
<main>
${content}
</main>
<footer>Generated by <code>npm run test:dashboard</code> (in <code>web</code>) from the Allure results. Steps, attachments and traces of every test: <a href="${REPORT}">Allure test report</a>.</footer>
${script ? `<script>${script}</script>` : ''}
</body>
</html>
`
}
