import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Page } from '@playwright/test'
import { pngBuffer, signedInUser } from './accounts'
import { open, waitForHydration } from './helpers'

/** Legt im Studio ein neues Werk an und wartet, bis die Bearbeitungsseite mit Bildern offen ist. */
async function createWork(page: Page, title: string) {
  await open(page, '/studio/works')
  await page.getByRole('link', { name: 'New work' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'New work' })).toBeVisible()
  await waitForHydration(page)

  await page.getByLabel('Title').fill(title)
  await page.getByLabel('Description', { exact: true }).fill('Night photographs.\nShot on film.')
  await page.getByLabel('Discipline').selectOption({ label: 'Photography' })
  await page.getByLabel('Year').fill('2024')
  await page.getByLabel('Medium or technique').fill('35 mm film')
  await page.getByLabel('Tags').fill('night, city')
  await page.getByRole('button', { name: 'Save work' }).click()

  await expect(page.getByRole('heading', { level: 1, name: 'Edit work' })).toBeVisible()
  await expect(page.getByText('Your work has been saved.')).toBeVisible()
}

async function addImage(page: Page, alt?: string) {
  await page.getByLabel('Add images').setInputFiles({ name: 'work.png', mimeType: 'image/png', buffer: pngBuffer(900, 600) })
  await expect(page.getByText('1 image uploaded.')).toBeVisible()
  if (alt) {
    await page.getByLabel('Image description').fill(alt)
    await page.getByRole('button', { name: 'Save description' }).click()
    await expect(page.getByText('Description saved.')).toBeVisible()
  }
}

async function save(page: Page) {
  await page.getByRole('button', { name: 'Save work' }).click()
  await expect(page.getByText('Your work has been saved.')).toBeVisible()
}

test('Create a work with an image, publish it and see it on the public pages', async ({ page, browser }) => {
  const user = await signedInUser(page)
  await createWork(page, 'Blue Hour')
  await addImage(page, 'A blue street at dusk')

  // Entwurf: Besucher sehen nichts.
  const visitor = await (await browser.newContext()).newPage()
  const draftResponse = await visitor.goto(`/@${user.username}/blue-hour`)
  expect(draftResponse?.status()).toBe(404)

  await page.getByRole('radio', { name: /^Public/ }).check()
  await save(page)
  await expect(page.getByText('Public', { exact: true }).first()).toBeVisible()

  await page.getByRole('link', { name: 'View public page' }).click()
  await expect(page).toHaveURL(new RegExp(`/@${user.username}/blue-hour$`))
  await expect(page.getByRole('heading', { level: 1, name: 'Blue Hour' })).toBeVisible()
  await expect(page.getByText('Night photographs.')).toBeVisible()
  await expect(page.getByText('35 mm film')).toBeVisible()
  const image = page.getByRole('img', { name: 'A blue street at dusk' })
  await expect(image).toBeVisible()
  expect(await image.evaluate((img: HTMLImageElement) => img.complete && img.naturalWidth > 0)).toBe(true)

  // Ein Besucher sieht das Werk serverseitig gerendert, mit Vorschau-Angaben.
  const response = await visitor.goto(`/@${user.username}/blue-hour`)
  expect(response?.status()).toBe(200)
  await expect(visitor).toHaveTitle(/^Blue Hour – E2E .+ – ATHENA$/)
  await expect(visitor.locator('meta[property="og:type"]')).toHaveAttribute('content', 'article')
  await expect(visitor.locator('meta[property="og:image"]')).toHaveAttribute('content', /\/api\/media\/profiles\/.+\.webp$/)

  // Und auf dem Profil als Kachel.
  await visitor.goto(`/@${user.username}`)
  await waitForHydration(visitor)
  await visitor.getByRole('link', { name: /Blue Hour/ }).click()
  await expect(visitor).toHaveURL(new RegExp(`/@${user.username}/blue-hour$`))
  await visitor.close()
})

