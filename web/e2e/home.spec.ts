import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'
import { open, waitForHydration } from './helpers'

test('The home page is the Discover page', async ({ page }) => {
  await open(page, '/')

  await expect(page.getByRole('heading', { level: 1, name: 'Discover' })).toBeVisible()
  await expect(page.getByRole('group', { name: 'Filter by medium' })).toBeVisible()
})

test('The system status has its own page, linked from the footer', async ({ page }) => {
  await open(page, '/')
  await page.getByRole('navigation', { name: 'Legal' }).getByRole('link', { name: 'System status' }).click()

  await expect(page.getByRole('heading', { level: 1, name: 'System status' })).toBeVisible()
  await expect(page.getByRole('heading', { level: 2, name: 'System status' })).toBeVisible()
})

test('The color mode can be toggled and survives a reload', async ({ page }) => {
  await open(page, '/')
  const html = page.locator('html')
  const before = await html.getAttribute('data-theme')

  await page.getByRole('button', { name: 'Toggle color mode' }).click()
  const after = await html.getAttribute('data-theme')
  expect(after).not.toBe(before)

  await page.reload()
  await waitForHydration(page)
  await expect(html).toHaveAttribute('data-theme', after!)
})

for (const theme of ['dark', 'light'] as const) {
  test(`The Discover page passes the axe test in ${theme} mode`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    await open(page, '/')
    await expect(page.locator('html')).toHaveAttribute('data-theme', theme)

    const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()
    expect(results.violations).toEqual([])
  })
}
