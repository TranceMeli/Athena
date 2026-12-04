import { createApiClient, type ApiClient, type Me } from '~/utils/api'

declare module '#app' {
  interface NuxtApp {
    $api: ApiClient
  }
}

/**
 * Stellt den API-Client bereit (nur im Browser) und klaert vor dem ersten Rendern, ob ein Nutzer angemeldet ist.
 * Seiten mit Anmeldung (/account, /studio) laufen ohnehin als SPA; oeffentliche Seiten werden ohne Nutzerbezug
 * per SSR erzeugt, der Nutzerbereich im Header erscheint erst nach der Hydration (ClientOnly).
 */
export default defineNuxtPlugin(async (nuxtApp) => {
  const api = createApiClient({
    fetcher: (url, init) => $fetch(url, {
      method: init.method as 'GET' | 'POST' | 'PUT' | 'DELETE',
      body: init.body as Record<string, unknown> | FormData | undefined,
      headers: init.headers,
      credentials: 'include'
    }),
    onSessionLost: () => {
      sessionHint.clear()
      nuxtApp.runWithContext(() => {
        useState<Me | null>('auth-user').value = null
      })
    }
  })

  nuxtApp.provide('api', api)
  await useAuth().fetchMe()
})
