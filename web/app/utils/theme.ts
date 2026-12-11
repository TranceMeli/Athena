export type Theme = 'dark' | 'light'

export const THEME_STORAGE_KEY = 'athena-theme'

/**
 * Determines the mode: a stored choice takes precedence, otherwise the system setting,
 * otherwise dark (default design). Must match the boot script in nuxt.config.ts.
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
