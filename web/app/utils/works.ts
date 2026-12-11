/** Types and helper functions for works (mirror the API under /api/profiles/{name}/works, /api/shared and /api/me/works). */
import type { DisciplineInfo, ImageInfo } from '~/utils/profile'

export type Visibility = 'Draft' | 'Public' | 'Private'

export interface WorkImage {
  id: string
  altText: string | null
  image: ImageInfo
}

export type MediaKind = 'Image' | 'Audio'

export interface AudioInfo {
  id: string
  url: string
  contentType: string
  durationSeconds: number
  sizeBytes: number
}

export interface WorkSummary {
  id: string
  slug: string
  title: string
  discipline: DisciplineInfo
  year: number | null
  cover: WorkImage | null
  mediaKind: MediaKind
  audio: AudioInfo | null
  /** 1 to 3 if the work is a highlight on the profile. */
  featuredOrder: number | null
}

export interface Work {
  id: string
  slug: string
  title: string
  description: string | null
  discipline: DisciplineInfo
  year: number | null
  medium: string | null
  dimensions: string | null
  license: string
  mediaKind: MediaKind
  genre: string | null
  credits: string[]
  transcript: string | null
  audio: AudioInfo | null
  tags: string[]
  images: WorkImage[]
  author: { username: string, displayName: string }
  publishedAt: string
  /** Position in the series the work belongs to (public series only). */
  series: SeriesRef | null
}

export interface WorkRef {
  slug: string
  title: string
}

export interface SeriesRef {
  title: string
  slug: string
  position: number
  total: number
  previous: WorkRef | null
  next: WorkRef | null
}

/** A work in the Discover list (with author). */
export interface DiscoverWork extends WorkSummary {
  author: { username: string, displayName: string }
}

export interface DiscoverPage {
  items: DiscoverWork[]
  hasMore: boolean
}

export interface ShareLinkInfo {
  createdAt: string
  expiresAt: string | null
}

export interface OwnerWork {
  featuredOrder: number | null
  work: Work
  visibility: Visibility
  publishAt: string | null
  isLive: boolean
  shareLink: ShareLinkInfo | null
  updatedAt: string
}

export interface OwnerWorkListItem {
  work: WorkSummary
  visibility: Visibility
  publishAt: string | null
  isLive: boolean
  updatedAt: string
}

export interface CreatedShareLink {
  token: string
  createdAt: string
  expiresAt: string | null
}

// Limits as in the API (WorkValidation); the API checks authoritatively.
export const WORK_TITLE_MAX_LENGTH = 120
export const WORK_DESCRIPTION_MAX_LENGTH = 5000
export const WORK_MEDIUM_MAX_LENGTH = 120
export const WORK_MAX_TAGS = 10
export const WORK_TAG_MAX_LENGTH = 30
export const WORK_ALT_MAX_LENGTH = 300
export const WORK_MAX_IMAGES = 10
export const WORK_DIMENSIONS_MAX_LENGTH = 60
export const WORK_IMAGE_MAX_BYTES = 15 * 1024 * 1024
export const WORK_GENRE_MAX_LENGTH = 40
export const WORK_TRANSCRIPT_MAX_LENGTH = 20000
export const WORK_MAX_CREDITS = 12
export const WORK_CREDIT_MAX_LENGTH = 120
export const AUDIO_MAX_BYTES = 100 * 1024 * 1024
export const AUDIO_ACCEPT = 'audio/mpeg,audio/wav,audio/x-wav,.mp3,.wav'

export function workPath(username: string, slug: string): string {
  return `/@${username}/${slug}`
}

export function sharePath(token: string): string {
  return `/s/${token}`
}

/** Display status of a work for the owner. */
export type WorkStatus = 'draft' | 'scheduled' | 'public' | 'private'

export function workStatus(item: { visibility: Visibility, publishAt: string | null, isLive: boolean }): WorkStatus {
  if (item.isLive) {
    return 'public'
  }
  if (item.visibility === 'Private') {
    return 'private'
  }
  return item.visibility === 'Draft' && item.publishAt ? 'scheduled' : 'draft'
}

/** Turn tags from an input field ("a, b ,c") into a clean list. */
export function parseTags(input: string): string[] {
  const seen = new Set<string>()
  const result: string[] = []
  for (const part of input.split(',')) {
    const tag = part.trim()
    if (tag && !seen.has(tag.toLowerCase())) {
      seen.add(tag.toLowerCase())
      result.push(tag)
    }
  }
  return result
}

function pad(n: number): string {
  return String(n).padStart(2, '0')
}

/** ISO time (UTC) to the value for <input type="datetime-local"> (local time, without seconds). */
export function toLocalInput(iso: string | null | undefined): string {
  if (!iso) {
    return ''
  }
  const d = new Date(iso)
  if (Number.isNaN(d.getTime())) {
    return ''
  }
  return `${d.getFullYear()}-${pad(d.getMonth() + 1)}-${pad(d.getDate())}T${pad(d.getHours())}:${pad(d.getMinutes())}`
}

/** Value from <input type="datetime-local"> (local time) to an ISO time (UTC); empty stays null. */
export function fromLocalInput(value: string): string | null {
  if (!value) {
    return null
  }
  const d = new Date(value)
  return Number.isNaN(d.getTime()) ? null : d.toISOString()
}

