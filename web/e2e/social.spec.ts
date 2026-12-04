import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Browser, type Page } from '@playwright/test'
import { apiPost, apiPut, signedInUser } from './accounts'
import { open } from './helpers'

interface Created { work: { id: string, slug: string } }
interface CreatedCollection { collection: { id: string, slug: string } }

/** Ein zweiter Nutzer in einem eigenen Browser-Kontext. */
async function secondUser(browser: Browser) {
  const page = await (await browser.newContext()).newPage()
  const user = await signedInUser(page)
  return { page, user }
}

async function publishWork(page: Page, title: string): Promise<{ id: string, slug: string }> {
  const r = await apiPost<Created>(page, '/api/me/works', { title, discipline: 'photography', visibility: 'public' })
  expect(r.status).toBe(201)
  return r.body.work
}

test('A work can be favorited and shows up on the favorites page', async ({ page, browser }) => {
  const artist = await signedInUser(page)
  const piece = await publishWork(page, 'Lovely piece')
  const fan = await secondUser(browser)

  await open(fan.page, `/@${artist.username}/${piece.slug}`)
  const favorite = fan.page.getByRole('button', { name: 'Favorite Lovely piece' })
  await expect(favorite).toBeVisible()
  await expect(favorite).toHaveAttribute('aria-pressed', 'false')
  await favorite.click()
  await expect(favorite).toHaveAttribute('aria-pressed', 'true')

  // Neu laden: der Zustand kommt vom Server.
  await fan.page.reload()
  await expect(fan.page.getByRole('button', { name: 'Favorite Lovely piece' })).toHaveAttribute('aria-pressed', 'true')

  await fan.page.getByRole('link', { name: 'Favorites', exact: true }).click()
  await expect(fan.page.getByRole('heading', { level: 1, name: 'Favorites' })).toBeVisible()
  await expect(fan.page.getByRole('region', { name: 'Favorite works' }).getByRole('link', { name: /Lovely piece/ })).toBeVisible()

  // Der Kuenstler sieht davon nichts.
  await open(page, '/favorites')
  await expect(page.getByText('No favorite works yet.')).toBeVisible()

  // Entfernen.
  await open(fan.page, `/@${artist.username}/${piece.slug}`)
  await fan.page.getByRole('button', { name: 'Favorite Lovely piece' }).click()
  await expect(fan.page.getByRole('button', { name: 'Favorite Lovely piece' })).toHaveAttribute('aria-pressed', 'false')
  await open(fan.page, '/favorites')
  await expect(fan.page.getByText('No favorite works yet.')).toBeVisible()
  await fan.page.close()
})

test('A collection can be favorited too', async ({ page, browser }) => {
  const artist = await signedInUser(page)
  const piece = await publishWork(page, 'In the set')
  const made = await apiPost<CreatedCollection>(page, '/api/me/collections', { title: 'Lovely set', visibility: 'public' })
  await apiPut(page, `/api/me/collections/${made.body.collection.id}/works`, { workIds: [piece.id] })
  const fan = await secondUser(browser)

  await open(fan.page, `/@${artist.username}/c/${made.body.collection.slug}`)
  await fan.page.getByRole('button', { name: 'Favorite Lovely set' }).click()
  await expect(fan.page.getByRole('button', { name: 'Favorite Lovely set' })).toHaveAttribute('aria-pressed', 'true')

  await open(fan.page, '/favorites')
  await expect(fan.page.getByRole('region', { name: 'Favorite collections and series' }).getByRole('link', { name: /Lovely set/ })).toBeVisible()
  await fan.page.close()
})

test('Visitors without an account are asked to sign in instead', async ({ page, browser }) => {
  const artist = await signedInUser(page)
  const piece = await publishWork(page, 'For everyone')
  const visitor = await (await browser.newContext()).newPage()

  await open(visitor, `/@${artist.username}/${piece.slug}`)
  const link = visitor.getByRole('link', { name: 'Sign in to save' })

  await expect(link).toBeVisible()
  await expect(link).toHaveAttribute('href', /\/login\?redirect=/)
  await visitor.close()
})

test('An artist can be followed, new work shows up and following can be undone', async ({ page, browser }) => {
  const artist = await signedInUser(page)
  const fan = await secondUser(browser)
  await publishWork(page, 'Fresh work')

  await open(fan.page, `/@${artist.username}`)
  const follow = fan.page.getByRole('button', { name: /^Follow/ })
  await expect(follow).toHaveAttribute('aria-pressed', 'false')
  await follow.click()
  await expect(fan.page.getByRole('button', { name: /^Following/ })).toHaveAttribute('aria-pressed', 'true')

  await open(fan.page, '/favorites')
  await expect(fan.page.getByRole('region', { name: 'Artists you follow', exact: true }).getByRole('link', { name: /E2E/ })).toBeVisible()
  await expect(fan.page.getByRole('region', { name: 'New from artists you follow' }).getByRole('link', { name: /Fresh work/ })).toBeVisible()

  // Auf der Seite wieder entfolgen.
  await fan.page.getByRole('region', { name: 'Artists you follow', exact: true }).getByRole('button', { name: /^Following/ }).click()
  await open(fan.page, '/favorites')
  await expect(fan.page.getByText('You do not follow anyone yet.')).toBeVisible()

  // Das eigene Profil hat keinen Folgen-Knopf.
  await open(page, `/@${artist.username}`)
  await expect(page.getByRole('link', { name: 'Edit profile' })).toBeVisible()
  await expect(page.getByRole('button', { name: /^Follow/ })).toHaveCount(0)
  await fan.page.close()
})

test('The favorites page needs a sign-in', async ({ page }) => {
  await open(page, '/favorites')

  await expect(page).toHaveURL(/\/login\?redirect=/)
})

for (const theme of ['dark', 'light'] as const) {
  test(`Favorite and follow controls and the favorites page are accessible in ${theme} mode`, async ({ page, browser }) => {
    const artist = await signedInUser(page)
    const piece = await publishWork(page, 'Accessible favorite')
    const fan = await secondUser(browser)
    await fan.page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    const check = (name: string) => new AxeBuilder({ page: fan.page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze().then(r => expect(r.violations, name).toEqual([]))

    await open(fan.page, `/@${artist.username}/${piece.slug}`)
    await fan.page.getByRole('button', { name: 'Favorite Accessible favorite' }).click()
    await expect(fan.page.getByRole('button', { name: 'Favorite Accessible favorite' })).toHaveAttribute('aria-pressed', 'true')
    await check('work with favorite')

    await open(fan.page, `/@${artist.username}`)
    await fan.page.getByRole('button', { name: /^Follow/ }).click()
    await expect(fan.page.getByRole('button', { name: /^Following/ })).toBeVisible()
    await check('profile with follow')

    await open(fan.page, '/favorites')
    await expect(fan.page.getByRole('region', { name: 'Favorite works' }).getByRole('link', { name: /Accessible favorite/ })).toBeVisible()
    await check('favorites page')
    await fan.page.close()
  })
}
