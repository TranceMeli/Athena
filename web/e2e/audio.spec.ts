import AxeBuilder from '@axe-core/playwright'
import { expect, test, type Page } from '@playwright/test'
import { pngBuffer, signedInUser, wavBuffer } from './accounts'
import { open, waitForHydration } from './helpers'

/** Legt im Studio ein Audio-Werk an (mit Genre, Credits und Transkript) und laedt eine Datei hoch. */
async function createAudioWork(page: Page, title: string, options: { upload?: boolean } = {}) {
  await open(page, '/studio/works/new')
  await page.getByRole('radio', { name: /^Audio/ }).check()
  await expect(page.getByLabel('Discipline')).toHaveValue('music-audio')
  await page.getByLabel('Title').fill(title)
  await page.getByLabel('Genre', { exact: true }).fill('Ambient')
  await page.getByLabel('Credits', { exact: true }).fill('Written by: Ada Okonkwo\nProduced by: Ada Okonkwo')
  await page.getByLabel('Transcript', { exact: true }).fill('0:00 Waves on wet sand.\n1:10 Seabirds in the distance.')
  await page.getByRole('button', { name: 'Save work' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'Edit work' })).toBeVisible()
  await expect(page.getByText('Your work has been saved.')).toBeVisible()

  if (options.upload !== false) {
    await page.getByLabel('Add audio file').setInputFiles({ name: 'track.wav', mimeType: 'audio/wav', buffer: wavBuffer(2) })
    await expect(page.getByText('Audio file uploaded.')).toBeVisible()
    await expect(page.getByText(/WAV\s+· 0:02/)).toBeVisible()
  }
}

async function publish(page: Page) {
  await page.getByRole('radio', { name: /^Public/ }).check()
  await page.getByRole('button', { name: 'Save work' }).click()
  await expect(page.getByText('Your work has been saved.')).toBeVisible()
}

test('Create an audio work, publish it and play it on the public page', async ({ page }) => {
  const user = await signedInUser(page)
  await createAudioWork(page, 'Low Tide')
  await publish(page)

  await open(page, `/@${user.username}/low-tide`)
  await expect(page.getByRole('heading', { level: 1, name: 'Low Tide' })).toBeVisible()
  await expect(page.getByText('Ambient', { exact: true })).toBeVisible()
  await expect(page.getByRole('heading', { level: 2, name: 'Transcript' })).toBeVisible()
  await expect(page.getByText('Waves on wet sand.')).toBeVisible()
  await expect(page.getByText('Produced by:')).toBeVisible()
  await expect(page.getByRole('link', { name: 'Read the transcript' })).toHaveAttribute('href', '#transcript')

  // Der Player steht still, bis man ihn startet; der Suchregler sagt die Position an.
  const player = page.getByRole('region', { name: 'Audio player for Low Tide' })
  await expect(player.getByRole('button', { name: 'Play' })).toBeVisible()
  const seek = player.getByRole('slider', { name: 'Seek' })
  await expect(seek).toHaveAttribute('aria-valuetext', '0 seconds of 2 seconds')
  await expect(seek).toHaveAttribute('max', '2')

  await player.getByRole('button', { name: 'Play' }).click()
  await expect(player.getByRole('button', { name: 'Pause' })).toBeVisible()
  await player.getByRole('button', { name: 'Pause' }).click()
  await expect(player.getByRole('button', { name: 'Play' })).toBeVisible()

  await player.getByRole('button', { name: 'Mute' }).click()
  await expect(player.getByRole('button', { name: 'Mute' })).toHaveAttribute('aria-pressed', 'true')
  await player.getByLabel('Speed').selectOption('1.5')
  await expect(player.getByLabel('Speed')).toHaveValue('1.5')
})

