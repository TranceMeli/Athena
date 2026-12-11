import type { AsyncData } from 'nuxt/app'
import type { FetchError } from 'ofetch'

/**
 * useFetch for the ATHENA API. In the browser the same origin applies (relative URL, cookies included),
 * during server-side rendering the internal API address is used.
 * From Phase 1 the visitor's cookies are passed on to the API here.
 */
export function useApiFetch<T>(
  path: string | (() => string),
  options: Record<string, unknown> = {}
): AsyncData<T | undefined, FetchError | undefined> {
  const config = useRuntimeConfig()
  return useFetch(path, {
    baseURL: import.meta.server ? config.apiInternalBase : '',
    credentials: 'include',
    ...options
  }) as unknown as AsyncData<T | undefined, FetchError | undefined>
}
