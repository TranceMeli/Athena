import { describe, expect, it } from 'vitest'
import {
  absoluteUrl,
  excerpt,
  megabytes,
  pickVariant,
  profilePath,
  srcSet,
  type ImageInfo
} from '../app/utils/profile'

const image: ImageInfo = {
  id: 'a',
  variants: {
    l: { url: '/api/media/l.webp', width: 512, height: 512 },
    s: { url: '/api/media/s.webp', width: 96, height: 96 },
    m: { url: '/api/media/m.webp', width: 256, height: 256 }
  }
}

describe('profilePath', () => {
  it('builds the public profile address', () => {
    expect(profilePath('mira')).toBe('/@mira')
  })
})

describe('srcSet', () => {
  it('lists all variants ordered by width', () => {
    expect(srcSet(image)).toBe('/api/media/s.webp 96w, /api/media/m.webp 256w, /api/media/l.webp 512w')
  })

  it('returns undefined without an image', () => {
    expect(srcSet(null)).toBeUndefined()
    expect(srcSet({ id: 'x', variants: {} })).toBeUndefined()
  })
})

describe('pickVariant', () => {
  it('takes the first preferred variant that exists', () => {
    expect(pickVariant(image, ['xl', 'm', 'l'])?.width).toBe(256)
  })

  it('falls back to any variant when none of the preferred ones exist', () => {
    expect(pickVariant(image, ['xl'])).toBeDefined()
  })

  it('returns undefined without an image', () => {
    expect(pickVariant(null, ['m'])).toBeUndefined()
  })
})

describe('excerpt', () => {
  it('collapses whitespace and line breaks', () => {
    expect(excerpt('  Painter\n\nand   sound artist.  ')).toBe('Painter and sound artist.')
  })

  it('leaves short text unchanged', () => {
    expect(excerpt('Short bio')).toBe('Short bio')
  })

  it('shortens at a word boundary and adds an ellipsis', () => {
    const text = 'word '.repeat(100)
    const result = excerpt(text, 40)

    expect(result.length).toBeLessThanOrEqual(40)
    expect(result.endsWith('…')).toBe(true)
    expect(result).not.toMatch(/\s…$/)
  })

  it('handles empty input', () => {
    expect(excerpt(null)).toBe('')
    expect(excerpt(undefined)).toBe('')
    expect(excerpt('   ')).toBe('')
  })
})

describe('absoluteUrl', () => {
  it('prefixes relative paths with the origin', () => {
    expect(absoluteUrl('https://athena.example', '/api/media/x.webp')).toBe('https://athena.example/api/media/x.webp')
    expect(absoluteUrl('https://athena.example/', 'api/media/x.webp')).toBe('https://athena.example/api/media/x.webp')
  })

  it('keeps absolute addresses (e.g. a CDN) untouched', () => {
    expect(absoluteUrl('https://athena.example', 'https://cdn.example/x.webp')).toBe('https://cdn.example/x.webp')
  })
})

describe('megabytes', () => {
  it('converts bytes to whole megabytes', () => {
    expect(megabytes(5 * 1024 * 1024)).toBe(5)
    expect(megabytes(10 * 1024 * 1024)).toBe(10)
  })
})
