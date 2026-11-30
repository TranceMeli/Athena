<script setup lang="ts">
const { t } = useI18n()
const route = useRoute()
const nuxtApp = useNuxtApp()
const auth = useAuth()
useHead({ title: () => `${t('auth.emailChange.title')} – ${t('app.name')}` })

type State = 'working' | 'done' | 'failed'
const state = ref<State>('working')

onMounted(async () => {
  const userId = String(route.query.userId ?? '')
  const newEmail = String(route.query.newEmail ?? '')
  const token = String(route.query.token ?? '')
  if (!userId || !newEmail || !token) {
    state.value = 'failed'
    return
  }

  try {
    await nuxtApp.$api.post('/api/auth/confirm-email-change', { userId, newEmail, token })
    state.value = 'done'
    // Falls der Nutzer angemeldet ist, die angezeigte Adresse aktualisieren.
    await auth.fetchMe()
  } catch {
    state.value = 'failed'
  }
})
</script>

<template>
  <div class="narrow">
    <h1>{{ $t('auth.emailChange.title') }}</h1>

    <p
      v-if="state === 'working'"
      class="muted"
      role="status"
    >
      {{ $t('auth.emailChange.working') }}
    </p>

    <AlertMessage
      v-else-if="state === 'done'"
      variant="success"
    >
      {{ $t('auth.emailChange.done') }}
    </AlertMessage>

    <AlertMessage
      v-else
      variant="error"
    >
      {{ $t('auth.emailChange.failed') }}
    </AlertMessage>

    <NuxtLink
      v-if="state !== 'working'"
      class="btn btn--primary"
      :to="auth.user.value ? '/konto' : '/anmelden'"
    >
      {{ auth.user.value ? $t('nav.account') : $t('auth.toLogin') }}
    </NuxtLink>
  </div>
</template>

<style lang="scss" scoped>
.narrow {
  display: flex;
  max-width: 480px;
  flex-direction: column;
  gap: var(--space-4);
  margin-inline: auto;
}
</style>
