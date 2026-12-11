/** For pages that only signed-out users should see (sign in, register). */
export default defineNuxtRouteMiddleware(() => {
  if (import.meta.server) {
    return
  }

  const { user } = useAuth()
  if (user.value) {
    return navigateTo('/account')
  }
})
