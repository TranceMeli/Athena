<script setup lang="ts">
definePageMeta({ middleware: 'guest' })

const { t } = useI18n()
const nuxtApp = useNuxtApp()
useHead({ title: () => `${t('auth.forgot.title')} – ${t('app.name')}` })

const email = ref('')
const form = useFormSubmit()
const done = ref(false)

async function onSubmit() {
  const ok = await form.run(() => nuxtApp.$api.post('/api/auth/forgot-password', { email: email.value.trim() }).then(() => true))
  done.value = Boolean(ok)
}
</script>

<template>
  <div class="narrow">
    <h1>{{ $t('auth.forgot.title') }}</h1>
    <p class="muted">
      {{ $t('auth.forgot.intro') }}
    </p>

    <AlertMessage
      v-if="done"
      variant="success"
    >
      {{ $t('auth.forgot.done') }}
    </AlertMessage>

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
        id="forgot-email"
        :label="$t('fields.email')"
        :error="form.fieldError('email')"
      >
        <template #default="{ describedBy, invalid }">
          <input
            id="forgot-email"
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
        :disabled="form.disabled.value"
      >
        {{ form.pending.value ? $t('auth.forgot.pending') : $t('auth.forgot.submit') }}
      </button>
    </form>

    <NuxtLink to="/anmelden">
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
