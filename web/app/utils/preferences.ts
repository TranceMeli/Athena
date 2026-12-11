/** Display preferences (accessibility). Stored only in the browser (localStorage), never on the server. */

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

/** Reads stored preferences; damaged or foreign values result in the defaults. */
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

/** Stored mode choice: nothing stored means "like the device". */
export function themeModeFromStored(stored: string | null | undefined): ThemeMode {
  return stored === 'light' || stored === 'dark' ? stored : 'system'
}

/** Attributes on the <html> element (CSS in base.scss reacts to them). Default values set no attribute. */
export function preferenceAttributes(prefs: Preferences): Record<string, string | null> {
  return {
    'data-motion': prefs.reduceMotion ? 'reduce' : null,
    'data-text-size': prefs.textSize === 'default' ? null : prefs.textSize,
    'data-contrast': prefs.highContrast ? 'high' : null
  }
}
