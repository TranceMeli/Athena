import type { Me } from '~/utils/api'

/** Sign-in state. All calls happen in the browser; tokens are HttpOnly cookies and never visible here. */
export function useAuth() {
  const nuxtApp = useNuxtApp()
  const user = useState<Me | null>('auth-user', () => null)
  const ready = useState<boolean>('auth-ready', () => false)

  const isLoggedIn = computed(() => user.value !== null)

  async function fetchMe(): Promise<void> {
    if (!sessionHint.has()) {
      // There was never a sign-in in this browser: no request needed.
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
    // The CSRF token is bound to the sign-in state and has to be fetched again.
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
