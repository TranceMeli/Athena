import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Page } from '@playwright/test'
import { open, waitForHydration } from './helpers'
import { existsSync, readdirSync, readFileSync } from 'node:fs'
import { join, resolve } from 'node:path'

/**
 * Ablauf-Tests fuer Konto und Anmeldung. Sie brauchen die laufende Umgebung (API in Development, damit die
 * Mails als Dateien im Ordner .dev-mail landen) und legen Testnutzer an (e2e-<zufall>@example.com).
 */
const mailDir = process.env.E2E_MAIL_DIR ?? resolve(process.cwd(), '../api/src/Athena.Api/.dev-mail')
const password = 'ein-langes-passwort-123'

function uniqueUser() {
  const id = Math.random().toString(36).slice(2, 10)
  return { id, email: `e2e-${id}@example.com`, username: `e2e-${id}`, name: `E2E ${id}` }
}

/** Liest den Link zu einer Seite (z. B. "bestaetigen") aus der neuesten Mail an die Adresse. */
function linkFromMail(email: string, path: string): string | null {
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

async function register(page: Page, user: ReturnType<typeof uniqueUser>) {
  await open(page, '/anmelden')
  const form = page.getByRole('region', { name: 'Konto erstellen' })
  await form.getByLabel('Künstlername').fill(user.name)
  await form.getByLabel('Benutzername').fill(user.username)
  await form.getByLabel('E-Mail-Adresse').fill(user.email)
  await form.getByLabel('Passwort', { exact: true }).fill(password)
  await form.getByRole('checkbox').check()
  await form.getByRole('button', { name: 'Registrieren' }).click()
  await expect(page.getByText('Fast geschafft')).toBeVisible()
}

async function confirm(page: Page, user: ReturnType<typeof uniqueUser>) {
  await expect.poll(() => linkFromMail(user.email, 'bestaetigen'), { timeout: 10_000 }).not.toBeNull()
  await open(page, linkFromMail(user.email, 'bestaetigen')!)
  await expect(page.getByText('Deine E-Mail-Adresse ist bestätigt.')).toBeVisible()
}

async function login(page: Page, user: ReturnType<typeof uniqueUser>, pw = password) {
  await open(page, '/anmelden')
  const form = page.getByRole('region', { name: 'Anmelden', exact: true })
  await form.getByLabel('E-Mail-Adresse').fill(user.email)
  await form.getByLabel('Passwort').fill(pw)
  await form.getByRole('button', { name: 'Anmelden' }).click()
}

test('Registrieren, bestätigen, anmelden, Konto ansehen und abmelden', async ({ page }) => {
  const user = uniqueUser()

  await register(page, user)
  await confirm(page, user)
  await login(page, user)

  await expect(page).toHaveURL(/\/konto$/)
  await expect(page.getByRole('heading', { level: 1, name: 'Mein Konto' })).toBeVisible()
  await expect(page.getByText(`@${user.username}`)).toBeVisible()
  await expect(page.getByText('Dieses Gerät')).toBeVisible()

  // Tokens liegen in HttpOnly-Cookies: JavaScript sieht keine Anmelde-Cookies.
  const visibleCookies = await page.evaluate(() => document.cookie)
  expect(visibleCookies).not.toContain('athena_at')
  expect(visibleCookies).not.toContain('athena_rt')

  // Die Anmeldung übersteht ein Neuladen.
  await page.reload()
  await waitForHydration(page)
  await expect(page.getByRole('heading', { level: 1, name: 'Mein Konto' })).toBeVisible()

  await page.getByRole('main').getByRole('button', { name: 'Abmelden', exact: true }).click()
  await expect(page).toHaveURL(/\/anmelden$/)

  // Danach ist der geschützte Bereich wieder gesperrt.
  await open(page, '/konto')
  await expect(page).toHaveURL(/\/anmelden\?redirect=(%2F|\/)konto$/)
})

test('Falsches Passwort zeigt eine allgemeine Fehlermeldung', async ({ page }) => {
  const user = uniqueUser()
  await register(page, user)
  await confirm(page, user)

  await login(page, user, 'falsches-passwort-xyz')

  await expect(page.getByRole('alert')).toContainText('Anmeldung nicht möglich')
  await expect(page).toHaveURL(/\/anmelden/)
})

test('Doppelter Benutzername wird am Feld gemeldet', async ({ page }) => {
  const first = uniqueUser()
  await register(page, first)

  const second = { ...uniqueUser(), username: first.username }
  await open(page, '/anmelden')
  const form = page.getByRole('region', { name: 'Konto erstellen' })
  await form.getByLabel('Künstlername').fill(second.name)
  await form.getByLabel('Benutzername').fill(second.username)
  await form.getByLabel('E-Mail-Adresse').fill(second.email)
  await form.getByLabel('Passwort', { exact: true }).fill(password)
  await form.getByRole('checkbox').check()
  await form.getByRole('button', { name: 'Registrieren' }).click()

  await expect(form.getByText('Dieser Benutzername ist bereits vergeben.')).toBeVisible()
  await expect(form.getByLabel('Benutzername')).toHaveAttribute('aria-invalid', 'true')
})

for (const theme of ['dark', 'light'] as const) {
  test(`Anmelden, Registrieren und Passwort-vergessen sind im ${theme}-Modus barrierefrei`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)

    for (const path of ['/anmelden', '/passwort-vergessen']) {
      await open(page, path)
      await expect(page.locator('html')).toHaveAttribute('data-theme', theme)
      await expect(page.getByRole('link', { name: 'Registrieren' }).first()).toBeVisible() // Header nach Hydration

      const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()
      expect(results.violations, `${path} (${theme})`).toEqual([])
    }
  })

  test(`Kontoseite ist im ${theme}-Modus barrierefrei`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    const user = uniqueUser()
    await register(page, user)
    await confirm(page, user)
    await login(page, user)
    await expect(page.getByRole('heading', { level: 1, name: 'Mein Konto' })).toBeVisible()
    await expect(page.getByText('Dieses Gerät')).toBeVisible()

    const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()
    expect(results.violations).toEqual([])
  })
}
