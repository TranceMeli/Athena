/** Anzeige-Einstellungen: lesen, anwenden (Attribute am <html>) und im Browser speichern. */
export function usePreferences() {
  const prefs = useState<Preferences>('preferences', () => ({ ...DEFAULT_PREFERENCES }))

  function applyAttributes(value: Preferences) {
    for (const [name, attribute] of Object.entries(preferenceAttributes(value))) {
      if (attribute === null) {
        document.documentElement.removeAttribute(name)
      } else {
        document.documentElement.setAttribute(name, attribute)
      }
    }
  }

  function load() {
    try {
      prefs.value = parsePreferences(localStorage.getItem(PREFS_STORAGE_KEY))
    } catch {
      prefs.value = { ...DEFAULT_PREFERENCES }
    }
  }

  function update(patch: Partial<Preferences>) {
    prefs.value = { ...prefs.value, ...patch }
    applyAttributes(prefs.value)
    try {
      localStorage.setItem(PREFS_STORAGE_KEY, serializePreferences(prefs.value))
    } catch {
      // Speicher nicht verfuegbar: die Einstellung gilt nur fuer diese Sitzung.
    }
  }

  function reset() {
    update({ ...DEFAULT_PREFERENCES })
    try {
      localStorage.removeItem(PREFS_STORAGE_KEY)
    } catch {
      // siehe oben
    }
  }

  return { prefs, load, update, reset }
}
