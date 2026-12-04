/**
 * Aktueller Modus. Der Anfangswert wird im Browser aus dem von nuxt.config.ts gesetzten
 * data-theme am <html> gelesen; die Wahl wird in localStorage gespeichert (kein Cookie).
 * "Wie das Geraet" bedeutet: nichts gespeichert, es gilt die Systemeinstellung.
 */
export function useTheme() {
  const theme = useState<Theme>('theme', () => 'dark')
  const mode = useState<ThemeMode>('theme-mode', () => 'system')

  function show(value: Theme) {
    theme.value = value
    document.documentElement.setAttribute('data-theme', value)
  }

  function apply(value: Theme) {
    mode.value = value
    show(value)
    try {
      localStorage.setItem(THEME_STORAGE_KEY, value)
    } catch {
      // Speicher nicht verfuegbar (z. B. privater Modus): Wahl gilt nur fuer diese Sitzung.
    }
  }

  function sync() {
    const attr = document.documentElement.getAttribute('data-theme')
    theme.value = attr === 'light' ? 'light' : 'dark'
    try {
      mode.value = themeModeFromStored(localStorage.getItem(THEME_STORAGE_KEY))
    } catch {
      mode.value = 'system'
    }
  }

  function setMode(value: ThemeMode) {
    if (value === 'system') {
      mode.value = 'system'
      try {
        localStorage.removeItem(THEME_STORAGE_KEY)
      } catch {
        // siehe oben
      }
      show(resolveTheme(null, window.matchMedia('(prefers-color-scheme: light)').matches))
    } else {
      apply(value)
    }
  }

  function toggle() {
    apply(nextTheme(theme.value))
  }

  return { theme, mode, toggle, sync, setMode }
}