test('Audio can be previewed from Discover and keeps playing in the mini player', async ({ page }) => {
  const user = await signedInUser(page)
  const title = `Mini ${user.id}`
  await createAudioWork(page, title)
  await publish(page)

  await open(page, `/?q=${user.id}`)
  const play = page.getByRole('button', { name: `Play ${title}` })
  await expect(play).toBeVisible()
  await expect(page.getByRole('region', { name: 'Mini player' })).toHaveCount(0) // nichts startet von selbst

  await play.click()
  const mini = page.getByRole('region', { name: 'Mini player' })
  await expect(mini).toBeVisible()
  await expect(mini.getByRole('link', { name: title })).toHaveAttribute('href', `/@${user.username}/mini-${user.id}`)
  await expect(mini.getByRole('button', { name: 'Pause' })).toBeVisible()

  // Beim Navigieren laeuft die Wiedergabe weiter.
  await page.getByRole('navigation', { name: 'Legal' }).getByRole('link', { name: 'System status' }).click()
  await expect(page.getByRole('heading', { level: 1, name: 'System status' })).toBeVisible()
  await expect(mini.getByRole('button', { name: 'Pause' })).toBeVisible()

  // Auf der Seite des Titels uebernimmt der grosse Player, der Mini-Player verschwindet.
  await mini.getByRole('link', { name: title }).click()
  await expect(page.getByRole('region', { name: 'Mini player' })).toHaveCount(0)
  await expect(page.getByRole('region', { name: `Audio player for ${title}` }).getByRole('button', { name: 'Pause' })).toBeVisible()

  await page.getByRole('navigation', { name: 'Legal' }).getByRole('link', { name: 'System status' }).click()
  await page.getByRole('button', { name: 'Close player' }).click()
  await expect(page.getByRole('region', { name: 'Mini player' })).toHaveCount(0)
})

test('An audio work cannot be published without a file, and files that are not audio are rejected', async ({ page }) => {
  await signedInUser(page)
  await createAudioWork(page, 'Empty Track', { upload: false })

  await page.getByRole('radio', { name: /^Public/ }).check()
  await page.getByRole('button', { name: 'Save work' }).click()
  await expect(page.getByText('Upload the audio file before publishing.')).toBeVisible()

  await page.getByLabel('Add audio file').setInputFiles({ name: 'evil.mp3', mimeType: 'audio/mpeg', buffer: pngBuffer(200, 200) })
  await expect(page.getByRole('alert').filter({ hasText: 'Only MP3 and WAV files are supported.' })).toBeVisible()
})

test('Removing the audio file turns a public work back into a draft', async ({ page }) => {
  const user = await signedInUser(page)
  await createAudioWork(page, 'Going Away')
  await publish(page)

  await page.getByRole('button', { name: 'Remove audio file' }).click()

  await expect(page.getByText('Audio file removed.')).toBeVisible()
  await expect(page.getByRole('radio', { name: /^Draft/ })).toBeChecked()
  const gone = await page.goto(`/@${user.username}/going-away`)
  expect(gone?.status()).toBe(404)
})

for (const theme of ['dark', 'light'] as const) {
  test(`Audio pages and the mini player are accessible in ${theme} mode`, async ({ page }) => {
    await page.addInitScript(value => localStorage.setItem('athena-theme', value), theme)
    const user = await signedInUser(page)
    await createAudioWork(page, 'Accessible Track')
    await publish(page)

    const check = (name: string) => new AxeBuilder({ page }).withTags(['wcag2a', 'wcag2aa', 'wcag22aa']).analyze().then(r => expect(r.violations, name).toEqual([]))

    await check('studio editor')

    await open(page, `/@${user.username}/accessible-track`)
    await expect(page.getByRole('region', { name: 'Audio player for Accessible Track' })).toBeVisible()
    await check('work page')

    await page.getByRole('region', { name: 'Audio player for Accessible Track' }).getByRole('button', { name: 'Play' }).click()
    await page.getByRole('link', { name: 'Discover', exact: true }).first().click()
    await waitForHydration(page)
    await expect(page.getByRole('region', { name: 'Mini player' })).toBeVisible()
    await check('discover with mini player')
  })
}
