import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Page } from '@playwright/test'
import { apiPost, apiUploadImage, signedInUser } from './accounts'
import { open } from './helpers'

interface Created { work: { id: string, slug: string } }

/** Legt ein oeffentliches Werk ueber die API an; gibt die Id zurueck. */
async function publish(page: Page, title: string, discipline: string, year: number): Promise<string> {
  const response = await apiPost<Created>(page, '/api/me/works', {
    title, discipline, year, medium: 'Film', visibility: 'public', tags: []
  })
  expect(response.status).toBe(201)
  return response.body.work.id
}

/** Ein Kuenstler mit drei oeffentlichen Werken; alle Titel enthalten die Kennung, damit man danach suchen kann. */
async function artistWithWorks(page: Page) {
  const user = await signedInUser(page)
  const tag = user.id
  const alpha = await publish(page, `Alpha ${tag}`, 'photography', 2023)
  expect(await apiUploadImage(page, alpha, 900, 600)).toBe(201)
  await publish(page, `Beta ${tag}`, 'traditional-art', 2024)
  await publish(page, `Gamma ${tag}`, 'digital-art', 2024)
  return { user, tag }
}

function grid(page: Page) {
  return page.getByRole('list', { name: 'Works' }).getByRole('link')
}

test('Visitors see published work on the Discover page, uncropped', async ({ page, browser }) => {
  const { tag } = await artistWithWorks(page)
  const visitor = await (await browser.newContext()).newPage()

  const response = await visitor.goto(`/?q=${tag}`)
  expect(response?.status()).toBe(200)
  await expect(grid(visitor)).toHaveCount(3)
  // Neueste zuerst.
  await expect(grid(visitor).first()).toContainText(`Gamma ${tag}`)

  // Das Raster schneidet nicht zu: die Kachel hat das Seitenverhaeltnis des Bildes (900 x 600 = 3:2).
  const media = visitor.getByRole('link', { name: new RegExp(`Alpha ${tag}`) }).locator('.work-card__media')
  await expect(media).toHaveAttribute('style', /aspect-ratio:\s*1\.5/)
  await visitor.close()
})

test('Filter by medium, year and search, and reset', async ({ page }) => {
  const { tag } = await artistWithWorks(page)
  await open(page, `/?q=${tag}`)
  await expect(grid(page)).toHaveCount(3)

  const photography = page.getByRole('button', { name: 'Photography', exact: true })
  await photography.click()
  await expect(page).toHaveURL(/discipline=photography/)
  await expect(photography).toHaveAttribute('aria-pressed', 'true')
  await expect(grid(page)).toHaveCount(1)
  await expect(grid(page).first()).toContainText(`Alpha ${tag}`)

  await page.getByRole('button', { name: 'All', exact: true }).click()
  await expect(page).not.toHaveURL(/discipline=/)
  await expect(grid(page)).toHaveCount(3)

  await page.getByLabel('Year').selectOption('2024')
  await expect(page).toHaveURL(/year=2024/)
  await expect(grid(page)).toHaveCount(2)

  await page.getByLabel('Search').fill(`beta ${tag}`)
  await page.getByRole('button', { name: 'Search', exact: true }).click()
  await expect(grid(page)).toHaveCount(1)
  await expect(grid(page).first()).toContainText(`Beta ${tag}`)

  await page.getByRole('button', { name: 'Reset filters' }).click()
  await expect(page).toHaveURL(/\/$/)
})

test('Sorting reverses the order', async ({ page }) => {
  const { tag } = await artistWithWorks(page)
  await open(page, `/?q=${tag}`)

  await page.getByLabel('Sort by').selectOption('oldest')

  await expect(page).toHaveURL(/sort=oldest/)
  await expect(grid(page).first()).toContainText(`Alpha ${tag}`)
})

test('No matches shows a helpful message', async ({ page }) => {
  await open(page, '/?q=zzzz-no-such-work-zzzz')

  await expect(page.getByText('No works match these filters.')).toBeVisible()
})

test('The filters work from the address, before the page is interactive', async ({ page }) => {
  const { tag } = await artistWithWorks(page)

  const response = await page.goto(`/?discipline=digital-art&q=${tag}`)

  expect(response?.status()).toBe(200)
  await expect(grid(page)).toHaveCount(1)
  await expect(page.getByRole('button', { name: 'Digital art and illustration' })).toHaveAttribute('aria-pressed', 'true')
})

for (const theme of ['dark', 'light'] as const) {
  test(`Discover with work is accessible in ${theme} mode`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    const { tag } = await artistWithWorks(page)
    await open(page, `/?q=${tag}`)
    await expect(grid(page)).toHaveCount(3)

    const results = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()
    expect(results.violations).toEqual([])
  })
}

test('The medium buttons form one row; the arrow reveals the media that do not fit', async ({ page }) => {
  await page.setViewportSize({ width: 900, height: 800 })
  await open(page, '/')
  const last = page.getByRole('button', { name: 'Writing and literature', exact: true })
  await expect(last).not.toBeInViewport()
  await page.getByRole('button', { name: 'Show more media' }).click()
  await page.getByRole('button', { name: 'Show more media' }).click().catch(() => undefined)
  await expect(last).toBeInViewport()
  await expect(page.getByRole('button', { name: 'Show previous media' })).toBeVisible()
})
