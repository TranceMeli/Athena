import type { AsyncData } from 'nuxt/app'
import type { FetchError } from 'ofetch'

/**
 * useFetch fuer die ATHENA-API. Im Browser gilt derselbe Origin (relative URL, Cookies inklusive),
 * beim serverseitigen Rendern wird die interne API-Adresse verwendet.
 * Cookies des Besuchers werden ab Phase 1 hier an die API weitergereicht.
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
