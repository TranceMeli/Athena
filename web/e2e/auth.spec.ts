import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'
import { confirm, login, password, register, uniqueUser } from './accounts'
import { open, waitForHydration } from './helpers'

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
