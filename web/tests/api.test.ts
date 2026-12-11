import { describe, expect, it, vi } from 'vitest'
import { createApiClient, parseApiError, safeRedirect, type FetchInit } from '../app/utils/api'

/** Nachbildung eines ofetch-Fehlers. */
function httpError(status: number, data: unknown = {}) {
  return Object.assign(new Error(`HTTP ${status}`), { status, data })
}

type Handler = (url: string, init: FetchInit) => unknown

function setup(handler: Handler) {
  const calls: Array<{ url: string, init: FetchInit }> = []
  const onSessionLost = vi.fn()
  const fetcher = vi.fn(async (url: string, init: FetchInit) => {
    calls.push({ url, init })
    return handler(url, init)
  })
  const api = createApiClient({ fetcher, onSessionLost })
  return { api, calls, onSessionLost, fetcher }
}

const urls = (calls: Array<{ url: string }>) => calls.map(c => c.url)

describe('createApiClient: CSRF', () => {
  it('does not fetch a CSRF token for GET requests', async () => {
    const { api, calls } = setup(() => ({ ok: true }))

    await api.get('/api/me')

    expect(urls(calls)).toEqual(['/api/me'])
  })

  it('fetches the token once and sends it on every unsafe request', async () => {
    const { api, calls } = setup(url => (url === '/api/auth/csrf' ? { token: 'T1' } : {}))

    await api.post('/api/a', { x: 1 })
    await api.delete('/api/b')

    expect(urls(calls)).toEqual(['/api/auth/csrf', '/api/a', '/api/b'])
    expect(calls[1]!.init.headers['X-XSRF-TOKEN']).toBe('T1')
    expect(calls[2]!.init.headers['X-XSRF-TOKEN']).toBe('T1')
    expect(calls[1]!.init.body).toEqual({ x: 1 })
  })

  it('fetches a new token after resetCsrf (login/logout change the bound identity)', async () => {
    let n = 0
    const { api, calls } = setup(url => (url === '/api/auth/csrf' ? { token: `T${++n}` } : {}))

    await api.post('/api/a')
    api.resetCsrf()
    await api.post('/api/b')

    expect(calls.filter(c => c.url === '/api/auth/csrf')).toHaveLength(2)
    expect(calls.at(-1)!.init.headers['X-XSRF-TOKEN']).toBe('T2')
  })

  it('refetches the token and retries once when the server reports a stale CSRF token', async () => {
    let n = 0
    let rejected = false
    const { api, calls } = setup((url) => {
      if (url === '/api/auth/csrf') {
        return { token: `T${++n}` }
      }
      if (!rejected) {
        rejected = true
        throw httpError(400, { title: 'Invalid or missing CSRF token.', code: 'csrf_invalid' })
      }
      return { done: true }
    })

    const result = await api.post('/api/a')

    expect(result).toEqual({ done: true })
    expect(calls.filter(c => c.url === '/api/a')).toHaveLength(2)
    expect(calls.at(-1)!.init.headers['X-XSRF-TOKEN']).toBe('T2')
  })

  it('does not retry an ordinary 400 validation error', async () => {
    const { api, calls } = setup((url) => {
      if (url === '/api/auth/csrf') {
        return { token: 'T' }
      }
      throw httpError(400, { errors: { email: ['invalid'] } })
    })

    await expect(api.post('/api/a')).rejects.toMatchObject({ status: 400 })
    expect(calls.filter(c => c.url === '/api/a')).toHaveLength(1)
  })
})

describe('createApiClient: PUT and uploads', () => {
  it('sends PUT requests with a CSRF token', async () => {
    const { api, calls } = setup(url => (url === '/api/auth/csrf' ? { token: 'T' } : { ok: true }))

    await api.put('/api/me/profile', { displayName: 'Mira' })

    expect(calls.at(-1)!.init.method).toBe('PUT')
    expect(calls.at(-1)!.init.headers['X-XSRF-TOKEN']).toBe('T')
  })

  it('passes FormData bodies through untouched (file uploads)', async () => {
    const { api, calls } = setup(url => (url === '/api/auth/csrf' ? { token: 'T' } : { ok: true }))
    const form = new FormData()
    form.append('file', new Blob(['x']), 'a.png')

    await api.post('/api/me/profile/avatar', form)

    expect(calls.at(-1)!.init.body).toBe(form)
  })
})

