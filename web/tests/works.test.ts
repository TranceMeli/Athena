import { describe, expect, it } from 'vitest'
import { fromLocalInput, parseTags, sharePath, toLocalInput, workPath, workStatus } from '../app/utils/works'

describe('works utils', () => {
  it('builds public and share paths', () => {
    expect(workPath('mira', 'blue-hour')).toBe('/@mira/blue-hour')
    expect(sharePath('abc')).toBe('/s/abc')
  })

  it('derives the status shown to the owner', () => {
    expect(workStatus({ visibility: 'Public', publishAt: null, isLive: true })).toBe('public')
    expect(workStatus({ visibility: 'Draft', publishAt: '2030-01-01T00:00:00Z', isLive: true })).toBe('public')
    expect(workStatus({ visibility: 'Draft', publishAt: '2030-01-01T00:00:00Z', isLive: false })).toBe('scheduled')
    expect(workStatus({ visibility: 'Draft', publishAt: null, isLive: false })).toBe('draft')
    expect(workStatus({ visibility: 'Private', publishAt: null, isLive: false })).toBe('private')
  })

  it('parses tags: trims, drops empty and duplicates (case-insensitive)', () => {
    expect(parseTags(' night, City ,, night,CITY ,x ')).toEqual(['night', 'City', 'x'])
    expect(parseTags('')).toEqual([])
  })

  it('round-trips a datetime-local value through ISO', () => {
    const iso = fromLocalInput('2030-05-06T14:30')
    expect(iso).toMatch(/^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}\.\d{3}Z$/)
    expect(toLocalInput(iso)).toBe('2030-05-06T14:30')
  })

  it('handles empty and invalid values', () => {
    expect(fromLocalInput('')).toBeNull()
    expect(fromLocalInput('nonsense')).toBeNull()
    expect(toLocalInput(null)).toBe('')
    expect(toLocalInput('nonsense')).toBe('')
  })
})
