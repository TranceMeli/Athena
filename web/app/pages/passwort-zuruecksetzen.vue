<script setup lang="ts">
definePageMeta({ middleware: 'guest' })

const { t } = useI18n()
const route = useRoute()
const nuxtApp = useNuxtApp()
useHead({ title: () => `${t('auth.reset.title')} – ${t('app.name')}` })

const userId = computed(() => String(route.query.userId ?? ''))
const token = computed(() => String(route.query.token ?? ''))
const hasLink = computed(() => userId.value !== '' && token.value !== '')

const newPassword = ref('')
const form = useFormSubmit()
const done = ref(false)
const linkInvalid = ref(false)

async function onSubmit() {
  linkInvalid.value = false
  const ok = await form.run(() => nuxtApp.$api.post('/api/auth/reset-password', {
    userId: userId.value,
    token: token.value,
    newPassword: newPassword.value
  }).then(() => true))

  done.value = Boolean(ok)
  // Ohne Feldfehler ist der Link selbst das Problem (abgelaufen, schon benutzt).
  linkInvalid.value = !ok && form.error.value?.kind === 'problem'
}
</script>

<template>
  <div class="narrow">
    <h1>{{ $t('auth.reset.title') }}</h1>

    <AlertMessage
      v-if="done"
      variant="success"
    >
      {{ $t('auth.reset.done') }}
    </AlertMessage>

    <template v-else-if="!hasLink || linkInvalid">
      <AlertMessage variant="error">
        {{ $t('auth.reset.invalidLink') }}
      </AlertMessage>
      <NuxtLink
        class="btn btn--outline"
        to="/passwort-vergessen"
      >
        {{ $t('auth.reset.requestNew') }}
      </NuxtLink>
    </template>

    <form
      v-else
      method="post"
      class="card stack narrow__card"
      @submit.prevent="onSubmit"
    >
      <AlertMessage
        v-if="form.message.value"
        variant="error"
      >
        {{ form.message.value }}
      </AlertMessage>

      <FormField
        id="reset-password"
        :label="$t('fields.newPassword')"
        :hint="$t('fields.passwordHint')"
        :error="form.fieldError('newPassword')"
      >
        <template #default="{ describedBy, invalid }">
          <input
            id="reset-password"
            v-model="newPassword"
            class="input"
            type="password"
            name="new-password"
            autocomplete="new-password"
            minlength="12"
            maxlength="128"
            required
            :aria-describedby="describedBy"
            :aria-invalid="invalid"
          >
        </template>
      </FormField>

      <button
        type="submit"
        class="btn btn--primary"
        :disabled="form.disabled.value"
      >
        {{ form.pending.value ? $t('auth.reset.pending') : $t('auth.reset.submit') }}
      </button>
    </form>

    <NuxtLink
      v-if="done"
      class="btn btn--primary"
      to="/anmelden"
    >
      {{ $t('auth.toLogin') }}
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

  &__card {
    padding: var(--space-5);
  }
}
</style>
