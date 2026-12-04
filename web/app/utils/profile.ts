/** Typen und Hilfsfunktionen fuer Profile (spiegeln die API unter /api/profiles und /api/me/profile). */

export interface ImageVariant {
  url: string
  width: number
  height: number
}

export interface ImageInfo {
  id: string
  variants: Record<string, ImageVariant>
}

export interface DisciplineInfo {
  slug: string
  nameKey: string
}

export interface ProfileLink {
  label: string
  url: string
}

export interface Profile {
  username: string
  displayName: string
  bio: string | null
  avatar: ImageInfo | null
  banner: ImageInfo | null
  disciplines: DisciplineInfo[]
  links: ProfileLink[]
  commentsEnabled: boolean
}

// Grenzen wie in der API (ProfileValidation); die API prueft verbindlich, das Frontend hilft nur beim Ausfuellen.
export const BIO_MAX_LENGTH = 2000
export const MAX_DISCIPLINES = 8
export const MAX_LINKS = 8
export const LINK_LABEL_MAX_LENGTH = 40
export const LINK_URL_MAX_LENGTH = 500
export const DISPLAY_NAME_MAX_LENGTH = 60
export const AVATAR_MAX_BYTES = 5 * 1024 * 1024
export const BANNER_MAX_BYTES = 10 * 1024 * 1024
export const IMAGE_ACCEPT = 'image/jpeg,image/png,image/webp'

/** Adresse der oeffentlichen Profilseite. */
export function profilePath(username: string): string {
  return `/@${username}`
}

/** Fuer srcset: alle Varianten, aufsteigend nach Breite ("url 96w, url 256w"). */
export function srcSet(image: ImageInfo | null | undefined): string | undefined {
  if (!image) {
    return undefined
  }
  const parts = Object.values(image.variants)
    .sort((a, b) => a.width - b.width)
    .map(v => `${v.url} ${v.width}w`)
  return parts.length > 0 ? parts.join(', ') : undefined
}

/** Waehlt die erste vorhandene Variante aus der Wunschliste (z. B. ['m', 'l', 's']). */
export function pickVariant(image: ImageInfo | null | undefined, preferred: string[]): ImageVariant | undefined {
  if (!image) {
    return undefined
  }
  for (const name of preferred) {
    const variant = image.variants[name]
    if (variant) {
      return variant
    }
  }
  return Object.values(image.variants)[0]
}

/** Kurzer Vorschautext (z. B. fuer die Meta-Beschreibung): Leerraum zusammenfassen, an Wortgrenze kuerzen. */
export function excerpt(text: string | null | undefined, max = 160): string {
  const clean = (text ?? '').replace(/\s+/g, ' ').trim()
  if (clean.length <= max) {
    return clean
  }
  const cut = clean.slice(0, max - 1)
  const lastSpace = cut.lastIndexOf(' ')
  const base = lastSpace > max * 0.6 ? cut.slice(0, lastSpace) : cut
  return `${base.replace(/[\s.,;:!?-]+$/, '')}…`
}

/** Macht aus einer relativen Adresse eine absolute (fuer Open-Graph-Bilder). Schon absolute bleiben unveraendert. */
export function absoluteUrl(origin: string, path: string): string {
  if (/^https?:\/\//i.test(path)) {
    return path
  }
  return `${origin.replace(/\/+$/, '')}${path.startsWith('/') ? '' : '/'}${path}`
}

/** "5 MB" aus Bytes (nur ganze Megabyte, reicht fuer Hinweise). */
export function megabytes(bytes: number): number {
  return Math.round(bytes / (1024 * 1024))
}
