import { createApiClient, type ApiClient, type Me } from '~/utils/api'

declare module '#app' {
  interface NuxtApp {
    $api: ApiClient
  }
}

/**
 * Provides the API client (browser only) and clarifies before the first render whether a user is signed in.
 * Pages that need a sign-in (/account, /studio) run as an SPA anyway; public pages are generated without a user
 * reference via SSR, the user area in the header appears only after hydration (ClientOnly).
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