/** Licenses (identifiers as in the API, WorkLicenses). Without a link: all rights reserved. */
export const LICENSES: Array<{ id: string, url: string | null }> = [
  { id: 'all-rights-reserved', url: null },
  { id: 'cc-by', url: 'https://creativecommons.org/licenses/by/4.0/' },
  { id: 'cc-by-sa', url: 'https://creativecommons.org/licenses/by-sa/4.0/' },
  { id: 'cc-by-nc', url: 'https://creativecommons.org/licenses/by-nc/4.0/' },
  { id: 'cc-by-nc-sa', url: 'https://creativecommons.org/licenses/by-nc-sa/4.0/' },
  { id: 'cc-by-nd', url: 'https://creativecommons.org/licenses/by-nd/4.0/' },
  { id: 'cc-by-nc-nd', url: 'https://creativecommons.org/licenses/by-nc-nd/4.0/' },
  { id: 'cc0', url: 'https://creativecommons.org/publicdomain/zero/1.0/' }
]

export function licenseUrl(id: string): string | null {
  return LICENSES.find(l => l.id === id)?.url ?? null
}

/** Aspect ratio of the cover image (width / height) for a grid without cropping; 4:3 without an image. */
export function coverRatio(cover: WorkImage | null | undefined): number {
  const variants = cover ? Object.values(cover.image.variants) : []
  const first = variants.find(v => v.width > 0 && v.height > 0)
  return first ? first.width / first.height : 4 / 3
}

export type DiscoverSort = 'newest' | 'oldest'

export interface DiscoverFilters {
  discipline: string
  year: string
  q: string
  sort: DiscoverSort
}

/** Read filters from the address (route.query); unknown ones are ignored. */
export function filtersFromQuery(query: Record<string, unknown>): DiscoverFilters {
  const pick = (key: string): string => {
    const value = query[key]
    return typeof value === 'string' ? value.trim() : ''
  }
  const year = /^\d{4}$/.test(pick('year')) ? pick('year') : ''
  return {
    discipline: /^[a-z0-9-]{1,40}$/.test(pick('discipline')) ? pick('discipline') : '',
    year,
    q: pick('q').slice(0, 100),
    sort: pick('sort') === 'oldest' ? 'oldest' : 'newest'
  }
}

/** Filters as address parameters (only the set ones; "newest" is the default and is left out). */
export function filtersToQuery(filters: DiscoverFilters): Record<string, string> {
  const query: Record<string, string> = {}
  if (filters.discipline) query.discipline = filters.discipline
  if (filters.year) query.year = filters.year
  if (filters.q) query.q = filters.q
  if (filters.sort === 'oldest') query.sort = 'oldest'
  return query
}

/** Query string for the API (/api/works) including paging. */
export function discoverApiQuery(filters: DiscoverFilters, offset = 0, limit = 24): string {
  const params = new URLSearchParams(filtersToQuery(filters))
  params.set('limit', String(limit))
  if (offset > 0) params.set('offset', String(offset))
  return params.toString()
}

/** "4:12" or "1:03:07" from seconds. */
export function formatDuration(totalSeconds: number): string {
  const seconds = Math.max(0, Math.round(Number.isFinite(totalSeconds) ? totalSeconds : 0))
  const h = Math.floor(seconds / 3600)
  const m = Math.floor((seconds % 3600) / 60)
  const sec = String(seconds % 60).padStart(2, '0')
  return h > 0 ? `${h}:${String(m).padStart(2, '0')}:${sec}` : `${m}:${sec}`
}

/** For screen readers (aria-valuetext): "1 minute 46 seconds". */
export function spokenDuration(totalSeconds: number): string {
  const seconds = Math.max(0, Math.round(Number.isFinite(totalSeconds) ? totalSeconds : 0))
  const parts: string[] = []
  const h = Math.floor(seconds / 3600)
  const m = Math.floor((seconds % 3600) / 60)
  const sec = seconds % 60
  const unit = (n: number, name: string) => `${n} ${name}${n === 1 ? '' : 's'}`
  if (h > 0) parts.push(unit(h, 'hour'))
  if (m > 0) parts.push(unit(m, 'minute'))
  if (sec > 0 || parts.length === 0) parts.push(unit(sec, 'second'))
  return parts.join(' ')
}

/** Input field (one line per entry) into a clean list. */
export function parseCredits(input: string): string[] {
  return input.split(/\r?\n/).map(line => line.trim()).filter(Boolean)
}

/** "Produced by: Ada" into role and name; without a colon there is only a name. */
export function creditParts(line: string): { role: string | null, name: string } {
  const index = line.indexOf(':')
  if (index <= 0 || index === line.length - 1) {
    return { role: null, name: line.replace(/:$/, '').trim() }
  }
  return { role: line.slice(0, index).trim(), name: line.slice(index + 1).trim() }
}

/** "2.4 MB" from bytes (one decimal place, for display). */
export function formatBytes(bytes: number): string {
  if (bytes < 1024 * 1024) {
    return `${Math.max(1, Math.round(bytes / 1024))} KB`
  }
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
}
