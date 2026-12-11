import { parseApiError, type ParsedApiError } from '~/utils/api'

/**
 * Shared state for forms: submitting, errors from the API and errors per field.
 * Returns undefined on errors, so the page has to handle only the success case.
 */
export function useFormSubmit() {
  const { t } = useI18n()
  const pending = ref(false)
  const error = ref<ParsedApiError | null>(null)

  // Before hydration the forms are not "live" yet: a submit would make the browser reload the page.
  // The button stays disabled until then (and the forms are method="post",
  // so that input never ends up in the address bar either).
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

  /** Message for the error box: general errors from the API or an understandable default text. */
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
