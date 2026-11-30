// @vitest-environment node
import { readFileSync } from 'node:fs'
import { resolve } from 'node:path'
import { describe, expect, it } from 'vitest'

// Tests laufen aus dem Verzeichnis web/.
const css = readFileSync(resolve(process.cwd(), 'app/assets/styles/tokens.css'), 'utf8')

type Tokens = Record<string, string>

function parseBlock(selectorPattern: RegExp): Tokens {
  const match = css.match(selectorPattern)
  if (!match?.[1]) {
    throw new Error(`Block nicht gefunden: ${selectorPattern}`)
  }
  const tokens: Tokens = {}
  for (const [, name, value] of match[1].matchAll(/--([\w-]+):\s*([^;]+);/g)) {
    tokens[name!] = value!.trim()
  }
  return tokens
}

const dark = parseBlock(/:root,\s*:root\[data-theme="dark"\]\s*\{([^}]*)\}/)
const light = parseBlock(/:root\[data-theme="light"\]\s*\{([^}]*)\}/)

function channel(hex: string, start: number): number {
  const c = Number.parseInt(hex.slice(start, start + 2), 16) / 255
  return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4
}

function normalize(hex: string): string {
  const h = hex.replace('#', '')
  return h.length === 3 ? [...h].map(c => c + c).join('') : h.slice(0, 6)
}

function luminance(hex: string): number {
  const h = normalize(hex)
  return 0.2126 * channel(h, 0) + 0.7152 * channel(h, 2) + 0.0722 * channel(h, 4)
}

function contrast(a: string, b: string): number {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x) as [number, number]
  return (hi + 0.05) / (lo + 0.05)
}

describe('design tokens', () => {
  it('defines the same token names in dark and light', () => {
    const colorKeys = (t: Tokens) => Object.keys(t).filter(k => k !== 'color-scheme').sort()
    expect(colorKeys(light)).toEqual(colorKeys(dark))
  })

  const themes: Array<[string, Tokens]> = [['dark', dark], ['light', light]]

  describe.each(themes)('%s mode', (_name, t) => {
    const textPairs: Array<[string, string, number]> = [
      ['text', 'bg', 4.5],
      ['text2', 'surface', 4.5],
      ['text2', 'bg', 4.5],
      ['muted', 'bg', 4.5],
      ['muted', 'surface2', 4.5],
      ['muted2', 'surface', 4.5],
      ['muted2', 'surface2', 4.5],
      ['accent-text', 'bg', 4.5],
      ['accent-text', 'surface', 4.5],
      ['on-accent', 'accent', 4.5],
      ['danger-text', 'bg', 4.5],
      ['danger-text', 'surface', 4.5],
      ['danger-text', 'surface2', 4.5],
      ['accent-text', 'surface2', 4.5],
      ['ok-text', 'ok-bg', 4.5],
      ['ok-text', 'ok-bg', 4.5],
      ['warn-text', 'warn-bg', 4.5],
      ['text', 'chip-selected', 4.5]
    ]

    it.each(textPairs)('%s on %s reaches %s:1', (fg, bg, min) => {
      expect(contrast(t[fg]!, t[bg]!)).toBeGreaterThanOrEqual(min)
    })

    it('input border reaches 3:1 on the surface (WCAG 1.4.11)', () => {
      expect(contrast(t['input-line']!, t.surface!)).toBeGreaterThanOrEqual(3)
    })
  })
})
