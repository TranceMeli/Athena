import { pickVariant } from './profile'
import type { AudioInfo, DiscoverWork, Work, WorkSummary } from '~/utils/works'

/** Ein abspielbarer Titel fuer den globalen Player. */
export interface PlayerTrack {
  /** Id des Werks (ein Werk hat genau eine Audiodatei). */
  id: string
  title: string
  artist: string
  url: string
  /** Adresse des Werks, damit der Mini-Player dorthin verlinken kann. */
  path: string
  coverUrl: string | null
  coverAlt: string
  durationSeconds: number
}

type WithCover = Pick<WorkSummary, 'cover'> | Pick<Work, 'images'>

function coverOf(source: WithCover): { url: string | null, alt: string } {
  const cover = 'cover' in source ? source.cover : source.images[0]
  const variant = pickVariant(cover?.image, ['s', 'm'])
  return { url: variant?.url ?? null, alt: cover?.altText ?? '' }
}

export function trackFromWork(work: Work, audio: AudioInfo, path: string): PlayerTrack {
  const cover = coverOf(work)
  return {
    id: work.id,
    title: work.title,
    artist: work.author.displayName,
    url: audio.url,
    path,
    coverUrl: cover.url,
    coverAlt: cover.alt,
    durationSeconds: audio.durationSeconds
  }
}

export function trackFromSummary(work: WorkSummary | DiscoverWork, artist: string, path: string): PlayerTrack | null {
  if (!work.audio) {
    return null
  }
  const cover = coverOf(work)
  return {
    id: work.id,
    title: work.title,
    artist,
    url: work.audio.url,
    path,
    coverUrl: cover.url,
    coverAlt: cover.alt,
    durationSeconds: work.audio.durationSeconds
  }
}

export const PLAYBACK_RATES = [0.75, 1, 1.25, 1.5] as const

/** Sprung in Sekunden, begrenzt auf die Laenge des Titels. */
export function clampTime(time: number, duration: number): number {
  if (!Number.isFinite(time)) {
    return 0
  }
  const max = duration > 0 ? duration : Number.POSITIVE_INFINITY
  return Math.min(max, Math.max(0, time))
}
