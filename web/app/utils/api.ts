/**
 * API-Client fuer das Frontend (reine Logik, ohne Nuxt-Abhaengigkeit, daher gut testbar).
 *
 * - Zustandsaendernde Anfragen holen vorher ein CSRF-Token und senden es im Header X-XSRF-TOKEN.
 * - Antwortet die API mit 401, wird genau einmal die Sitzung erneuert (Refresh-Token-Cookie) und die
 *   Anfrage wiederholt. Mehrere gleichzeitige 401 teilen sich eine einzige Erneuerung.
 * - Tokens werden nie gelesen oder gespeichert: sie liegen in HttpOnly-Cookies.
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
  /** Titel aus der API (deutsch), falls vorhanden. */
  title?: string
  /** Maschinenlesbarer Code der API, z. B. email_not_confirmed. */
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

/** Nur relative Pfade der eigenen Seite zulassen (Schutz vor Open Redirect nach dem Login). */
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
  /** Wird aufgerufen, wenn die Sitzung nicht mehr erneuert werden kann (Nutzer ist abgemeldet). */
  onSessionLost?: () => void
}

export interface ApiClient {
  get: <T>(url: string) => Promise<T>
  post: <T>(url: string, body?: unknown) => Promise<T>
  put: <T>(url: string, body?: unknown) => Promise<T>
  delete: <T>(url: string, body?: unknown) => Promise<T>
  /** CSRF-Token verwerfen: nach Login und Logout ist ein neues noetig (das Token ist an den Anmeldezustand gebunden). */
  resetCsrf: () => void
}

const UNSAFE_METHODS = new Set(['POST', 'PUT', 'PATCH', 'DELETE'])
const CSRF_URL = '/api/auth/csrf'
const REFRESH_URL = '/api/auth/refresh'
// Bei diesen Endpunkten bedeutet 401 "falsche Zugangsdaten" bzw. "keine Sitzung", nicht "Token abgelaufen".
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
    // Stabiler Code der API, nie der (sprachabhaengige) Titel.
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
        // Das Token passt nicht mehr (z. B. Login in einem anderen Tab): neues holen, einmal wiederholen.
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
