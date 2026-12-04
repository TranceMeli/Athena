import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Page } from '@playwright/test'
import { pngBuffer, signedInUser, wavBuffer } from './accounts'
import { open, waitForHydration } from './helpers'

const png = (width: number, height: number, name = 'work.png') => ({ name, mimeType: 'image/png', buffer: pngBuffer(width, height) })

/** Schritt 1: Vorlage waehlen und den Entwurf anlegen. */
async function start(page: Page, template: RegExp) {
  await open(page, '/studio/works/new')
  await expect(page.getByRole('heading', { level: 1, name: 'New work' })).toBeVisible()
  await page.getByRole('radio', { name: template }).check()
  await page.getByRole('button', { name: 'Continue to files' }).click()
  await expect(page).toHaveURL(/step=files/)
  await expect(page).toHaveURL(/work=[0-9a-f-]{36}/)
}

test('Add images, fill in the details and publish through the four steps', async ({ page, browser }) => {
  const user = await signedInUser(page)
  await start(page, /^Painting/)

  // Schritt 2: ohne Dateien geht es nicht weiter.
  const stepper = page.getByRole('navigation', { name: 'Upload steps' })
  await expect(stepper.getByRole('button', { name: /Files/ })).toBeDisabled() // aktueller Schritt
  await expect(page.getByRole('button', { name: 'Continue to details' })).toBeDisabled()
  await expect(page.getByText('Add at least one image to continue.')).toBeVisible()

  await page.locator('input[type="file"]').first().setInputFiles([png(1200, 800, 'overview.png'), png(600, 900, 'detail.png')])
  await expect(page.getByText('2 files uploaded.')).toBeVisible()
  await expect(page.getByRole('progressbar', { name: 'Overall upload progress' })).toHaveAttribute('aria-valuenow', '100')
  await expect(page.getByRole('heading', { name: 'Your images (2 of 10)' })).toBeVisible()

  // Reihenfolge aendern: das zweite Bild wird das Titelbild.
  await page.getByRole('button', { name: 'Move image 2 up' }).click()
  await expect(page.getByText('Order saved.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Move image 1 up' })).toBeDisabled()

  await page.getByRole('button', { name: 'Continue to details' }).click()
  await expect(page.getByRole('heading', { level: 2, name: 'Details' })).toBeVisible()

  // Ohne Titel geht es nicht weiter.
  await page.getByRole('button', { name: 'Continue to visibility' }).click()
  await expect(page.getByText('Give your work a title to continue.')).toBeVisible()

  await page.getByLabel('Title').fill('Salt Fields')
  await page.getByLabel('Description', { exact: true }).fill('Pale salt flats under a low grey sky.')
  await page.getByLabel('Year').fill('2023')
  await page.getByLabel('Technique and materials').fill('Oil on linen')
  await page.getByLabel('Dimensions').fill('80 × 60 cm')
  await page.getByLabel('Tags').fill('landscape, oil')

  // Bildbeschreibungen: eine ausfuellen, die andere bleibt als Hinweis offen.
  await page.getByLabel('Description of the cover image').fill('Pale salt flats, painted in oil')
  await page.getByLabel('Description of the cover image').blur()
  await expect(page.getByText('Good. This is read aloud by screen readers.')).toBeVisible()
  await expect(page.getByText('Add a short description of this image.')).toBeVisible()

  // Die Vorschau zeigt den Titel.
  await expect(page.getByRole('complementary', { name: 'Preview' }).getByRole('heading', { name: 'Salt Fields' })).toBeVisible()

  await page.getByRole('button', { name: 'Continue to visibility' }).click()
  await expect(page.getByRole('heading', { level: 2, name: 'Visibility' })).toBeVisible()
  await expect(page.getByText('1 image has no description.').first()).toBeVisible() // Hinweis, blockiert nicht

  await page.getByLabel('License', { exact: true }).selectOption({ label: 'CC BY-NC 4.0' })
  await page.getByRole('radio', { name: /^Public/ }).check()
  await page.getByRole('button', { name: 'Publish' }).click()

  await expect(page.getByRole('heading', { level: 1, name: 'Your work is saved' })).toBeVisible()
  await expect(page.getByText('It is public now.')).toBeVisible()

  // Der Slug folgt dem Titel, nicht dem Platzhalter des Entwurfs.
  await page.getByRole('link', { name: 'View public page' }).click()
  await expect(page).toHaveURL(new RegExp(`/@${user.username}/salt-fields$`))
  await expect(page.getByRole('heading', { level: 1, name: 'Salt Fields' })).toBeVisible()
  await expect(page.getByText('Oil on linen')).toBeVisible()
  await expect(page.getByText('80 × 60 cm')).toBeVisible()
  await expect(page.getByRole('link', { name: /CC BY-NC 4\.0/ })).toBeVisible()

  const visitor = await (await browser.newContext()).newPage()
  expect((await visitor.goto(`/@${user.username}/salt-fields`))?.status()).toBe(200)
  await visitor.close()
})

