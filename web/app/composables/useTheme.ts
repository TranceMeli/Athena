/**
 * Aktueller Modus. Der Anfangswert wird im Browser aus dem von nuxt.config.ts gesetzten
 * data-theme am <html> gelesen; die Wahl wird in localStorage gespeichert (kein Cookie).
 */
export function useTheme() {
  const theme = useState<Theme>('theme', () => 'dark')

  function apply(value: Theme) {
    theme.value = value
    document.documentElement.setAttribute('data-theme', value)
    try {
      localStorage.setItem(THEME_STORAGE_KEY, value)
    } catch {
      // Speicher nicht verfuegbar (z. B. privater Modus): Wahl gilt nur fuer diese Sitzung.
    }
  }

  function sync() {
    const attr = document.documentElement.getAttribute('data-theme')
    theme.value = attr === 'light' ? 'light' : 'dark'
  }

  function toggle() {
    apply(nextTheme(theme.value))
  }

  return { theme, toggle, sync }
}
