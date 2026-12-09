import type { Me } from '~/utils/api'

/** Anmeldezustand. Alle Aufrufe passieren im Browser; Tokens sind HttpOnly-Cookies und hier nie sichtbar. */
export function useAuth() {
  const nuxtApp = useNuxtApp()
  const user = useState<Me | null>('auth-user', () => null)
  const ready = useState<boolean>('auth-ready', () => false)

  const isLoggedIn = computed(() => user.value !== null)

  async function fetchMe(): Promise<void> {
    if (!sessionHint.has()) {
      // Es gab nie eine Anmeldung in diesem Browser: keine Anfrage noetig.
      user.value = null
      ready.value = true
      return
    }

    try {
      user.value = await nuxtApp.$api.get<Me>('/api/me')
    } catch {
      user.value = null
      sessionHint.clear()
    } finally {
      ready.value = true
    }
  }

  async function login(email: string, password: string, code?: string): Promise<Me> {
    const me = await nuxtApp.$api.post<Me>('/api/auth/login', { email, password, code: code || undefined })
    // Das CSRF-Token ist an den Anmeldezustand gebunden und muss neu geholt werden.
    nuxtApp.$api.resetCsrf()
    sessionHint.set()
    user.value = me
    return me
  }

  async function logout(): Promise<void> {
    try {
      await nuxtApp.$api.post('/api/auth/logout')
    } finally {
      clear()
    }
  }

  async function logoutAll(): Promise<void> {
    try {
      await nuxtApp.$api.post('/api/auth/logout-all')
    } finally {
      clear()
    }
  }

  function clear(): void {
    nuxtApp.$api.resetCsrf()
    sessionHint.clear()
    user.value = null
  }

  return { user, ready, isLoggedIn, fetchMe, login, logout, logoutAll }
}
