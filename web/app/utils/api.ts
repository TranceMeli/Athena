/**
 * API client for the frontend (pure logic, without a Nuxt dependency, hence easy to test).
 *
 * - State-changing requests first fetch a CSRF token and send it in the header X-XSRF-TOKEN.
 * - If the API answers 401, the session is renewed exactly once (refresh token cookie) and the
 *   request is repeated. Several simultaneous 401s share a single renewal.
 * - Tokens are never read or stored: they live in HttpOnly cookies.
 */

export interface Me {
  id: string
  email: string
  roles: string[]
  profile: { username: string, displayName: string } | null
}

export interface SessionInfo {
  id: string
  startedAt: string
  lastSeenAt: string
  userAgent: string | null
  isCurrent: boolean
}

export type ApiErrorKind = 'network' | 'validation' | 'problem' | 'server'

export interface ParsedApiError {
  status: number
  kind: ApiErrorKind
  /** Title from the API (English), if present. */
  title?: string
  /** Machine-readable code of the API, e.g. email_not_confirmed. */
  code?: string
  fieldErrors: Record<string, string[]>
}

interface ErrorLike {
  status?: number
  statusCode?: number
  response?: { status?: number }
  data?: unknown
}

interface ProblemBody {
  title?: unknown
  code?: unknown
  errors?: unknown
}

function bodyOf(error: unknown): ProblemBody {
  const data = (error as ErrorLike | undefined)?.data
  return data && typeof data === 'object' ? (data as ProblemBody) : {}
}

export function statusOf(error: unknown): number {
  const e = (error ?? {}) as ErrorLike
  return e.status ?? e.statusCode ?? e.response?.status ?? 0
}

export function parseApiError(error: unknown): ParsedApiError {
  const status = statusOf(error)
  const body = bodyOf(error)

  const fieldErrors: Record<string, string[]> = {}
  if (body.errors && typeof body.errors === 'object') {
    for (const [field, messages] of Object.entries(body.errors as Record<string, unknown>)) {
      if (Array.isArray(messages)) {
        fieldErrors[field] = messages.filter((m): m is string => typeof m === 'string')
      }
    }
  }

  const hasFieldErrors = Object.keys(fieldErrors).length > 0
  const kind: ApiErrorKind = status === 0
    ? 'network'
    : hasFieldErrors ? 'validation' : status >= 500 ? 'server' : 'problem'

  return {
    status,
    kind,
    title: typeof body.title === 'string' ? body.title : undefined,
    code: typeof body.code === 'string' ? body.code : undefined,
    fieldErrors
  }
}

/** Allow only relative paths of the own site (protection against open redirect after login). */
export function safeRedirect(target: unknown, fallback = '/'): string {
  if (typeof target !== 'string') {
    return fallback
  }
  const valid = target.startsWith('/')
    && !target.startsWith('//')
    && !target.includes('\\')
    && !/[\r\n\t]/.test(target)
  return valid ? target : fallback
}

export interface FetchInit {
  method: string
  body?: unknown
  headers: Record<string, string>
}

export interface ApiClientDeps {
  fetcher: (url: string, init: FetchInit) => Promise<unknown>
  /** Called when the session can no longer be renewed (the user is signed out). */
  onSessionLost?: () => void
}

export interface ApiClient {
  get: <T>(url: string) => Promise<T>
  post: <T>(url: string, body?: unknown) => Promise<T>
  put: <T>(url: string, body?: unknown) => Promise<T>
  delete: <T>(url: string, body?: unknown) => Promise<T>
  /** Discard the CSRF token: after login and logout a new one is needed (the token is bound to the sign-in state). */
  resetCsrf: () => void
}

const UNSAFE_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE'])
const CSRF_URL = '/api/auth/csrf'
const REFRESH_URL = '/api/auth/refresh'
// For these endpoints 401 means "wrong credentials" or "no session", not "token expired".
const NO_REFRESH_ON_401 = new Set(['/api/auth/login', REFRESH_URL, '/api/auth/logout'])

export function createApiClient(deps: ApiClientDeps): ApiClient {
  let csrfToken: string | null = null
  let refreshing: Promise<boolean> | null = null

  async function ensureCsrf(): Promise<string> {
    if (!csrfToken) {
      const response = await deps.fetcher(CSRF_URL, { method: 'GET', headers: {} }) as { token: string }
      csrfToken = response.token
    }
    return csrfToken
  }

  function refreshSession(): Promise<boolean> {
    refreshing ??= (async () => {
      try {
        await send('POST', REFRESH_URL, undefined, false)
        return true
      } catch {
        return false
      } finally {
        refreshing = null
      }
    })()
    return refreshing
  }

  function isStaleCsrf(error: unknown): boolean {
    // Stable code of the API, never the (language-dependent) title.
    return statusOf(error) === 400 && bodyOf(error).code === 'csrf_invalid'
  }

  async function send(method: string, url: string, body: unknown, allowRetry: boolean): Promise<unknown> {
    const headers: Record<string, string> = {}
    if (UNSAFE_METHODS.has(method)) {
      headers['X-XSRF-TOKEN'] = await ensureCsrf()
    }

    try {
      return await deps.fetcher(url, { method, body, headers })
    } catch (error) {
      if (allowRetry && isStaleCsrf(error)) {
        // The token no longer matches (e.g. login in another tab): fetch a new one, repeat once.
        csrfToken = null
        return send(method, url, body, false)
      }

      if (allowRetry && statusOf(error) === 401 && !NO_REFRESH_ON_401.has(url)) {
        if (await refreshSession()) {
          csrfToken = null
          return send(method, url, body, false)
        }
        deps.onSessionLost?.()
      }

      throw error
    }
  }

  return {
    get: <T>(url: string) => send('GET', url, undefined, true) as Promise<T>,
    post: <T>(url: string, body?: unknown) => send('POST', url, body, true) as Promise<T>,
    put: <T>(url: string, body?: unknown) => send('PUT', url, body, true) as Promise<T>,
    delete: <T>(url: string, body?: unknown) => send('DELETE', url, body, true) as Promise<T>,
    resetCsrf: () => {
      csrfToken = null
    }
  }
}
