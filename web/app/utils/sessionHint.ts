const KEY = 'athena-session-hint'

/**
 * Merkt sich nur ein "es gab eine Anmeldung" (kein Token, kein Geheimnis), damit anonyme Besucher
 * beim Seitenaufruf keine unnoetigen Anfragen (/api/me, Erneuerung) ausloesen. Die echten Tokens
 * liegen ausschliesslich in HttpOnly-Cookies und sind fuer JavaScript unsichtbar.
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
      // Speicher nicht verfuegbar: der Hinweis fehlt, die Anmeldung selbst bleibt unberuehrt.
    }
  },
  clear(): void {
    try {
      localStorage.removeItem(KEY)
    } catch {
      // siehe oben
    }
  }
}
