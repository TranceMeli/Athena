import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Page } from '@playwright/test'
import { pngBuffer, signedInUser } from './accounts'
import { open, waitForHydration } from './helpers'

/** Fuellt das Profil im Studio: Texte, Disziplinen, ein Link, Avatar und Banner. */
async function fillProfile(page: Page) {
  await page.getByRole('link', { name: 'Studio', exact: true }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Edit profile' })).toBeVisible()
  await waitForHydration(page)

  await page.getByLabel('Artist name').fill('Mira Valen')
  await page.getByLabel('Bio').fill('Painter and sound artist.\nBased in Berlin.')
  await page.getByRole('checkbox', { name: 'Photography' }).check()
  await page.getByRole('checkbox', { name: 'Music and audio' }).check()

  await page.getByRole('button', { name: 'Add link' }).click()
  await page.getByLabel('Label').fill('Website')
  await page.getByLabel('Web address').fill('https://example.com')

  await page.getByLabel('Profile picture').setInputFiles({ name: 'avatar.png', mimeType: 'image/png', buffer: pngBuffer(400, 400) })
  await expect(page.getByText('Image uploaded.')).toBeVisible()
  await expect(page.locator('.images__avatar img')).toBeVisible()
  await page.getByLabel('banner').setInputFiles({ name: 'banner.png', mimeType: 'image/png', buffer: pngBuffer(1600, 800) })
  await expect(page.locator('.images__banner img')).toBeVisible()

  await page.getByRole('button', { name: 'Save profile' }).click()
  await expect(page.getByText('Your profile has been saved.')).toBeVisible()
}

test('Edit the profile in the studio and see it on the public page', async ({ page, browser }) => {
  const user = await signedInUser(page)
  await fillProfile(page)

  await page.getByRole('link', { name: 'View public profile' }).click()
  await expect(page).toHaveURL(new RegExp(`/@${user.username}$`))
  await expect(page.getByRole('heading', { level: 1, name: 'Mira Valen' })).toBeVisible()

  const disciplines = page.getByRole('list', { name: 'Disciplines' })
  // Reihenfolge der Auswahl bleibt erhalten.
  await expect(disciplines.getByRole('listitem')).toHaveText(['Photography', 'Music and audio'])
  await expect(page.getByText('Painter and sound artist.')).toBeVisible()

  // Externe Links oeffnen in neuem Tab, ohne Referrer und mit nofollow.
  const link = page.getByRole('link', { name: /Website/ })
  await expect(link).toHaveAttribute('href', 'https://example.com/')
  await expect(link).toHaveAttribute('target', '_blank')
  await expect(link).toHaveAttribute('rel', /noopener/)
  await expect(link).toHaveAttribute('rel', /nofollow/)

  // Die Bilder sind tatsaechlich geladen (WebP von der API).
  const avatar = page.locator('.profile__avatar img')
  await expect(avatar).toBeVisible()
  expect(await avatar.evaluate((img: HTMLImageElement) => img.complete && img.naturalWidth > 0)).toBe(true)
  const banner = page.locator('.profile__banner img')
  expect(await banner.evaluate((img: HTMLImageElement) => img.complete && img.naturalWidth > 0)).toBe(true)

  // Ein Besucher ohne Anmeldung sieht dieselbe Seite, serverseitig gerendert (Titel und Vorschau-Angaben).
  const visitor = await (await browser.newContext()).newPage()
  const response = await visitor.goto(`/@${user.username}`)
  expect(response?.status()).toBe(200)
  await expect(visitor).toHaveTitle(`Mira Valen (@${user.username}) – ATHENA`)
  await expect(visitor.locator('meta[property="og:title"]')).toHaveAttribute('content', 'Mira Valen')
  await expect(visitor.locator('meta[property="og:type"]')).toHaveAttribute('content', 'profile')
  await expect(visitor.locator('meta[name="description"]')).toHaveAttribute('content', /Painter and sound artist/)
  await expect(visitor.locator('meta[property="og:image"]')).toHaveAttribute('content', /\/api\/media\/profiles\/.+\.webp$/)
  await expect(visitor.getByRole('link', { name: 'Edit profile' })).toHaveCount(0) // nur der Besitzer sieht den Link
  await visitor.close()
})

test('The owner sees an edit link on the public profile', async ({ page }) => {
  const user = await signedInUser(page)

  await open(page, `/@${user.username}`)

  await expect(page.getByRole('link', { name: 'Edit profile' })).toBeVisible()
})

test('Invalid input is reported at the field', async ({ page }) => {
  await signedInUser(page)
  await page.getByRole('link', { name: 'Studio', exact: true }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Edit profile' })).toBeVisible()
  await waitForHydration(page)

  await page.getByRole('button', { name: 'Add link' }).click()
  await page.getByLabel('Label').fill('Plain http')
  await page.getByLabel('Web address').fill('http://example.com')
  await page.getByRole('button', { name: 'Save profile' }).click()

  await expect(page.getByText('Enter a valid https:// web address.')).toBeVisible()
  await expect(page.getByLabel('Web address')).toHaveAttribute('aria-invalid', 'true')
  await expect(page.getByRole('alert').first()).toContainText('Please check your input.')
})

test('Files that are not images are rejected', async ({ page }) => {
  await signedInUser(page)
  await page.getByRole('link', { name: 'Studio', exact: true }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Edit profile' })).toBeVisible()
  await waitForHydration(page)

  await page.getByLabel('Profile picture').setInputFiles({
    name: 'evil.png', mimeType: 'image/png', buffer: Buffer.from('<script>alert(1)</script>')
  })

  await expect(page.getByRole('alert')).toContainText('Only JPEG, PNG and WebP images are supported.')
})

test('An image can be removed again', async ({ page }) => {
  await signedInUser(page)
  await page.getByRole('link', { name: 'Studio', exact: true }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Edit profile' })).toBeVisible()
  await waitForHydration(page)

  await page.getByLabel('Profile picture').setInputFiles({ name: 'a.png', mimeType: 'image/png', buffer: pngBuffer(300, 300) })
  await expect(page.getByText('Image uploaded.')).toBeVisible()
  await page.getByRole('button', { name: 'Remove profile picture' }).click()

  await expect(page.getByText('Image removed.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Remove profile picture' })).toHaveCount(0)
  await expect(page.getByText('Choose profile picture')).toBeVisible()
})

test('An unknown profile shows the not-found page with status 404', async ({ page }) => {
  const response = await page.goto('/@no-such-user-xyz')

  expect(response?.status()).toBe(404)
  await expect(page.getByRole('heading', { level: 1, name: 'Page not found' })).toBeVisible()
  await waitForHydration(page)
  await page.getByRole('button', { name: 'Back to the home page' }).click()
  await expect(page).toHaveURL(/\/$/)
})

test('The studio needs a sign-in', async ({ page }) => {
  await open(page, '/studio/profile')

  await expect(page).toHaveURL(/\/login\?redirect=(%2F|\/)studio(%2F|\/)profile$/)
})

test('The footer links to the legal pages on every page', async ({ page }) => {
  await open(page, '/')
  const legal = page.getByRole('navigation', { name: 'Legal' })

  for (const name of ['Imprint', 'Privacy policy', 'Terms of use']) {
    await expect(legal.getByRole('link', { name })).toBeVisible()
  }

  await legal.getByRole('link', { name: 'Imprint' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Imprint' })).toBeVisible()
})

for (const theme of ['dark', 'light'] as const) {
  test(`Public profile and studio are accessible in ${theme} mode`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    const user = await signedInUser(page)
    await fillProfile(page)

    const studio = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()
    expect(studio.violations, 'studio').toEqual([])

    await open(page, `/@${user.username}`)
    await expect(page.getByRole('heading', { level: 1, name: 'Mira Valen' })).toBeVisible()
    const profile = await new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze()
    expect(profile.violations, 'public profile').toEqual([])
  })
}
