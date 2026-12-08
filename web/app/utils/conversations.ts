/** Typen fuer Kommentare, Anfragen und Meldungen (spiegeln die API unter Conversations). */

export interface CommentItem {
  id: string
  authorUsername: string | null
  authorName: string | null
  body: string | null
  deleted: boolean
  createdAt: string
  editedAt: string | null
  mine: boolean
  replies: CommentItem[]
}

export interface CommentList {
  enabled: boolean
  items: CommentItem[]
}

export interface InboxComment {
  id: string
  parentId: string | null
  authorUsername: string
  authorName: string
  body: string
  status: 'Visible' | 'Hidden'
  isNew: boolean
  createdAt: string
  workTitle: string | null
  workSlug: string | null
}

export interface InboxResponse {
  unseen: number
  items: InboxComment[]
}

export type InquiryKind = 'Purchase' | 'Commission' | 'Collaboration' | 'Other'

export const inquiryKinds: InquiryKind[] = ['Purchase', 'Commission', 'Collaboration', 'Other']

export interface InquiryItem {
  id: string
  kind: InquiryKind
  senderName: string
  senderEmail: string
  message: string
  isNew: boolean
  createdAt: string
  workTitle: string | null
  workSlug: string | null
}

export interface InquiryListResponse {
  unread: number
  items: InquiryItem[]
}

export interface AdminReport {
  commentId: string
  body: string
  status: string
  authorUsername: string
  ownerUsername: string | null
  reports: number
  reasons: string[]
  firstReportedAt: string
}

/** Adresse, unter der ein Link geteilt wird: immer die oeffentliche Adresse der Seite. */
export function absoluteUrl(path: string, origin: string): string {
  return new URL(path, origin).toString()
}
