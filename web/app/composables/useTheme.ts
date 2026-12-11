/**
 * Current mode. The initial value is read in the browser from the data-theme on <html>
 * set by nuxt.config.ts; the choice is stored in localStorage (no cookie).
 * "Like the device" means: nothing stored, the system setting applies.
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
      // Storage not available (e.g. private mode): the choice applies only to this session.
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
        // see above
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
