/** Anzeige-Einstellungen (Barrierefreiheit). Gespeichert nur im Browser (localStorage), nie auf dem Server. */

export type TextSize = 'default' | 'large' | 'xlarge'
export type ThemeMode = 'system' | 'light' | 'dark'

export interface Preferences {
  reduceMotion: boolean
  textSize: TextSize
  highContrast: boolean
}

export const PREFS_STORAGE_KEY = 'athena-prefs'

export const DEFAULT_PREFERENCES: Preferences = {
  reduceMotion: false,
  textSize: 'default',
  highContrast: false
}

/** Liest gespeicherte Einstellungen; beschaedigte oder fremde Werte ergeben die Standardwerte. */
export function parsePreferences(raw: string | null | undefined): Preferences {
  if (!raw) {
    return { ...DEFAULT_PREFERENCES }
  }
  try {
    const value = JSON.parse(raw) as Partial<Record<keyof Preferences, unknown>>
    return {
      reduceMotion: value.reduceMotion === true,
      textSize: value.textSize === 'large' || value.textSize === 'xlarge' ? value.textSize : 'default',
      highContrast: value.highContrast === true
    }
  } catch {
    return { ...DEFAULT_PREFERENCES }
  }
}

export function serializePreferences(prefs: Preferences): string {
  return JSON.stringify(prefs)
}

/** Gespeicherte Moduswahl: nichts gespeichert heisst "wie das Geraet". */
export function themeModeFromStored(stored: string | null | undefined): ThemeMode {
  return stored === 'light' || stored === 'dark' ? stored : 'system'
}

/** Attribute am <html>-Element (CSS in base.scss reagiert darauf). Standardwerte setzen kein Attribut. */
export function preferenceAttributes(prefs: Preferences): Record<string, string | null> {
  return {
    'data-motion': prefs.reduceMotion ? 'reduce' : null,
    'data-text-size': prefs.textSize === 'default' ? null : prefs.textSize,
    'data-contrast': prefs.highContrast ? 'high' : null
  }
}
