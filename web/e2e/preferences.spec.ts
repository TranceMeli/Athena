import AxeBuilder from '@axe-core/playwright'
import { expect, test } from '@playwright/test'
import { open, waitForHydration } from './helpers'

test('The color mode can follow the device or be fixed', async ({ page }) => {
  await open(page, '/preferences')
  const html = page.locator('html')

  await page.getByRole('radio', { name: /^Light/ }).check()
  await expect(html).toHaveAttribute('data-theme', 'light')
  expect(await page.evaluate(() => localStorage.getItem('athena-theme'))).toBe('light')

  await page.reload()
  await waitForHydration(page)
  await expect(html).toHaveAttribute('data-theme', 'light')
  await expect(page.getByRole('radio', { name: /^Light/ })).toBeChecked()

  await page.getByRole('radio', { name: /^Match my device/ }).check()
  expect(await page.evaluate(() => localStorage.getItem('athena-theme'))).toBeNull()
})

test('Reduced motion, text size and contrast apply to the whole page and survive a reload', async ({ page }) => {
  await open(page, '/preferences')
  const html = page.locator('html')
  const baseSize = await html.evaluate(el => parseFloat(getComputedStyle(el).fontSize))

  await page.getByRole('checkbox', { name: /Reduce motion/ }).check()
  await page.getByLabel('Text size').selectOption('large')
  await page.getByRole('checkbox', { name: /Higher contrast/ }).check()

  await expect(html).toHaveAttribute('data-motion', 'reduce')
  await expect(html).toHaveAttribute('data-text-size', 'large')
  await expect(html).toHaveAttribute('data-contrast', 'high')
  expect(await html.evaluate(el => parseFloat(getComputedStyle(el).fontSize))).toBeCloseTo(baseSize * 1.125)

  // Bleibt nach dem Neuladen (und wird schon vor dem ersten Zeichnen gesetzt, ohne Flackern).
  await page.reload()
  await expect(html).toHaveAttribute('data-motion', 'reduce')
  await expect(html).toHaveAttribute('data-text-size', 'large')
  await waitForHydration(page)
  await expect(page.getByLabel('Text size')).toHaveValue('large')

  await page.getByRole('button', { name: 'Reset to defaults' }).click()
  await expect(html).not.toHaveAttribute('data-motion', /.+/)
  await expect(html).not.toHaveAttribute('data-text-size', /.+/)
  await expect(html).not.toHaveAttribute('data-contrast', /.+/)
})

test('The settings page is linked from the footer', async ({ page }) => {
  await open(page, '/')

  await page.getByRole('navigation', { name: 'Legal' }).getByRole('link', { name: 'Display settings' }).click()

  await expect(page.getByRole('heading', { level: 1, name: 'Display settings' })).toBeVisible()
})

for (const theme of ['dark', 'light'] as const) {
  test(`The settings page is accessible in ${theme} mode, also with high contrast and large text`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    await open(page, '/preferences')
    const check = () => new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()

    expect((await check()).violations).toEqual([])

    await page.getByRole('checkbox', { name: /Higher contrast/ }).check()
    await page.getByLabel('Text size').selectOption('xlarge')
    expect((await check()).violations).toEqual([])
  })
}
