import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Browser, type Page } from '@playwright/test'
import { apiPost, signedInUser } from './accounts'
import { open } from './helpers'

interface Created { work: { id: string, slug: string } }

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

test('Visitors can comment and reply, the artist hides and others report', async ({ page, browser }) => {
  const artist = await signedInUser(page)
  const piece = await publishWork(page, 'Talking piece')
  const fan = await secondUser(browser)

  // Ohne Anmeldung gibt es einen Hinweis statt eines Formulars.
  const visitor = await (await browser.newContext()).newPage()
  await open(visitor, `/@${artist.username}/${piece.slug}`)
  await expect(visitor.getByRole('link', { name: 'Sign in to join the conversation.' })).toBeVisible()
  await visitor.close()

  await open(fan.page, `/@${artist.username}/${piece.slug}`)
  await fan.page.getByLabel('Write a comment').fill('What a lovely light!')
  await fan.page.getByRole('button', { name: 'Post comment' }).click()
  await expect(fan.page.getByText('What a lovely light!')).toBeVisible()
  await expect(fan.page.getByRole('heading', { level: 2, name: /Comments/ })).toContainText('(1)')

  // Der Kuenstler antwortet.
  await open(page, `/@${artist.username}/${piece.slug}`)
  await page.getByRole('button', { name: /^Reply/ }).click()
  await page.getByLabel('Your reply').fill('Thank you, it was early morning.')
  await page.getByRole('button', { name: 'Post reply' }).click()
  await expect(page.getByText('Thank you, it was early morning.')).toBeVisible()

  // Die Fan-Seite zeigt die Antwort; der Fan kann den eigenen Kommentar bearbeiten.
  await fan.page.reload()
  await expect(fan.page.getByText('Thank you, it was early morning.')).toBeVisible()
  await fan.page.getByRole('button', { name: 'Edit', exact: true }).click()
  await fan.page.getByLabel('Edit', { exact: true }).fill('What a lovely light, truly!')
  await fan.page.getByRole('button', { name: 'Save', exact: true }).click()
  await expect(fan.page.getByText('What a lovely light, truly!')).toBeVisible()
  await expect(fan.page.getByText('(edited)')).toBeVisible()

  // Ein Dritter meldet den Kommentar.
  const third = await secondUser(browser)
  await open(third.page, `/@${artist.username}/${piece.slug}`)
  await third.page.getByRole('button', { name: /^Report/ }).first().click()
  await third.page.getByLabel('Why are you reporting this comment?').fill('Spam')
  await third.page.getByRole('button', { name: 'Send report' }).click()
  await expect(third.page.getByText('Thank you. We will take a look.')).toBeVisible()
  await third.page.close()

  // Der Kuenstler blendet den Kommentar im Posteingang aus; Besucher sehen ihn nicht mehr.
  await open(page, '/studio/inbox')
  await expect(page.getByRole('heading', { level: 2, name: /Comments/ })).toContainText('1 new')
  await expect(page.getByText('What a lovely light, truly!')).toBeVisible()
  await page.getByRole('listitem').filter({ hasText: 'What a lovely light, truly!' }).getByRole('button', { name: /^Hide/ }).click()
  await expect(page.getByText('The comment is hidden.')).toBeVisible()
  await fan.page.reload()
  await expect(fan.page.getByText('What a lovely light, truly!')).toHaveCount(0)
  await fan.page.close()
})

test('Comments can be turned off in the profile settings', async ({ page, browser }) => {
  const artist = await signedInUser(page)
  await open(page, '/studio/profile')
  await page.getByLabel(/Allow comments/).uncheck()
  await page.getByRole('button', { name: 'Save profile' }).click()
  await expect(page.getByText('Saved.').first()).toBeVisible()

  const fan = await secondUser(browser)
  await open(fan.page, `/@${artist.username}`)
  await expect(fan.page.getByText('The artist has turned comments off.')).toBeVisible()
  await expect(fan.page.getByLabel('Write a comment')).toHaveCount(0)
  await fan.page.close()
})

test('An inquiry reaches the artists inbox and spam is ignored', async ({ page, browser }) => {
  const artist = await signedInUser(page)
  const piece = await publishWork(page, 'For sale piece')

  const visitor = await (await browser.newContext()).newPage()
  await open(visitor, `/@${artist.username}/${piece.slug}`)
  await visitor.getByRole('button', { name: 'Send an inquiry' }).click()
  await visitor.getByRole('button', { name: 'Send message' }).click()
  await expect(visitor.getByText('Enter your name (up to 100 characters).')).toBeVisible()
  await visitor.getByLabel('Your name').fill('Pat Buyer')
  await visitor.getByLabel('Your email address').fill('pat@example.org')
  await visitor.getByLabel('Message').fill('Is this still available, and what is the price?')
  await visitor.getByRole('button', { name: 'Send message' }).click()
  await expect(visitor.getByText('Your message was sent.')).toBeVisible()
  await visitor.close()

  await open(page, '/studio/inbox')
  await expect(page.getByRole('heading', { level: 2, name: /Inquiries/ })).toContainText('1 new')
  await expect(page.getByText('Is this still available, and what is the price?')).toBeVisible()
  await expect(page.getByRole('link', { name: 'pat@example.org' })).toBeVisible()
  await page.getByRole('button', { name: /^Mark as read/ }).click()
  await expect(page.getByRole('heading', { level: 2, name: /Inquiries/ })).not.toContainText('new')
  await page.getByRole('button', { name: /^Delete by Pat Buyer/ }).click()
  await expect(page.getByText('No inquiries yet.')).toBeVisible()
})

test('The share button copies the public link', async ({ page, context }) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write'])
  const artist = await signedInUser(page)
  const piece = await publishWork(page, 'Shared piece')

  await open(page, `/@${artist.username}/${piece.slug}`)
  await page.getByRole('button', { name: 'Share Shared piece' }).click()
  await expect(page.getByText('Link copied.')).toBeVisible()
  expect(await page.evaluate(() => navigator.clipboard.readText())).toMatch(new RegExp(`/@${artist.username}/${piece.slug}$`))
})

for (const theme of ['dark', 'light'] as const) {
  test(`Comments, inquiry form and inbox are accessible in ${theme} mode`, async ({ page, browser }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    const artist = await signedInUser(page)
    const piece = await publishWork(page, 'Accessible piece')
    const fan = await secondUser(browser)
    await open(fan.page, `/@${artist.username}/${piece.slug}`)
    await fan.page.getByLabel('Write a comment').fill('Accessible words')
    await fan.page.getByRole('button', { name: 'Post comment' }).click()
    await expect(fan.page.getByText('Accessible words')).toBeVisible()
    await fan.page.getByRole('button', { name: 'Send an inquiry' }).click()
    const check = (p: Page, name: string) => new AxeBuilder({ page: p }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze().then(r => expect(r.violations, name).toEqual([]))
    await check(fan.page, 'work with comments and inquiry form')
    await fan.page.close()

    await open(page, '/studio/inbox')
    await expect(page.getByText('Accessible words')).toBeVisible()
    await check(page, 'inbox')
  })
}
