import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'
import { apiPost, password, signedInUser } from './accounts'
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
  const submit = page.getByRole('button', { name: 'Delete my account permanently' })
  await expect(submit).toBeDisabled()
  await page.getByLabel('Your password').fill('not-the-right-password')
  await page.getByLabel('I understand that this cannot be undone.').check()
  await submit.click()
  await expect(page.getByText('Your current password is incorrect.')).toBeVisible()
  await expect(page).toHaveURL(/\/account$/)

  await page.getByLabel('Your password').fill(password)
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
