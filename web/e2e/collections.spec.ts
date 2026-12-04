import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Page } from '@playwright/test'
import { apiPost, apiPut, signedInUser } from './accounts'
import { open, waitForHydration } from './helpers'

interface Created { work: { id: string, slug: string } }
interface CreatedCollection { collection: { id: string, slug: string } }

async function work(page: Page, title: string, visibility = 'public'): Promise<{ id: string, slug: string }> {
  const r = await apiPost<Created>(page, '/api/me/works', { title, discipline: 'photography', year: 2024, visibility })
  expect(r.status).toBe(201)
  return r.body.work
}

async function collection(page: Page, title: string, kind: string, visibility: string, workIds: string[]): Promise<{ id: string, slug: string }> {
  const r = await apiPost<CreatedCollection>(page, '/api/me/collections', { kind, title, description: 'A few evenings.', visibility })
  expect(r.status).toBe(201)
  expect(await apiPut(page, `/api/me/collections/${r.body.collection.id}/works`, { workIds })).toBe(200)
  return r.body.collection
}

test('Create a collection in the studio, add works in order and see it publicly', async ({ page, browser }) => {
  const user = await signedInUser(page)
  const alpha = await work(page, 'Alpha piece')
  await work(page, 'Beta piece')
  await work(page, 'Gamma piece')
  await work(page, 'Secret piece', 'private')

  await open(page, '/studio/collections')
  await expect(page.getByText('You have not created any collections or series yet.')).toBeVisible()
  await page.getByRole('link', { name: 'New collection or series' }).click()
  await waitForHydration(page)
  await page.getByRole('radio', { name: /^Collection/ }).check()
  await page.getByLabel('Title').fill('Night walks')
  await page.getByLabel('Description', { exact: true }).fill('A few evenings in the old town.')
  await page.getByRole('radio', { name: /^Public/ }).check()
  await page.getByRole('button', { name: 'Save', exact: true }).click()
  await expect(page).toHaveURL(/\/studio\/collections\/[0-9a-f-]{36}/)
  await expect(page.getByText('Saved.')).toBeVisible()

  // Werke hinzufuegen und die Reihenfolge aendern.
  await page.getByRole('button', { name: 'Add Alpha piece' }).click()
  await page.getByRole('button', { name: 'Add Beta piece' }).click()
  await page.getByRole('button', { name: 'Add Gamma piece' }).click()
  await page.getByRole('button', { name: 'Add Secret piece' }).click()
  await page.getByRole('button', { name: 'Move Gamma piece up' }).click()
  await expect(page.getByText('Visitors only see the public works.')).toBeVisible()
  await page.getByRole('button', { name: 'Save works' }).click()
  await expect(page.getByText('Works saved.')).toBeVisible()
  await expect(page.getByRole('button', { name: 'Save works' })).toBeDisabled()

  await page.getByRole('link', { name: 'View public page' }).click()
  await expect(page).toHaveURL(new RegExp(`/@${user.username}/c/night-walks$`))
  await expect(page.getByRole('heading', { level: 1, name: 'Night walks' })).toBeVisible()
  const links = page.getByRole('list', { name: 'Works' }).getByRole('link')
  await expect(links).toHaveCount(3) // das private Werk fehlt
  await expect(links.nth(0)).toContainText('Alpha piece')
  await expect(links.nth(1)).toContainText('Gamma piece') // wie sortiert
  await expect(links.nth(2)).toContainText('Beta piece')

  // Ein Besucher sieht dieselbe Seite serverseitig gerendert.
  const visitor = await (await browser.newContext()).newPage()
  const response = await visitor.goto(`/@${user.username}/c/night-walks`)
  expect(response?.status()).toBe(200)
  await expect(visitor).toHaveTitle(/^Night walks – E2E .+ – ATHENA$/)
  await expect(visitor.getByRole('list', { name: 'Works' }).getByRole('link')).toHaveCount(3)

  // Auf dem Profil erscheint sie unter "Collections".
  await visitor.goto(`/@${user.username}`)
  await expect(visitor.getByRole('heading', { level: 2, name: 'Collections' })).toBeVisible()
  await visitor.getByRole('link', { name: /Night walks/ }).click()
  await expect(visitor).toHaveURL(new RegExp(`/c/night-walks$`))
  await visitor.close()
  expect(alpha.slug).toBe('alpha-piece')
})

