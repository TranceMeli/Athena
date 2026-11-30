<script setup lang="ts">
const { t } = useI18n()
const route = useRoute()
const nuxtApp = useNuxtApp()
useHead({ title: () => `${t('auth.confirm.title')} – ${t('app.name')}` })

type State = 'working' | 'done' | 'failed'
const state = ref<State>('working')

// Neuen Link anfordern, falls der Link abgelaufen ist.
const email = ref('')
const resendForm = useFormSubmit()
const resent = ref(false)

onMounted(async () => {
  const userId = String(route.query.userId ?? '')
  const token = String(route.query.token ?? '')
  if (!userId || !token) {
    state.value = 'failed'
    return
  }

  try {
    await nuxtApp.$api.post('/api/auth/confirm-email', { userId, token })
    state.value = 'done'
  } catch {
    state.value = 'failed'
  }
})

async function onResend() {
  const ok = await resendForm.run(() => nuxtApp.$api.post('/api/auth/resend-confirmation', { email: email.value.trim() }).then(() => true))
  resent.value = Boolean(ok)
}
</script>

<template>
  <div class="narrow">
    <h1>{{ $t('auth.confirm.title') }}</h1>

    <p
      v-if="state === 'working'"
      class="muted"
      role="status"
    >
      {{ $t('auth.confirm.working') }}
    </p>

    <template v-else-if="state === 'done'">
      <AlertMessage variant="success">
        {{ $t('auth.confirm.done') }}
      </AlertMessage>
      <NuxtLink
        class="btn btn--primary"
        to="/anmelden"
      >
        {{ $t('auth.toLogin') }}
      </NuxtLink>
    </template>

    <template v-else>
      <AlertMessage variant="error">
        {{ $t('auth.confirm.failed') }}
      </AlertMessage>

      <AlertMessage
        v-if="resent"
        variant="success"
      >
        {{ $t('auth.login.resent') }}
      </AlertMessage>

      <form
        v-else
        method="post"
        class="card stack narrow__card"
        @submit.prevent="onResend"
      >
        <h2>{{ $t('auth.confirm.resendTitle') }}</h2>
        <FormField
          id="confirm-email"
          :label="$t('fields.email')"
          :error="resendForm.fieldError('email')"
        >
          <template #default="{ describedBy, invalid }">
            <input
              id="confirm-email"
              v-model="email"
              class="input"
              type="email"
              name="email"
              autocomplete="email"
              required
              :aria-describedby="describedBy"
              :aria-invalid="invalid"
            >
          </template>
        </FormField>
        <button
          type="submit"
          class="btn btn--primary"
          :disabled="resendForm.disabled.value"
        >
          {{ $t('auth.confirm.resend') }}
        </button>
      </form>
    </template>
  </div>
</template>

<style lang="scss" scoped>
.narrow {
  display: flex;
  max-width: 480px;
  flex-direction: column;
  gap: var(--space-4);
  margin-inline: auto;

  &__card {
    padding: var(--space-5);
  }
}
</style>
