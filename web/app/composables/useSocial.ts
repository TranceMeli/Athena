/**
 * Favoriten und gefolgte Kuenstler des angemeldeten Nutzers. Die Listen gibt es nur im Browser (sie sind privat),
 * die Seiten bleiben ohne sie vollstaendig und zeigen die Knoepfe erst nach der Hydration.
 */
export type FavoriteKind = 'works' | 'collections'

interface FavoritesResponse {
  workIds: string[]
  collectionIds: string[]
}

interface FollowedArtist {
  username: string
  displayName: string
}

export function useSocial() {
  const nuxtApp = useNuxtApp()
  const auth = useAuth()

  const workIds = useState<string[]>('social-work-ids', () => [])
  const collectionIds = useState<string[]>('social-collection-ids', () => [])
  const following = useState<FollowedArtist[]>('social-following', () => [])
  const loaded = useState('social-loaded', () => false)
  const failed = useState('social-failed', () => false)

  async function load(force = false) {
    if (!auth.user.value) {
      workIds.value = []
      collectionIds.value = []
      following.value = []
      loaded.value = false
      return
    }
    if (loaded.value && !force) {
      return
    }
    try {
      const [favorites, follows] = await Promise.all([
        nuxtApp.$api.get<FavoritesResponse>('/api/me/favorites'),
        nuxtApp.$api.get<FollowedArtist[]>('/api/me/following')
      ])
      workIds.value = favorites.workIds
      collectionIds.value = favorites.collectionIds
      following.value = follows
      loaded.value = true
      failed.value = false
    } catch {
      failed.value = true
    }
  }

  function isFavorite(kind: FavoriteKind, id: string): boolean {
    return (kind === 'works' ? workIds.value : collectionIds.value).includes(id)
  }

  /** Merkt oder entfernt einen Favoriten. Gibt den neuen Zustand zurueck (bei Fehler wirft die Funktion). */
  async function toggleFavorite(kind: FavoriteKind, id: string): Promise<boolean> {
    const list = kind === 'works' ? workIds : collectionIds
    const adding = !list.value.includes(id)
    if (adding) {
      await nuxtApp.$api.put(`/api/me/favorites/${kind}/${id}`)
      list.value = [id, ...list.value]
    } else {
      await nuxtApp.$api.delete(`/api/me/favorites/${kind}/${id}`)
      list.value = list.value.filter(x => x !== id)
    }
    return adding
  }

  function isFollowing(username: string): boolean {
    return following.value.some(f => f.username.toLowerCase() === username.toLowerCase())
  }

  async function toggleFollow(username: string, displayName: string): Promise<boolean> {
    const adding = !isFollowing(username)
    if (adding) {
      await nuxtApp.$api.put(`/api/me/following/${encodeURIComponent(username)}`)
      following.value = [{ username, displayName }, ...following.value]
    } else {
      await nuxtApp.$api.delete(`/api/me/following/${encodeURIComponent(username)}`)
      following.value = following.value.filter(f => f.username.toLowerCase() !== username.toLowerCase())
    }
    return adding
  }

  return { workIds, collectionIds, following, loaded, failed, load, isFavorite, toggleFavorite, isFollowing, toggleFollow }
}