describe('createApiClient: automatic session refresh', () => {
  it('refreshes once on 401 and repeats the request', async () => {
    let meCalls = 0
    const { api, calls, onSessionLost } = setup((url) => {
      if (url === '/api/auth/csrf') {
        return { token: 'T' }
      }
      if (url === '/api/auth/refresh') {
        return { id: 'u1' }
      }
      if (url === '/api/me' && ++meCalls === 1) {
        throw httpError(401)
      }
      return { id: 'u1' }
    })

    const me = await api.get('/api/me')

    expect(me).toEqual({ id: 'u1' })
    expect(urls(calls)).toEqual(['/api/me', '/api/auth/csrf', '/api/auth/refresh', '/api/me'])
    expect(onSessionLost).not.toHaveBeenCalled()
  })

  it('shares a single refresh between concurrent 401 responses', async () => {
    const attempts = new Map<string, number>()
    const { api, calls } = setup(async (url) => {
      if (url === '/api/auth/csrf') {
        return { token: 'T' }
      }
      if (url === '/api/auth/refresh') {
        await new Promise(resolve => setTimeout(resolve, 10))
        return {}
      }
      const n = (attempts.get(url) ?? 0) + 1
      attempts.set(url, n)
      if (n === 1) {
        throw httpError(401)
      }
      return { url }
    })

    await Promise.all([api.get('/api/a'), api.get('/api/b'), api.get('/api/c')])

    expect(calls.filter(c => c.url === '/api/auth/refresh')).toHaveLength(1)
  })

  it('reports the lost session and rethrows when the refresh fails', async () => {
    const { api, onSessionLost } = setup((url) => {
      if (url === '/api/auth/csrf') {
        return { token: 'T' }
      }
      throw httpError(401)
    })

    await expect(api.get('/api/me')).rejects.toMatchObject({ status: 401 })
    expect(onSessionLost).toHaveBeenCalledTimes(1)
  })

  it('does not try to refresh after a failed login (401 means wrong credentials)', async () => {
    const { api, calls, onSessionLost } = setup((url) => {
      if (url === '/api/auth/csrf') {
        return { token: 'T' }
      }
      throw httpError(401, { title: 'Sign-in failed.' })
    })

    await expect(api.post('/api/auth/login', { email: 'a', password: 'b' })).rejects.toMatchObject({ status: 401 })

    expect(urls(calls)).not.toContain('/api/auth/refresh')
    expect(onSessionLost).not.toHaveBeenCalled()
  })

  it('retries only once, so an endless 401 does not loop', async () => {
    const { api, calls } = setup((url) => {
      if (url === '/api/auth/csrf') {
        return { token: 'T' }
      }
      if (url === '/api/auth/refresh') {
        return {}
      }
      throw httpError(401)
    })

    await expect(api.get('/api/me')).rejects.toMatchObject({ status: 401 })

    expect(calls.filter(c => c.url === '/api/me')).toHaveLength(2)
    expect(calls.filter(c => c.url === '/api/auth/refresh')).toHaveLength(1)
  })
})

describe('parseApiError', () => {
  it('extracts field errors from a validation problem', () => {
    const parsed = parseApiError(httpError(400, {
      title: 'One or more validation errors occurred.',
      errors: { email: ['Invalid.'], password: ['Too short.', 'Too simple.'] }
    }))

    expect(parsed.kind).toBe('validation')
    expect(parsed.fieldErrors.email).toEqual(['Invalid.'])
    expect(parsed.fieldErrors.password).toHaveLength(2)
  })

  it('keeps title and machine-readable code of a problem', () => {
    const parsed = parseApiError(httpError(403, { title: 'Please confirm first.', code: 'email_not_confirmed' }))

    expect(parsed).toMatchObject({ kind: 'problem', status: 403, title: 'Please confirm first.', code: 'email_not_confirmed' })
  })

  it('treats errors without a response as network errors', () => {
    expect(parseApiError(new TypeError('Failed to fetch')).kind).toBe('network')
    expect(parseApiError(undefined).kind).toBe('network')
  })

  it('classifies 5xx as server errors', () => {
    expect(parseApiError(httpError(503)).kind).toBe('server')
  })

  it('ignores malformed error bodies', () => {
    const parsed = parseApiError(httpError(400, { errors: { email: 'not an array', x: [1, 2] } }))

    expect(parsed.fieldErrors.email).toBeUndefined()
    expect(parsed.fieldErrors.x).toEqual([])
  })
})

describe('safeRedirect', () => {
  it.each(['/account', '/account?tab=sessions', '/'])('allows the local path %s', (target) => {
    expect(safeRedirect(target, '/fallback')).toBe(target)
  })

  it.each([
    'https://evil.example',
    '//evil.example',
    '/\\evil.example',
    'javascript:alert(1)',
    'account',
    '',
    '/ok\r\nSet-Cookie: x=1'
  ])('rejects %j', (target) => {
    expect(safeRedirect(target, '/fallback')).toBe('/fallback')
  })

  it('rejects non-string values such as repeated query parameters', () => {
    expect(safeRedirect(['/account', '/x'], '/fallback')).toBe('/fallback')
    expect(safeRedirect(null, '/fallback')).toBe('/fallback')
    expect(safeRedirect(undefined)).toBe('/')
  })
})
