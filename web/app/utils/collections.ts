/** Types and helper functions for collections and series (mirror the API under /api/profiles/{name}/collections and /api/me/collections). */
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

/** Address of a collection or series under the profile. */
export function collectionPath(username: string, slug: string): string {
  return `/@${username}/c/${slug}`
}

export function sharedCollectionPath(token: string): string {
  return `/sc/${token}`
}

export function sharedCollectionWorkPath(token: string, slug: string): string {
  return `/sc/${token}/${slug}`
}

/** The highlights of a profile: up to three works, sorted by their position. */
export function highlightsOf<T extends { featuredOrder: number | null }>(works: T[]): T[] {
  return works
    .filter(w => w.featuredOrder !== null)
    .sort((a, b) => (a.featuredOrder ?? 0) - (b.featuredOrder ?? 0))
    .slice(0, MAX_HIGHLIGHTS)
}

/** New highlight list when a work is added or removed (null: no free spot left). */
export function toggleHighlight(currentIds: string[], workId: string, on: boolean): string[] | null {
  if (!on) {
    return currentIds.filter(id => id !== workId)
  }
  if (currentIds.includes(workId)) {
    return currentIds
  }
  return currentIds.length >= MAX_HIGHLIGHTS ? null : [...currentIds, workId]
}

/** Moves an item in a list by one position; outside the bounds it stays unchanged. */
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
