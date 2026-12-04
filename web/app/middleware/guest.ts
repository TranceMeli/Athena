/** Fuer Seiten, die nur Abgemeldete sehen sollen (Anmelden, Registrieren). */
export default defineNuxtRouteMiddleware(() => {
  if (import.meta.server) {
    return
  }

  const { user } = useAuth()
  if (user.value) {
    return navigateTo('/account')
  }
})
