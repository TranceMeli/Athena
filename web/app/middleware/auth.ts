/** Schuetzt Seiten, die eine Anmeldung brauchen. Laeuft nur im Browser (geschuetzte Bereiche sind SPA). */
export default defineNuxtRouteMiddleware((to) => {
  if (import.meta.server) {
    return
  }

  const { user } = useAuth()
  if (!user.value) {
    return navigateTo({ path: '/login', query: { redirect: to.fullPath } })
  }
})
