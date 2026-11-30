export type Theme = 'dark' | 'light'

export const THEME_STORAGE_KEY = 'athena-theme'

/**
 * Bestimmt den Modus: gespeicherte Wahl hat Vorrang, sonst die Systemeinstellung,
 * sonst Dunkel (Grunddesign). Muss mit dem Boot-Skript in nuxt.config.ts uebereinstimmen.
 */
export function resolveTheme(stored: string | null | undefined, systemPrefersLight: boolean): Theme {
  if (stored === 'light' || stored === 'dark') {
    return stored
  }
  return systemPrefersLight ? 'light' : 'dark'
}

export function nextTheme(current: Theme): Theme {
  return current === 'dark' ? 'light' : 'dark'
}
