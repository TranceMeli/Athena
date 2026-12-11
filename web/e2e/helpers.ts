import { expect, type Page } from '@playwright/test'

/** Waits until the page is fully hydrated in the browser (input and clicks then take effect reliably). */
export async function waitForHydration(page: Page) {
  await expect(page.locator('html')).toHaveAttribute('data-hydrated', 'true')
}

/** Open a page and wait for hydration. */
export async function open(page: Page, path: string) {
  await page.goto(path)
  await waitForHydration(page)
  // The Nuxt development badge ("1 warning") sits at the bottom right above footer links and catches clicks there.
  await page.addStyleTag({ content: 'nuxt-error-overlay-badge, devframes-onboard { display: none !important }' })
}