test('An audio work with a private link, created in the wizard', async ({ page, browser }) => {
  const user = await signedInUser(page)
  await start(page, /^Music or sound/)

  await expect(page.getByRole('heading', { level: 2, name: 'Audio file' }).first()).toBeVisible()
  await page.getByLabel('Add audio file').setInputFiles({ name: 'track.wav', mimeType: 'audio/wav', buffer: wavBuffer(2) })
  await expect(page.getByText('1 file uploaded.')).toBeVisible()
  await expect(page.getByText(/WAV\s+· 0:02/)).toBeVisible()
  await page.getByRole('button', { name: 'Continue to details' }).click()

  await page.getByLabel('Title').fill('Wizard Track')
  await page.getByLabel('Genre', { exact: true }).fill('Ambient')
  await page.getByLabel('Credits', { exact: true }).fill('Produced by: Ada Okonkwo')
  await page.getByLabel('Transcript', { exact: true }).fill('0:00 Waves on wet sand.')
  await page.getByRole('button', { name: 'Continue to visibility' }).click()

  await page.getByRole('radio', { name: /^Link only/ }).check()
  await page.getByRole('button', { name: 'Create private link' }).click()

  await expect(page.getByRole('heading', { level: 1, name: 'Your work is saved' })).toBeVisible()
  const url = await page.getByLabel('Your link').inputValue()
  expect(url).toMatch(/\/s\/[A-Za-z0-9_-]{43}$/)

  const visitor = await (await browser.newContext()).newPage()
  expect((await visitor.goto(url))?.status()).toBe(200)
  await waitForHydration(visitor)
  await expect(visitor.getByRole('heading', { level: 1, name: 'Wizard Track' })).toBeVisible()
  await expect(visitor.getByRole('region', { name: 'Audio player for Wizard Track' })).toBeVisible()
  // Auf der normalen Adresse bleibt es unsichtbar.
  expect((await visitor.goto(`/@${user.username}/wizard-track`))?.status()).toBe(404)
  await visitor.close()
})

test('A draft can be left and continued later', async ({ page }) => {
  await signedInUser(page)
  await start(page, /^Photography/)
  await page.locator('input[type="file"]').first().setInputFiles(png(800, 600))
  await expect(page.getByText('1 file uploaded.')).toBeVisible()

  await page.getByRole('button', { name: 'Save draft and leave' }).click()
  await expect(page).toHaveURL(/\/studio\/works$/)
  const card = page.getByRole('link', { name: /Untitled work/ })
  await expect(card).toBeVisible()
  await expect(card.getByText('Draft')).toBeVisible()

  const id = (await card.getAttribute('href'))!.split('/').at(-1)!
  await open(page, `/studio/works/new?work=${id}&step=details`)
  await expect(page.getByRole('heading', { level: 2, name: 'Details' })).toBeVisible()
  await expect(page.getByLabel('Title')).toHaveValue('') // der Platzhalter-Titel wird nicht als Titel eingetragen
  await expect(page.getByLabel('Description of the cover image')).toBeVisible()
  await expect(page.getByRole('navigation', { name: 'Upload steps' }).getByRole('button', { name: /Medium/ })).toBeEnabled()
})

test('Unsupported files are reported per file and do not stop the others', async ({ page }) => {
  await signedInUser(page)
  await start(page, /^Photography/)

  await page.locator('input[type="file"]').first().setInputFiles([
    { name: 'animation.gif', mimeType: 'image/gif', buffer: Buffer.from('GIF89a') },
    { name: 'evil.png', mimeType: 'image/png', buffer: Buffer.from('<script>alert(1)</script>') },
    png(500, 400, 'good.png')
  ])

  await expect(page.getByText('This file type is not supported.')).toBeVisible()
  await expect(page.getByText('Only JPEG, PNG and WebP images are supported.')).toBeVisible()
  await expect(page.getByRole('heading', { name: 'Your images (1 of 10)' })).toBeVisible()
  await expect(page.getByText('3 of 3 files done')).toBeVisible()
})

test('The wizard needs a sign-in', async ({ page }) => {
  await open(page, '/studio/works/new')

  await expect(page).toHaveURL(/\/login\?redirect=/)
})

test('Steps cannot be skipped without a draft', async ({ page }) => {
  await signedInUser(page)

  await open(page, '/studio/works/new?step=visibility')

  await expect(page.getByRole('heading', { level: 2, name: 'What are you adding?' })).toBeVisible()
})

for (const theme of ['dark', 'light'] as const) {
  test(`All four steps are accessible in ${theme} mode`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    await signedInUser(page)
    const check = (name: string) => new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze().then(r => expect(r.violations, name).toEqual([]))

    await open(page, '/studio/works/new')
    await check('step 1')
    await page.getByRole('radio', { name: /^Photography/ }).check()
    await page.getByRole('button', { name: 'Continue to files' }).click()
    await page.locator('input[type="file"]').first().setInputFiles([png(900, 600, 'a.png'), png(600, 600, 'b.png')])
    await expect(page.getByText('2 files uploaded.')).toBeVisible()
    await check('step 2')
    await page.getByRole('button', { name: 'Continue to details' }).click()
    await page.getByLabel('Title').fill('Accessible Work')
    await expect(page.getByLabel('Description of the cover image')).toBeVisible()
    await check('step 3')
    await page.getByRole('button', { name: 'Continue to visibility' }).click()
    await expect(page.getByRole('heading', { level: 2, name: 'Visibility' })).toBeVisible()
    await check('step 4')
  })
}
