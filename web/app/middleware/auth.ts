/** Protects pages that need a sign-in. Runs only in the browser (protected areas are an SPA). */
export default defineNuxtRouteMiddleware((to) => {
  if (import.meta.server) {
    return
  }

  const { user } = useAuth()
  if (!user.value) {
    return navigateTo({ path: '/login', query: { redirect: to.fullPath } })
  }
})
