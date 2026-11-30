import { describe, expect, it } from 'vitest'
import { nextTheme, resolveTheme } from '../app/utils/theme'

describe('resolveTheme', () => {
  it('uses the stored choice first', () => {
    expect(resolveTheme('light', false)).toBe('light')
    expect(resolveTheme('dark', true)).toBe('dark')
  })

  it('falls back to the system preference', () => {
    expect(resolveTheme(null, true)).toBe('light')
    expect(resolveTheme(undefined, false)).toBe('dark')
  })

  it('ignores invalid stored values', () => {
    expect(resolveTheme('blue', false)).toBe('dark')
    expect(resolveTheme('', true)).toBe('light')
  })
})

describe('nextTheme', () => {
  it('toggles between dark and light', () => {
    expect(nextTheme('dark')).toBe('light')
    expect(nextTheme('light')).toBe('dark')
  })
})
