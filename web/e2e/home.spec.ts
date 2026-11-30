import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'
import { open, waitForHydration } from './helpers'

test('Startseite zeigt Titel und Systemstatus', async ({ page }) => {
  await open(page, '/')

  await expect(page.getByRole('heading', { level: 1, name: 'Willkommen bei ATHENA' })).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Systemstatus' })).toBeVisible()
})

test('Farbmodus laesst sich umschalten und bleibt nach Reload erhalten', async ({ page }) => {
  await open(page, '/')
  const html = page.locator('html')
  const before = await html.getAttribute('data-theme')

  await page.getByRole('button', { name: 'Farbmodus wechseln' }).click()
  const after = await html.getAttribute('data-theme')
  expect(after).not.toBe(before)

  await page.reload()
  await waitForHydration(page)
  await expect(html).toHaveAttribute('data-theme', after!)
})

for (const theme of ['dark', 'light'] as const) {
  test(`Startseite besteht den axe-Test im ${theme}-Modus`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    await open(page, '/')
    await expect(page.locator('html')).toHaveAttribute('data-theme', theme)

    const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()
    expect(results.violations).toEqual([])
  })
}
