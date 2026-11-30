export interface DeviceInfo {
  browser: string | null
  os: string | null
}

/**
 * Grobe, menschenlesbare Beschreibung eines Geraets aus dem User-Agent (fuer die Sitzungsliste).
 * Reihenfolge der Pruefungen ist wichtig: Edge und Opera enthalten auch "Chrome", Chrome enthaelt "Safari".
 */
export function describeUserAgent(userAgent: string | null | undefined): DeviceInfo {
  const ua = userAgent ?? ''

  const browser = /Edg(e|A|iOS)?\//.test(ua)
    ? 'Edge'
    : /OPR\/|Opera/.test(ua)
      ? 'Opera'
      : /Firefox\/|FxiOS\//.test(ua)
        ? 'Firefox'
        : /Chrome\/|CriOS\//.test(ua)
          ? 'Chrome'
          : /Safari\//.test(ua) ? 'Safari' : null

  const os = /iPhone/.test(ua)
    ? 'iOS'
    : /iPad/.test(ua)
      ? 'iPadOS'
      : /Android/.test(ua)
        ? 'Android'
        : /Windows/.test(ua)
          ? 'Windows'
          : /Mac OS X|Macintosh/.test(ua) ? 'macOS' : /Linux/.test(ua) ? 'Linux' : null

  return { browser, os }
}