test('A series shows its position and neighbours on each work and appears on the profile', async ({ page }) => {
  const user = await signedInUser(page)
  const one = await work(page, 'Part one')
  const two = await work(page, 'Part two')
  const three = await work(page, 'Part three')
  const series = await collection(page, 'The series', 'series', 'public', [one.id, two.id, three.id])

  await open(page, `/@${user.username}/${two.slug}`)
  const nav = page.getByRole('navigation', { name: 'Series navigation' })
  await expect(nav).toBeVisible()
  await expect(nav.getByRole('link', { name: 'The series' })).toHaveAttribute('href', `/@${user.username}/c/${series.slug}`)
  await expect(nav.getByText('2 of 3')).toBeVisible()
  await expect(nav.getByRole('link', { name: /Previous in series/ })).toContainText('Part one')

  await nav.getByRole('link', { name: /Next in series/ }).click()
  await expect(page).toHaveURL(new RegExp(`/${three.slug}$`))
  await expect(page.getByRole('heading', { level: 1, name: 'Part three' })).toBeVisible()
  await expect(page.getByRole('navigation', { name: 'Series navigation' }).getByRole('link', { name: /Next in series/ })).toHaveCount(0)

  // Die Serie hat eine eigene Seite mit nummerierten Teilen.
  await page.getByRole('navigation', { name: 'Series navigation' }).getByRole('link', { name: 'The series' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'The series' })).toBeVisible()
  await expect(page.getByText('Part 1')).toBeVisible()
  await expect(page.getByText('Part 3')).toBeVisible()

  await open(page, `/@${user.username}`)
  await expect(page.getByRole('heading', { level: 2, name: 'Projects and series' })).toBeVisible()
})

test('A work can be in only one series', async ({ page }) => {
  await signedInUser(page)
  const piece = await work(page, 'Contested')
  await collection(page, 'First series', 'series', 'draft', [piece.id])
  const second = await apiPost<CreatedCollection>(page, '/api/me/collections', { kind: 'series', title: 'Second series' })

  await open(page, `/studio/collections/${second.body.collection.id}`)
  await page.getByRole('button', { name: 'Add Contested' }).click()
  await page.getByRole('button', { name: 'Save works' }).click()

  await expect(page.getByText(/already in "First series"/)).toBeVisible()
})

test('A private link shows a private collection with its private works and can be revoked', async ({ page, browser }) => {
  const user = await signedInUser(page)
  const open1 = await work(page, 'Open piece')
  const secret = await work(page, 'Secret piece', 'private')
  const created = await collection(page, 'Friends only', 'collection', 'private', [open1.id, secret.id])

  await open(page, `/studio/collections/${created.id}`)
  await page.getByRole('button', { name: 'Create link' }).click()
  const url = await page.getByLabel('Your link').inputValue()
  expect(url).toMatch(/\/sc\/[A-Za-z0-9_-]{43}$/)

  const visitor = await (await browser.newContext()).newPage()
  const shared = await visitor.goto(url)
  expect(shared?.status()).toBe(200)
  await waitForHydration(visitor)
  await expect(visitor.getByRole('heading', { level: 1, name: 'Friends only' })).toBeVisible()
  await expect(visitor.getByText('shared with you through a private link')).toBeVisible()
  await expect(visitor.locator('meta[name="robots"]')).toHaveAttribute('content', /noindex/)
  await expect(visitor.getByRole('list', { name: 'Works' }).getByRole('link')).toHaveCount(2)

  // Das private Werk laesst sich ueber den Link der Sammlung oeffnen, ueber seine normale Adresse nicht.
  await visitor.getByRole('link', { name: /Secret piece/ }).click()
  await expect(visitor.getByRole('heading', { level: 1, name: 'Secret piece' })).toBeVisible()
  await expect(visitor.getByRole('link', { name: 'Collection', exact: true })).toBeVisible()
  expect((await visitor.goto(`/@${user.username}/${secret.slug}`))?.status()).toBe(404)
  expect((await visitor.goto(`/@${user.username}/c/${created.slug}`))?.status()).toBe(404)

  await page.getByRole('button', { name: 'Revoke link' }).click()
  await expect(page.getByText('No link yet.')).toBeVisible()
  expect((await visitor.goto(url))?.status()).toBe(404)
  await visitor.close()
})

