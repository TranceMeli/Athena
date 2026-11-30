import { parseApiError, type ParsedApiError } from '~/utils/api'

/**
 * Gemeinsamer Zustand fuer Formulare: Sendevorgang, Fehler der API und Fehler je Feld.
 * Gibt bei Fehlern undefined zurueck, damit die Seite nur den Erfolgsfall behandeln muss.
 */
export function useFormSubmit() {
  const { t } = useI18n()
  const pending = ref(false)
  const error = ref<ParsedApiError | null>(null)

  // Vor der Hydration sind die Formulare noch nicht "scharf": ein Absenden wuerde den Browser die Seite
  // neu laden lassen. Die Schaltflaeche bleibt bis dahin gesperrt (und die Formulare sind method="post",
  // damit Eingaben auch dann nie in der Adresszeile landen).
  const hydrated = ref(false)
  onMounted(() => {
    hydrated.value = true
  })
  const disabled = computed(() => pending.value || !hydrated.value)

  async function run<T>(action: () => Promise<T>): Promise<T | undefined> {
    pending.value = true
    error.value = null
    try {
      return await action()
    } catch (e) {
      error.value = parseApiError(e)
      return undefined
    } finally {
      pending.value = false
    }
  }

  function fieldError(name: string): string | undefined {
    return error.value?.fieldErrors[name]?.[0]
  }

  /** Meldung fuer die Fehlerbox: allgemeine Fehler der API oder ein verstaendlicher Standardtext. */
  const message = computed(() => {
    const e = error.value
    if (!e) {
      return undefined
    }
    if (e.status === 429) {
      return t('errors.rateLimit')
    }
    switch (e.kind) {
      case 'network':
        return t('errors.network')
      case 'validation':
        return e.fieldErrors.general?.[0] ?? t('errors.validation')
      case 'server':
        return t('errors.server')
      default:
        return e.title ?? t('errors.generic')
    }
  })

  function reset() {
    error.value = null
  }

  return { pending, disabled, error, message, run, fieldError, reset }
}
