const KEY = 'athena-session-hint'

/**
 * Remembers only that "there was a sign-in" (no token, no secret), so that anonymous visitors
 * do not trigger unnecessary requests (/api/me, renewal) on page load. The real tokens
 * live exclusively in HttpOnly cookies and are invisible to JavaScript.
 */
export const sessionHint = {
  has(): boolean {
    try {
      return localStorage.getItem(KEY) === '1'
    } catch {
      return false
    }
  },
  set(): void {
    try {
      localStorage.setItem(KEY, '1')
    } catch {
      // Storage not available: the hint is missing, the sign-in itself stays untouched.
    }
  },
  clear(): void {
    try {
      localStorage.removeItem(KEY)
    } catch {
      // see above
    }
  }
}