test('Up to three highlights come first on the profile', async ({ page }) => {
  const user = await signedInUser(page)
  const a = await work(page, 'Highlight A')
  const b = await work(page, 'Highlight B')
  const c = await work(page, 'Highlight C')
  const d = await work(page, 'Not featured')

  await open(page, `/studio/works/${b.id}`)
  await page.getByRole('checkbox', { name: /Show as a highlight/ }).check()
  await expect(page.getByRole('checkbox', { name: /Show as a highlight/ })).toBeChecked()
  await open(page, `/studio/works/${a.id}`)
  await page.getByRole('checkbox', { name: /Show as a highlight/ }).check()
  await expect(page.getByRole('checkbox', { name: /Show as a highlight/ })).toBeChecked()

  await open(page, `/@${user.username}`)
  const highlights = page.getByRole('region', { name: 'Highlights' })
  await expect(highlights.getByRole('link')).toHaveCount(2)
  await expect(highlights.getByRole('link').nth(0)).toContainText('Highlight B') // zuerst gesetzt, zuerst gezeigt
  await expect(highlights.getByRole('link').nth(1)).toContainText('Highlight A')

  // Ein viertes ist nicht moeglich.
  expect(await apiPut(page, '/api/me/featured', { workIds: [a.id, b.id, c.id] })).toBe(204)
  await open(page, `/studio/works/${d.id}`)
  await page.getByRole('checkbox', { name: /Show as a highlight/ }).click()
  await expect(page.getByText('You already have 3 highlights.')).toBeVisible()
  await expect(page.getByRole('checkbox', { name: /Show as a highlight/ })).not.toBeChecked()
})

for (const theme of ['dark', 'light'] as const) {
  test(`Collection pages and the studio are accessible in ${theme} mode`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    const user = await signedInUser(page)
    const one = await work(page, 'Accessible one')
    const two = await work(page, 'Accessible two')
    const set = await collection(page, 'Accessible set', 'series', 'public', [one.id, two.id])
    await apiPut(page, '/api/me/featured', { workIds: [one.id] })
    const check = (name: string) => new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze().then(r => expect(r.violations, name).toEqual([]))

    await open(page, `/studio/collections/${set.id}`)
    await expect(page.getByRole('heading', { level: 2, name: 'Works' })).toBeVisible()
    await check('studio editor')

    await open(page, '/studio/collections')
    await expect(page.getByText('Accessible set').first()).toBeVisible()
    await check('studio list')

    await open(page, `/@${user.username}/c/${set.slug}`)
    await expect(page.getByRole('heading', { level: 1, name: 'Accessible set' })).toBeVisible()
    await check('collection page')

    await open(page, `/@${user.username}/${two.slug}`)
    await expect(page.getByRole('navigation', { name: 'Series navigation' })).toBeVisible()
    await check('work with series')

    await open(page, `/@${user.username}`)
    await expect(page.getByRole('heading', { level: 2, name: 'Highlights' })).toBeVisible()
    await check('profile with sections')
  })
}
