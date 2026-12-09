import { expect, type Page } from '@playwright/test'
import { existsSync, readdirSync, readFileSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { deflateSync } from 'node:zlib'
import { open } from './helpers'

/**
 * Gemeinsame Hilfen fuer E2E-Tests, die ein Konto brauchen. Sie benoetigen die laufende Umgebung (API in
 * Development, damit die Mails als Dateien im Ordner .dev-mail landen) und legen Testnutzer an
 * (e2e-<zufall>@example.com).
 */
const mailDir = process.env.E2E_MAIL_DIR ?? resolve(process.cwd(), '../api/src/Athena.Api/.dev-mail')

export const password = 'ein-langes-passwort-123'

export type TestUser = ReturnType<typeof uniqueUser>

export function uniqueUser() {
  const id = Math.random().toString(36).slice(2, 10)
  return { id, email: `e2e-${id}@example.com`, username: `e2e-${id}`, name: `E2E ${id}` }
}

/** Liest den Link zu einer Seite (z. B. "confirm-email") aus der neuesten Mail an die Adresse. */
export function linkFromMail(email: string, path: string): string | null {
  if (!existsSync(mailDir)) {
    return null
  }
  const file = readdirSync(mailDir)
    .filter(name => name.endsWith(`-${email}.txt`))
    .sort()
    .at(-1)
  if (!file) {
    return null
  }
  const match = readFileSync(join(mailDir, file), 'utf8').match(new RegExp(`https?://[^\\s]*/${path}\\?[^\\s]+`))
  if (!match) {
    return null
  }
  // Die Mail verweist auf PublicOrigin; im Test gilt die Adresse des Testservers.
  const url = new URL(match[0])
  return `${url.pathname}${url.search}`
}

export async function register(page: Page, user: TestUser) {
  await open(page, '/login')
  const form = page.getByRole('region', { name: 'Create account' })
  await form.getByLabel('Artist name').fill(user.name)
  await form.getByLabel('Username').fill(user.username)
  await form.getByLabel('Email address').fill(user.email)
  await form.getByLabel('Password', { exact: true }).fill(password)
  await form.getByRole('checkbox').check()
  await form.getByRole('button', { name: 'Register' }).click()
  await expect(page.getByText('Almost done')).toBeVisible()
}

export async function confirm(page: Page, user: TestUser) {
  await expect.poll(() => linkFromMail(user.email, 'confirm-email'), { timeout: 10_000 }).not.toBeNull()
  await open(page, linkFromMail(user.email, 'confirm-email')!)
  await expect(page.getByText('Your email address is confirmed.')).toBeVisible()
}

export async function login(page: Page, user: TestUser, pw = password) {
  await open(page, '/login')
  const form = page.getByRole('region', { name: 'Sign in', exact: true })
  await form.getByLabel('Email address').fill(user.email)
  await form.getByLabel('Password').fill(pw)
  await form.getByRole('button', { name: 'Sign in' }).click()
}

/** Neues, bestaetigtes und angemeldetes Konto. Danach befindet sich die Seite auf /account. */
export async function signedInUser(page: Page): Promise<TestUser> {
  const user = uniqueUser()
  await register(page, user)
  await confirm(page, user)
  await login(page, user)
  await expect(page.getByRole('heading', { level: 1, name: 'My account' })).toBeVisible()
  return user
}

// ---------- Testbild ----------

const crcTable = Array.from({ length: 256 }, (_, n) => {
  let c = n
  for (let k = 0; k < 8; k++) {
    c = c & 1 ? 0xEDB88320 ^ (c >>> 1) : c >>> 1
  }
  return c >>> 0
})

function crc32(buffer: Buffer): number {
  let c = 0xFFFFFFFF
  for (const byte of buffer) {
    c = crcTable[(c ^ byte) & 0xFF]! ^ (c >>> 8)
  }
  return (c ^ 0xFFFFFFFF) >>> 0
}

function chunk(type: string, data: Buffer): Buffer {
  const length = Buffer.alloc(4)
  length.writeUInt32BE(data.length)
  const body = Buffer.concat([Buffer.from(type, 'ascii'), data])
  const crc = Buffer.alloc(4)
  crc.writeUInt32BE(crc32(body))
  return Buffer.concat([length, body, crc])
}

/** Erzeugt ein gueltiges PNG (einfarbig mit einem hellen Streifen) ohne zusaetzliche Pakete. */
export function pngBuffer(width: number, height: number, [r, g, b]: [number, number, number] = [122, 34, 120]): Buffer {
  const rowLength = width * 3 + 1
  const raw = Buffer.alloc(rowLength * height)
  for (let y = 0; y < height; y++) {
    raw[y * rowLength] = 0 // Filter: keiner
    for (let x = 0; x < width; x++) {
      const stripe = x > width / 2 ? 60 : 0
      const offset = y * rowLength + 1 + x * 3
      raw[offset] = Math.min(255, r + stripe)
      raw[offset + 1] = Math.min(255, g + stripe)
      raw[offset + 2] = Math.min(255, b + stripe)
    }
  }

  const header = Buffer.alloc(13)
  header.writeUInt32BE(width, 0)
  header.writeUInt32BE(height, 4)
  header[8] = 8 // Bittiefe
  header[9] = 2 // Farbtyp: RGB

  return Buffer.concat([
    Buffer.from([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]),
    chunk('IHDR', header),
    chunk('IDAT', deflateSync(raw)),
    chunk('IEND', Buffer.alloc(0))
  ])
}

// ---------- API-Aufrufe aus der angemeldeten Seite (schnelles Anlegen von Testdaten) ----------

/** POST mit JSON an die API, mit CSRF-Token und den Cookies der angemeldeten Seite. */
export async function apiPost<T = Record<string, unknown>>(page: Page, path: string, body: unknown): Promise<{ status: number, body: T }> {
  return page.evaluate(async ([url, payload]) => {
    const csrf = await (await fetch('/api/auth/csrf')).json() as { token: string }
    const response = await fetch(url as string, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': csrf.token },
      body: JSON.stringify(payload)
    })
    return { status: response.status, body: await response.json() }
  }, [path, body]) as Promise<{ status: number, body: T }>
}

