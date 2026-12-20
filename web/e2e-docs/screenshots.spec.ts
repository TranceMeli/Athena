import { test, type Page } from '@playwright/test'
import { apiPost, apiUploadImage, signedInUser, uniqueUser } from '../e2e/accounts'
import { open } from '../e2e/helpers'

const out = '../docs/screenshots'

/** Screenshot without the Nuxt DevTools badge in the bottom right corner. */
async function shot(page: Page, name: string, fullPage = false) {
  await page.addStyleTag({ content: 'nuxt-error-overlay-badge, devframes-onboard, #nuxt-devtools-anchor { display: none !important }' })
  await page.screenshot({ path: `${out}/${name}.png`, fullPage })
}

// Dark mode is the default look of ATHENA; the display mode follows the system setting.
test.use({ colorScheme: 'dark' })

test('Screenshots for docs/tests.md', async ({ page }) => {
  await open(page, '/')
  await shot(page, 'home')

  await open(page, '/login')
  await shot(page, 'login')

  // A fictitious artist instead of the random test account. The cleanup in docs/tests.md removes it as well;
  // until then username and email are taken and a second run fails at registration.
  const user = await signedInUser(page, { ...uniqueUser(), name: 'Lena Hartmann', username: 'lena-hartmann', email: 'lena.hartmann@example.com' })
  const ids: string[] = []
  for (const [title, discipline] of [['Morning harbour', 'photography'], ['Blue study', 'photography'], ['Night walk', 'photography']] as const) {
    const created = await apiPost<{ work: { id: string } }>(page, '/api/me/works', { title, discipline, visibility: 'public' })
    ids.push(created.body.work.id)
    await apiUploadImage(page, created.body.work.id, 1200, 800)
  }
  await apiPost(page, '/api/me/works', { title: 'Private sketch', discipline: 'photography', visibility: 'private' })

  await open(page, '/account')
  await shot(page, 'account', true)
  await open(page, '/studio')
  await page.getByRole('heading', { name: 'Your content' }).waitFor()
  await shot(page, 'studio-overview')
  await open(page, '/studio/works')
  await shot(page, 'studio-works')
  await open(page, '/studio/works/new')
  await shot(page, 'upload-wizard')
  await open(page, '/studio/inbox')
  await shot(page, 'studio-inbox')
  await open(page, `/@${user.username}`)
  await shot(page, 'profile')
  await open(page, '/')
  await shot(page, 'discover')
  await open(page, '/preferences')
  await shot(page, 'preferences')
})
