import { expect, type Page } from '@playwright/test'

/** Wartet, bis die Seite im Browser fertig hydriert ist (Eingaben und Klicks wirken dann sicher). */
export async function waitForHydration(page: Page) {
  await expect(page.locator('html')).toHaveAttribute('data-hydrated', 'true')
}

/** Seite oeffnen und auf die Hydration warten. */
export async function open(page: Page, path: string) {
  await page.goto(path)
  await waitForHydration(page)
}
