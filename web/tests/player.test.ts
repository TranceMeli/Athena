import { describe, expect, it } from 'vitest'
import { clampTime, trackFromSummary } from '../app/utils/player'
import { creditParts, formatBytes, formatDuration, parseCredits, spokenDuration } from '../app/utils/works'

describe('durations', () => {
  it('formats minutes and hours', () => {
    expect(formatDuration(0)).toBe('0:00')
    expect(formatDuration(252)).toBe('4:12')
    expect(formatDuration(3667)).toBe('1:01:07')
    expect(formatDuration(Number.NaN)).toBe('0:00')
    expect(formatDuration(-5)).toBe('0:00')
  })

  it('speaks durations for screen readers', () => {
    expect(spokenDuration(106)).toBe('1 minute 46 seconds')
    expect(spokenDuration(61)).toBe('1 minute 1 second')
    expect(spokenDuration(3600)).toBe('1 hour')
    expect(spokenDuration(0)).toBe('0 seconds')
  })

  it('formats file sizes', () => {
    expect(formatBytes(512)).toBe('1 KB')
    expect(formatBytes(2 * 1024 * 1024 + 400_000)).toBe('2.4 MB')
  })
})

describe('credits', () => {
  it('splits the input into trimmed lines without empty ones', () => {
    expect(parseCredits(' Written by: Ada \r\n\n  Produced by: Ada\n')).toEqual(['Written by: Ada', 'Produced by: Ada'])
    expect(parseCredits('')).toEqual([])
  })

  it('splits a line into role and name', () => {
    expect(creditParts('Produced by: Ada Okonkwo')).toEqual({ role: 'Produced by', name: 'Ada Okonkwo' })
    expect(creditParts('Ada Okonkwo')).toEqual({ role: null, name: 'Ada Okonkwo' })
    expect(creditParts('Mastering:')).toEqual({ role: null, name: 'Mastering' })
    expect(creditParts('Time 3:45 mix')).toEqual({ role: 'Time 3', name: '45 mix' })
  })
})

describe('player helpers', () => {
  it('keeps seeking inside the track', () => {
    expect(clampTime(-3, 100)).toBe(0)
    expect(clampTime(130, 100)).toBe(100)
    expect(clampTime(42, 100)).toBe(42)
    expect(clampTime(Number.NaN, 100)).toBe(0)
    expect(clampTime(5000, 0)).toBe(5000)
  })

  it('builds a track from a work with audio only', () => {
    const base = { id: 'w1', slug: 's', title: 'Low Tide', discipline: { slug: 'music-audio', nameKey: 'x' }, year: 2025, mediaKind: 'Audio' as const }
    const cover = { id: 'i', altText: 'Waves', image: { id: 'a', variants: { s: { url: '/c-s.webp', width: 96, height: 96 } } } }
    const audio = { id: 'a1', url: '/a.wav', contentType: 'audio/wav', durationSeconds: 252, sizeBytes: 10 }

    const track = trackFromSummary({ ...base, cover, audio }, 'Ada', '/@ada/low-tide')
    expect(track).toEqual({ id: 'w1', title: 'Low Tide', artist: 'Ada', url: '/a.wav', path: '/@ada/low-tide', coverUrl: '/c-s.webp', coverAlt: 'Waves', durationSeconds: 252 })
    expect(trackFromSummary({ ...base, cover: null, audio: null }, 'Ada', '/x')).toBeNull()
  })
})
