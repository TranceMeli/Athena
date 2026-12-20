import { createHmac } from 'node:crypto'
import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'
import { apiPost, login, password, signedInUser } from './accounts'
import { open } from './helpers'

test('The studio overview counts the own content and says that nothing is tracked', async ({ page }) => {
  await signedInUser(page)
  await apiPost(page, '/api/me/works', { title: 'Public one', discipline: 'photography', visibility: 'public' })
  await apiPost(page, '/api/me/works', { title: 'Public two', discipline: 'photography', visibility: 'public' })
  await apiPost(page, '/api/me/works', { title: 'Hidden one', discipline: 'photography', visibility: 'private' })
  await apiPost(page, '/api/me/collections', { title: 'A set', visibility: 'public' })

  await open(page, '/studio')
  await expect(page.getByRole('heading', { level: 1, name: 'Overview' })).toBeVisible()
  await expect(page.getByText('2 public, 0 scheduled, 0 drafts, 1 private')).toBeVisible()
  await expect(page.getByText('ATHENA does not count visits, views or favorites.')).toBeVisible()
  await expect(page.getByRole('link', { name: 'Overview' })).toHaveAttribute('aria-current', 'page')
})

test('The own data can be downloaded as a file', async ({ page }) => {
  const user = await signedInUser(page)
  await apiPost(page, '/api/me/works', { title: 'In the export', discipline: 'photography', visibility: 'public' })

  await open(page, '/account')
  const download = page.waitForEvent('download')
  await page.getByRole('button', { name: 'Download my data' }).click()
  const file = await download
  expect(file.suggestedFilename()).toBe('athena-export.json')
  const content = JSON.parse(await (await import('node:fs/promises')).readFile((await file.path())!, 'utf8'))
  expect(content.account.email).toBe(user.email)
  expect(content.works.works[0].title).toBe('In the export')
})

test('Deleting the account needs the password and a confirmation and removes the profile', async ({ page, browser }) => {
  const user = await signedInUser(page)
  await apiPost(page, '/api/me/works', { title: 'Soon gone', discipline: 'photography', visibility: 'public' })
  const visitor = await (await browser.newContext()).newPage()
  expect((await visitor.goto(`/@${user.username}`))?.status()).toBe(200)

  await open(page, '/account')
  const deleteSection = page.getByRole('region', { name: 'Delete account' })
  const submit = page.getByRole('button', { name: 'Delete my account permanently' })
  await expect(submit).toBeDisabled()
  await deleteSection.getByLabel('Your password').fill('not-the-right-password')
  await page.getByLabel('I understand that this cannot be undone.').check()
  await submit.click()
  await expect(page.getByText('Your current password is incorrect.')).toBeVisible()
  await expect(page).toHaveURL(/\/account$/)

  await deleteSection.getByLabel('Your password').fill(password)
  await submit.click()
  await expect(page).toHaveURL(/\/account-deleted$/)
  await expect(page.getByRole('heading', { level: 1, name: 'Your account was deleted' })).toBeVisible()

  expect((await visitor.goto(`/@${user.username}`))?.status()).toBe(404)
  await visitor.close()

  await open(page, '/login')
  const form = page.getByRole('region', { name: 'Sign in', exact: true })
  await form.getByLabel('Email address').fill(user.email)
  await form.getByLabel('Password').fill(password)
  await form.getByRole('button', { name: 'Sign in' }).click()
  await expect(page.getByRole('alert')).toBeVisible()
})

for (const theme of ['dark', 'light'] as const) {
  test(`The overview and the account page are accessible in ${theme} mode`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    await signedInUser(page)
    const check = (name: string) => new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze().then(r => expect(r.violations, name).toEqual([]))

    await open(page, '/studio')
    await expect(page.getByRole('heading', { level: 2, name: 'Your content' })).toBeVisible()
    await check('overview')

    await open(page, '/account')
    await expect(page.getByRole('heading', { level: 2, name: 'Delete account' })).toBeVisible()
    await check('account')
  })
}

// stepOffset: a code is accepted only once, so the next use takes the following 30-second step
// (the server tolerates a clock that is two steps off).
function totp(base32: string, stepOffset = 0): string {
  const alphabet = 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'
  let bits = ''
  for (const c of base32.replace(/\s/g, '').toUpperCase()) {
    bits += alphabet.indexOf(c).toString(2).padStart(5, '0')
  }
  const key = Buffer.from(bits.match(/.{8}/g)!.map(b => Number.parseInt(b, 2)))
  const counter = Buffer.alloc(8)
  counter.writeBigUInt64BE(BigInt(Math.floor(Date.now() / 30000) + stepOffset))
  const hash = createHmac('sha1', key).update(counter).digest()
  const offset = hash[hash.length - 1]! & 0x0f
  const value = ((hash[offset]! & 0x7f) << 24) | (hash[offset + 1]! << 16) | (hash[offset + 2]! << 8) | hash[offset + 3]!
  return String(value % 1_000_000).padStart(6, '0')
}

test('Two-step verification is set up in the account and then asked for at sign-in', async ({ page }) => {
  const user = await signedInUser(page)
  await open(page, '/account')
  await page.locator('#mfa-setup-password').fill(password)
  await page.getByRole('button', { name: 'Set up two-step verification' }).click()
  const key = (await page.locator('#mfa-title ~ form code').first().textContent())!
  await page.getByLabel('Code').fill(totp(key))
  await page.getByRole('button', { name: 'Turn on' }).click()
  await expect(page.getByText('Save these recovery codes now.')).toBeVisible()
  await expect(page.locator('.account__codes li')).toHaveCount(10)

  await page.getByRole('banner').getByRole('button', { name: 'Sign out' }).click()
  await login(page, user)
  const form = page.getByRole('region', { name: 'Sign in', exact: true })
  await expect(form.getByLabel('Authentication code')).toBeVisible()
  await form.getByLabel('Authentication code').fill(totp(key, 1))
  await form.getByRole('button', { name: 'Sign in' }).click()
  await expect(page).toHaveURL(/\/account/)
})
