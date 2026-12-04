/** Typen und Hilfsfunktionen fuer Sammlungen und Serien (spiegeln die API unter /api/profiles/{name}/collections und /api/me/collections). */
import type { ShareLinkInfo, WorkImage, WorkSummary, Visibility } from './works'

export type CollectionKind = 'Collection' | 'Series'

export interface CollectionSummary {
  id: string
  slug: string
  kind: CollectionKind
  title: string
  workCount: number
  cover: WorkImage | null
}

export interface DiscoverCollection extends CollectionSummary {
  author: { username: string, displayName: string }
}

export interface CollectionData {
  id: string
  slug: string
  kind: CollectionKind
  title: string
  description: string | null
  author: { username: string, displayName: string }
  works: WorkSummary[]
  publishedAt: string
}

export interface OwnerCollection {
  collection: CollectionData
  visibility: Visibility
  publishAt: string | null
  isLive: boolean
  shareLink: ShareLinkInfo | null
  updatedAt: string
}

export interface OwnerCollectionListItem {
  collection: CollectionSummary
  visibility: Visibility
  publishAt: string | null
  isLive: boolean
  updatedAt: string
}

export const COLLECTION_TITLE_MAX_LENGTH = 120
export const COLLECTION_DESCRIPTION_MAX_LENGTH = 2000
export const COLLECTION_MAX_WORKS = 100
export const MAX_HIGHLIGHTS = 3

/** Adresse einer Sammlung oder Serie unter dem Profil. */
export function collectionPath(username: string, slug: string): string {
  return `/@${username}/c/${slug}`
}

export function sharedCollectionPath(token: string): string {
  return `/sc/${token}`
}

export function sharedCollectionWorkPath(token: string, slug: string): string {
  return `/sc/${token}/${slug}`
}

/** Die Highlights eines Profils: bis zu drei Werke, nach ihrem Platz sortiert. */
export function highlightsOf<T extends { featuredOrder: number | null }>(works: T[]): T[] {
  return works
    .filter(w => w.featuredOrder !== null)
    .sort((a, b) => (a.featuredOrder ?? 0) - (b.featuredOrder ?? 0))
    .slice(0, MAX_HIGHLIGHTS)
}

/** Neue Highlight-Liste, wenn ein Werk dazukommt oder entfernt wird (null: kein Platz mehr frei). */
export function toggleHighlight(currentIds: string[], workId: string, on: boolean): string[] | null {
  if (!on) {
    return currentIds.filter(id => id !== workId)
  }
  if (currentIds.includes(workId)) {
    return currentIds
  }
  return currentIds.length >= MAX_HIGHLIGHTS ? null : [...currentIds, workId]
}

/** Verschiebt ein Element in einer Liste um eine Stelle; ausserhalb der Grenzen bleibt sie unveraendert. */
export function moveItem<T>(list: T[], index: number, delta: -1 | 1): T[] {
  const target = index + delta
  if (index < 0 || index >= list.length || target < 0 || target >= list.length) {
    return list
  }
  const copy = [...list]
  const [item] = copy.splice(index, 1)
  copy.splice(target, 0, item!)
  return copy
}
