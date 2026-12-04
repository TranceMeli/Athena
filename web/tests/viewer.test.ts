import { describe, expect, it } from 'vitest'
import { MAX_SCALE, MIN_SCALE, clampScale, percent, pinchScale, toggleScale, zoomIn, zoomOut } from '../app/utils/viewer'
import { coverRatio, discoverApiQuery, filtersFromQuery, filtersToQuery, licenseUrl } from '../app/utils/works'

describe('viewer zoom', () => {
  it('stays between the limits', () => {
    expect(clampScale(0.2)).toBe(MIN_SCALE)
    expect(clampScale(99)).toBe(MAX_SCALE)
    expect(clampScale(Number.NaN)).toBe(MIN_SCALE)
  })

  it('zooms in and out in steps and never beyond the limits', () => {
    expect(zoomIn(1)).toBe(1.25)
    expect(zoomOut(1.25)).toBe(1)
    expect(zoomOut(1)).toBe(1)
    let scale = 1
    for (let i = 0; i < 20; i++) scale = zoomIn(scale)
    expect(scale).toBe(MAX_SCALE)
  })

  it('scales with the distance of two fingers', () => {
    expect(pinchScale(1, 100, 200)).toBe(2)
    expect(pinchScale(2, 200, 100)).toBe(1)
    expect(pinchScale(1, 100, 1000)).toBe(MAX_SCALE)
    expect(pinchScale(1.5, 0, 50)).toBe(1.5)
  })

  it('toggles between fit and double size', () => {
    expect(toggleScale(1)).toBe(2)
    expect(toggleScale(2)).toBe(1)
    expect(toggleScale(1.25)).toBe(1)
  })

  it('shows the zoom level as percent', () => {
    expect(percent(1.25)).toBe(125)
  })
})

describe('discover filters', () => {
  it('reads valid values from the address and ignores the rest', () => {
    expect(filtersFromQuery({ discipline: 'photography', year: '2024', q: ' night ', sort: 'oldest' }))
      .toEqual({ discipline: 'photography', year: '2024', q: 'night', sort: 'oldest' })
    expect(filtersFromQuery({ discipline: 'Bad Value!', year: '24', sort: 'x', q: ['a'] }))
      .toEqual({ discipline: '', year: '', q: '', sort: 'newest' })
  })

  it('writes only set filters back to the address', () => {
    expect(filtersToQuery({ discipline: '', year: '', q: '', sort: 'newest' })).toEqual({})
    expect(filtersToQuery({ discipline: 'writing', year: '2023', q: 'x', sort: 'oldest' }))
      .toEqual({ discipline: 'writing', year: '2023', q: 'x', sort: 'oldest' })
  })

  it('builds the API query with paging', () => {
    const filters = { discipline: 'photography', year: '', q: 'a b', sort: 'newest' as const }
    expect(discoverApiQuery(filters)).toBe('discipline=photography&q=a+b&limit=24')
    expect(discoverApiQuery(filters, 24, 12)).toBe('discipline=photography&q=a+b&limit=12&offset=24')
  })
})

describe('cover ratio and license', () => {
  it('uses the real aspect ratio of the cover, 4:3 without one', () => {
    const cover = { id: '1', altText: null, image: { id: 'a', variants: { m: { url: 'x', width: 960, height: 480 } } } }
    expect(coverRatio(cover)).toBe(2)
    expect(coverRatio(null)).toBeCloseTo(4 / 3)
  })

  it('links Creative Commons licenses but not "all rights reserved"', () => {
    expect(licenseUrl('all-rights-reserved')).toBeNull()
    expect(licenseUrl('cc-by-nc')).toBe('https://creativecommons.org/licenses/by-nc/4.0/')
    expect(licenseUrl('unknown')).toBeNull()
  })
})
