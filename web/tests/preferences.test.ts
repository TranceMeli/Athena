import { describe, expect, it } from 'vitest'
import {
  DEFAULT_PREFERENCES,
  parsePreferences,
  preferenceAttributes,
  serializePreferences,
  themeModeFromStored
} from '../app/utils/preferences'

describe('preferences', () => {
  it('falls back to the defaults for missing, broken or foreign values', () => {
    expect(parsePreferences(null)).toEqual(DEFAULT_PREFERENCES)
    expect(parsePreferences('')).toEqual(DEFAULT_PREFERENCES)
    expect(parsePreferences('{not json')).toEqual(DEFAULT_PREFERENCES)
    expect(parsePreferences('{"textSize":"huge","reduceMotion":"yes"}')).toEqual(DEFAULT_PREFERENCES)
  })

  it('round-trips valid values', () => {
    const prefs = { reduceMotion: true, textSize: 'large' as const, highContrast: true }
    expect(parsePreferences(serializePreferences(prefs))).toEqual(prefs)
  })

  it('sets attributes only for non-default values', () => {
    expect(preferenceAttributes(DEFAULT_PREFERENCES)).toEqual({ 'data-motion': null, 'data-text-size': null, 'data-contrast': null })
    expect(preferenceAttributes({ reduceMotion: true, textSize: 'xlarge', highContrast: true }))
      .toEqual({ 'data-motion': 'reduce', 'data-text-size': 'xlarge', 'data-contrast': 'high' })
  })

  it('treats a missing stored theme as "match my device"', () => {
    expect(themeModeFromStored(null)).toBe('system')
    expect(themeModeFromStored('light')).toBe('light')
    expect(themeModeFromStored('dark')).toBe('dark')
    expect(themeModeFromStored('purple')).toBe('system')
  })
})
