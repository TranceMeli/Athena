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

/** Liest den Link zu einer Seite (z. B. "confirm-email") aus der neuesten Mail an die Adresse. */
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

async function confirm(page: Page, user: ReturnType<typeof uniqueUser>) {
  await expect.poll(() => linkFromMail(user.email, 'confirm-email'), { timeout: 10_000 }).not.toBeNull()
  await open(page, linkFromMail(user.email, 'confirm-email')!)
  await expect(page.getByText('Your email address is confirmed.')).toBeVisible()
}

async function login(page: Page, user: ReturnType<typeof uniqueUser>, pw = password) {
  await open(page, '/login')
  const form = page.getByRole('region', { name: 'Sign in', exact: true })
  await form.getByLabel('Email address').fill(user.email)
  await form.getByLabel('Password').fill(pw)
  await form.getByRole('button', { name: 'Sign in' }).click()
}

test('Register, confirm, sign in, view the account and sign out', async ({ page }) => {
  const user = uniqueUser()

  await register(page, user)
  await confirm(page, user)
  await login(page, user)

  await expect(page).toHaveURL(/\/account$/)
  await expect(page.getByRole('heading', { level: 1, name: 'My account' })).toBeVisible()
  await expect(page.getByText(`@${user.username}`)).toBeVisible()
  await expect(page.getByText('This device')).toBeVisible()

  // Tokens liegen in HttpOnly-Cookies: JavaScript sieht keine Anmelde-Cookies.
  const visibleCookies = await page.evaluate(() => document.cookie)
  expect(visibleCookies).not.toContain('athena_at')
  expect(visibleCookies).not.toContain('athena_rt')

  // Die Anmeldung übersteht ein Neuladen.
  await page.reload()
  await waitForHydration(page)
  await expect(page.getByRole('heading', { level: 1, name: 'My account' })).toBeVisible()

  await page.getByRole('main').getByRole('button', { name: 'Sign out', exact: true }).click()
  await expect(page).toHaveURL(/\/login$/)

  // Danach ist der geschützte Bereich wieder gesperrt.
  await open(page, '/account')
  await expect(page).toHaveURL(/\/login\?redirect=(%2F|\/)account$/)
})

test('A wrong password shows a generic error message', async ({ page }) => {
  const user = uniqueUser()
  await register(page, user)
  await confirm(page, user)

  await login(page, user, 'falsches-passwort-xyz')

  await expect(page.getByRole('alert')).toContainText('Sign-in failed')
  await expect(page).toHaveURL(/\/login/)
})

test('A duplicate username is reported at the field', async ({ page }) => {
  const first = uniqueUser()
  await register(page, first)

  const second = { ...uniqueUser(), username: first.username }
  await open(page, '/login')
  const form = page.getByRole('region', { name: 'Create account' })
  await form.getByLabel('Artist name').fill(second.name)
  await form.getByLabel('Username').fill(second.username)
  await form.getByLabel('Email address').fill(second.email)
  await form.getByLabel('Password', { exact: true }).fill(password)
  await form.getByRole('checkbox').check()
  await form.getByRole('button', { name: 'Register' }).click()

  await expect(form.getByText('This username is already taken.')).toBeVisible()
  await expect(form.getByLabel('Username')).toHaveAttribute('aria-invalid', 'true')
})

for (const theme of ['dark', 'light'] as const) {
  test(`Sign-in, register and forgot-password pages are accessible in ${theme} mode`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)

    for (const path of ['/login', '/forgot-password']) {
      await open(page, path)
      await expect(page.locator('html')).toHaveAttribute('data-theme', theme)
      await expect(page.getByRole('link', { name: 'Register' }).first()).toBeVisible() // Header nach Hydration

      const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()
      expect(results.violations, `${path} (${theme})`).toEqual([])
    }
  })

  test(`The account page is accessible in ${theme} mode`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    const user = uniqueUser()
    await register(page, user)
    await confirm(page, user)
    await login(page, user)
    await expect(page.getByRole('heading', { level: 1, name: 'My account' })).toBeVisible()
    await expect(page.getByText('This device')).toBeVisible()

    const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()
    expect(results.violations).toEqual([])
  })
}
