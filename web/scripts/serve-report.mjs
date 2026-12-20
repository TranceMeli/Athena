// Serves allure-report/ (repository root) on http://localhost:5519 and opens the dashboard. Stop it with Ctrl+C.
import { spawn } from 'node:child_process'
import { readFile } from 'node:fs/promises'
import { createServer } from 'node:http'
import { extname, join, normalize, resolve } from 'node:path'

// SERVE_DIR: another folder (for a preview), default: allure-report/ in the repository root
const dir = process.env.SERVE_DIR ? resolve(process.env.SERVE_DIR) : resolve(import.meta.dirname, '..', '..', 'allure-report')
const port = 5519
const TYPES = { '.html': 'text/html', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json', '.svg': 'image/svg+xml', '.png': 'image/png', '.woff2': 'font/woff2', '.txt': 'text/plain' }

createServer(async (req, res) => {
  const path = decodeURIComponent(new URL(req.url, 'http://x').pathname)
  const file = normalize(join(dir, path === '/' ? 'athena-dashboard.html' : path))
  if (!file.startsWith(dir)) { res.writeHead(403).end(); return }
  try {
    const body = await readFile(file)
    res.writeHead(200, { 'Content-Type': TYPES[extname(file)] ?? 'application/octet-stream' }).end(body)
  } catch {
    res.writeHead(404).end('Not found')
  }
}).listen(port, '127.0.0.1', () => {
  const url = `http://localhost:${port}/`
  console.log(`Test dashboard: ${url}   (Ctrl+C to stop)`)
  if (!process.env.NO_OPEN) spawn(process.platform === 'win32' ? 'cmd' : 'xdg-open', process.platform === 'win32' ? ['/c', 'start', '', url] : [url], { stdio: 'ignore', detached: true }).unref()
})