test('The viewer zooms, switches images and shows license and dimensions', async ({ page }) => {
  const user = await signedInUser(page)
  await createWork(page, 'Zoom Test')
  await page.getByLabel('Add images').setInputFiles([
    { name: 'a.png', mimeType: 'image/png', buffer: pngBuffer(1200, 800) },
    { name: 'b.png', mimeType: 'image/png', buffer: pngBuffer(800, 1200, [160, 60, 90]) }
  ])
  await expect(page.getByText('2 images uploaded.')).toBeVisible()
  await expect(page.getByText('2 images have no description.')).toBeVisible()
  await page.getByLabel('Image description').first().fill('First picture')
  await page.getByRole('button', { name: 'Save description' }).first().click()
  await expect(page.getByText('1 image has no description.')).toBeVisible()

  await page.getByLabel('Dimensions').fill('80 × 60 cm')
  await page.getByLabel('License').selectOption({ label: 'CC BY-NC 4.0' })
  await page.getByRole('radio', { name: /^Public/ }).check()
  await save(page)

  await open(page, `/@${user.username}/zoom-test`)
  await expect(page.getByText('Image 1 of 2', { exact: true }).first()).toBeVisible()
  await expect(page.getByText('80 × 60 cm')).toBeVisible()
  const license = page.getByRole('link', { name: /CC BY-NC 4\.0/ })
  await expect(license).toHaveAttribute('href', 'https://creativecommons.org/licenses/by-nc/4.0/')
  await expect(license).toHaveAttribute('rel', /noopener/)

  // Zoom per Schaltflaeche und Tastatur.
  const level = page.getByRole('status').filter({ hasText: /Zoom \d+%/ })
  await expect(level).toHaveText('Zoom 100%')
  await page.getByRole('button', { name: 'Zoom in' }).click()
  await expect(level).toHaveText('Zoom 125%')
  const stage = page.getByRole('group', { name: /Image 1 of 2/ })
  await stage.focus()
  await page.keyboard.press('+')
  await expect(level).toHaveText('Zoom 156%')
  await page.keyboard.press('0')
  await expect(level).toHaveText('Zoom 100%')
  await stage.dblclick()
  await expect(level).toHaveText('Zoom 200%')
  await page.getByRole('button', { name: 'Fit to screen' }).click()
  await expect(level).toHaveText('Zoom 100%')

  // Die Beschreibung steht auch als Text da.
  await page.getByText('Image description', { exact: true }).click()
  await expect(page.getByText('First picture', { exact: true }).last()).toBeVisible()

  // Wechsel per Vorschaubild und per Pfeiltaste.
  await page.getByRole('button', { name: 'Show image 2 of 2' }).click()
  await expect(page.getByText('Image 2 of 2', { exact: true }).first()).toBeVisible()
  await page.getByRole('group', { name: /Image 2 of 2/ }).focus()
  await page.keyboard.press('ArrowLeft')
  await expect(page.getByText('Image 1 of 2', { exact: true }).first()).toBeVisible()
})

test('A private link shows a private work and can be revoked', async ({ page, browser }) => {
  const user = await signedInUser(page)
  await createWork(page, 'Secret Sketch')
  await page.getByRole('radio', { name: /^Private/ }).check()
  await save(page)

  await page.getByRole('button', { name: 'Create link' }).click()
  const url = await page.getByLabel('Your link').inputValue()
  expect(url).toMatch(/\/s\/[A-Za-z0-9_-]{43}$/)
  await expect(page.getByText('Link active')).toBeVisible()

  const visitor = await (await browser.newContext()).newPage()
  const shared = await visitor.goto(url)
  expect(shared?.status()).toBe(200)
  await waitForHydration(visitor)
  await expect(visitor.getByRole('heading', { level: 1, name: 'Secret Sketch' })).toBeVisible()
  await expect(visitor.getByText('shared with you through a private link')).toBeVisible()
  await expect(visitor.locator('meta[name="robots"]')).toHaveAttribute('content', /noindex/)
  await expect(visitor.locator('meta[name="referrer"]')).toHaveAttribute('content', 'no-referrer')

  // Auf der normalen Adresse bleibt es unsichtbar.
  const direct = await visitor.goto(`/@${user.username}/secret-sketch`)
  expect(direct?.status()).toBe(404)

  await page.getByRole('button', { name: 'Revoke link' }).click()
  await expect(page.getByText('No link yet.')).toBeVisible()

  const revoked = await visitor.goto(url)
  expect(revoked?.status()).toBe(404)
  await visitor.close()
})

test('Invalid input is reported at the field', async ({ page }) => {
  await signedInUser(page)
  await open(page, '/studio/works/new')

  await page.getByLabel('Title').fill('Something')
  await page.getByLabel('Year').fill('5')
  await page.getByRole('button', { name: 'Save work' }).click()

  await expect(page.getByText('Enter a year between 1000 and')).toBeVisible()
  await expect(page.getByLabel('Year')).toHaveAttribute('aria-invalid', 'true')
})

test('A work can be deleted after a confirmation', async ({ page }) => {
  await signedInUser(page)
  await createWork(page, 'Short Lived')

  await page.getByRole('button', { name: 'Delete this work' }).click()
  await page.getByRole('button', { name: 'Yes, delete it' }).click()

  await expect(page).toHaveURL(/\/studio\/works$/)
  await expect(page.getByText('You have not added any works yet.')).toBeVisible()
})

test('The works studio needs a sign-in', async ({ page }) => {
  await open(page, '/studio/works')

  await expect(page).toHaveURL(/\/login\?redirect=/)
})

for (const theme of ['dark', 'light'] as const) {
  test(`Works pages are accessible in ${theme} mode`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    const user = await signedInUser(page)
    await createWork(page, 'Accessible Work')
    await addImage(page, 'A test picture')
    await page.getByRole('radio', { name: /^Public/ }).check()
    await save(page)
    await page.getByRole('button', { name: 'Create link' }).click()
    await expect(page.getByLabel('Your link')).toBeVisible()

    const editor = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()
    expect(editor.violations, 'editor').toEqual([])

    await open(page, '/studio/works')
    await expect(page.getByText('Accessible Work')).toBeVisible()
    const list = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()
    expect(list.violations, 'list').toEqual([])

    await open(page, `/@${user.username}/accessible-work`)
    await expect(page.getByRole('heading', { level: 1, name: 'Accessible Work' })).toBeVisible()
    const work = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()
    expect(work.violations, 'work page').toEqual([])

    await open(page, `/@${user.username}`)
    await expect(page.getByRole('link', { name: /Accessible Work/ })).toBeVisible()
    const profile = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()
    expect(profile.violations, 'profile with works').toEqual([])
  })
}