/** Laedt ein PNG als Werkbild hoch (Datei-Upload mit CSRF-Token). */
export async function apiUploadImage(page: Page, workId: string, width: number, height: number): Promise<number> {
  const base64 = pngBuffer(width, height).toString('base64')
  return page.evaluate(async ([id, data]) => {
    const csrf = await (await fetch('/api/auth/csrf')).json() as { token: string }
    const bytes = Uint8Array.from(atob(data as string), c => c.charCodeAt(0))
    const form = new FormData()
    form.append('file', new Blob([bytes], { type: 'image/png' }), 'work.png')
    const response = await fetch(`/api/me/works/${id}/images`, { method: 'POST', headers: { 'X-XSRF-TOKEN': csrf.token }, body: form })
    return response.status
  }, [workId, base64])
}

/** Erzeugt eine gueltige WAV-Datei (16-bit Mono, 8 kHz, still) mit der angegebenen Laenge. */
export function wavBuffer(seconds: number, sampleRate = 8000): Buffer {
  const data = Buffer.alloc(seconds * sampleRate * 2)
  const header = Buffer.alloc(44)
  header.write('RIFF', 0, 'ascii')
  header.writeUInt32LE(36 + data.length, 4)
  header.write('WAVEfmt ', 8, 'ascii')
  header.writeUInt32LE(16, 16)
  header.writeUInt16LE(1, 20) // PCM
  header.writeUInt16LE(1, 22) // Mono
  header.writeUInt32LE(sampleRate, 24)
  header.writeUInt32LE(sampleRate * 2, 28)
  header.writeUInt16LE(2, 32)
  header.writeUInt16LE(16, 34)
  header.write('data', 36, 'ascii')
  header.writeUInt32LE(data.length, 40)
  return Buffer.concat([header, data])
}

/** PUT mit JSON an die API (wie apiPost, mit CSRF-Token und Cookies der angemeldeten Seite). */
export async function apiPut(page: Page, path: string, body: unknown): Promise<number> {
  return page.evaluate(async ([url, payload]) => {
    const csrf = await (await fetch('/api/auth/csrf')).json() as { token: string }
    const response = await fetch(url as string, {
      method: 'PUT',
      headers: { 'Content-Type': 'application/json', 'X-XSRF-TOKEN': csrf.token },
      body: JSON.stringify(payload)
    })
    return response.status
  }, [path, body])
}
