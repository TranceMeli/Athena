/** Typen und Hilfsfunktionen fuer Werke (spiegeln die API unter /api/profiles/{name}/works, /api/shared und /api/me/works). */
import type { DisciplineInfo, ImageInfo } from '~/utils/profile'

export type Visibility = 'Draft' | 'Public' | 'Private'

export interface WorkImage {
  id: string
  altText: string | null
  image: ImageInfo
}

export interface WorkSummary {
  id: string
  slug: string
  title: string
  discipline: DisciplineInfo
  year: number | null
  cover: WorkImage | null
}

export interface Work {
  id: string
  slug: string
  title: string
  description: string | null
  discipline: DisciplineInfo
  year: number | null
  medium: string | null
  tags: string[]
  images: WorkImage[]
  author: { username: string, displayName: string }
  publishedAt: string
}

export interface ShareLinkInfo {
  createdAt: string
  expiresAt: string | null
}

export interface OwnerWork {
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

// Grenzen wie in der API (WorkValidation); die API prueft verbindlich.
export const WORK_TITLE_MAX_LENGTH = 120
export const WORK_DESCRIPTION_MAX_LENGTH = 5000
export const WORK_MEDIUM_MAX_LENGTH = 120
export const WORK_MAX_TAGS = 10
export const WORK_TAG_MAX_LENGTH = 30
export const WORK_ALT_MAX_LENGTH = 300
export const WORK_MAX_IMAGES = 10
export const WORK_IMAGE_MAX_BYTES = 15 * 1024 * 1024

export function workPath(username: string, slug: string): string {
  return `/@${username}/${slug}`
}

export function sharePath(token: string): string {
  return `/s/${token}`
}

/** Anzeigestatus eines Werks fuer den Besitzer. */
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

/** Tags aus einem Eingabefeld ("a, b ,c") in eine saubere Liste verwandeln. */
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

/** ISO-Zeitpunkt (UTC) in den Wert fuer <input type="datetime-local"> (lokale Zeit, ohne Sekunden). */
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

/** Wert aus <input type="datetime-local"> (lokale Zeit) in einen ISO-Zeitpunkt (UTC); leer bleibt null. */
export function fromLocalInput(value: string): string | null {
  if (!value) {
    return null
  }
  const d = new Date(value)
  return Number.isNaN(d.getTime()) ? null : d.toISOString()
}
