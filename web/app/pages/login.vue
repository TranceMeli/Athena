<script setup lang="ts">
import { safeRedirect } from '~/utils/api'

// Anmeldung und Registrierung teilen sich eine Seite (zwei Karten nebeneinander, siehe Mockup).
definePageMeta({ middleware: 'guest', alias: ['/register'] })

const { t } = useI18n()
const route = useRoute()
const auth = useAuth()
const nuxtApp = useNuxtApp()

useHead({ title: () => `${t('auth.login.title')} – ${t('app.name')}` })

// ---------- Anmelden ----------
const login = reactive({ email: '', password: '', code: '' })
const loginForm = useFormSubmit()
const resendState = ref<'idle' | 'sent'>('idle')
const needsCode = computed(() => ['mfa_required', 'invalid_mfa_code'].includes(loginForm.error.value?.code ?? ''))
const needsConfirmation = computed(() => loginForm.error.value?.code === 'email_not_confirmed')

async function onLogin() {
  resendState.value = 'idle'
  const me = await loginForm.run(() => auth.login(login.email, login.password, login.code.trim()))
  if (me) {
    await navigateTo(safeRedirect(route.query.redirect, '/account'))
  }
}

async function resendConfirmation(email: string) {
  await nuxtApp.$api.post('/api/auth/resend-confirmation', { email })
  resendState.value = 'sent'
}

// ---------- Registrieren ----------
const register = reactive({ displayName: '', username: '', email: '', password: '', acceptTerms: false })
const registerForm = useFormSubmit()
const registeredEmail = ref<string | null>(null)

async function onRegister() {
  const email = register.email.trim()
  const done = await registerForm.run(() => nuxtApp.$api.post('/api/auth/register', {
    email,
    password: register.password,
    username: register.username.trim(),
    displayName: register.displayName.trim(),
    acceptTerms: register.acceptTerms
  }).then(() => true))

  if (done) {
    registeredEmail.value = email
    register.password = ''
  }
}
</script>

<template>
  <div class="auth">
    <header class="auth__intro">
      <h1>{{ $t('auth.title') }}</h1>
      <p class="muted">
        {{ $t('auth.subtitle') }}
      </p>
    </header>

    <div class="auth__cards">
      <section
        class="card auth__card"
        aria-labelledby="login-title"
      >
        <h2 id="login-title">
          {{ $t('auth.login.title') }}
        </h2>

        <form
          method="post"
          class="stack"
          @submit.prevent="onLogin"
        >
          <AlertMessage
            v-if="loginForm.message.value"
            variant="error"
          >
            <template v-if="needsConfirmation">
              {{ $t('auth.login.notConfirmed') }}
            </template>
            <template v-else>
              {{ loginForm.message.value }}
            </template>
          </AlertMessage>

          <AlertMessage
            v-if="resendState === 'sent'"
            variant="success"
          >
            {{ $t('auth.login.resent') }}
          </AlertMessage>

          <FormField
            id="login-email"
            :label="$t('fields.email')"
            :error="loginForm.fieldError('email')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="login-email"
                v-model="login.email"
                class="input"
                type="email"
                name="email"
                autocomplete="username"
                required
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
            </template>
          </FormField>

          <FormField
            id="login-password"
            :label="$t('fields.password')"
            :error="loginForm.fieldError('password')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="login-password"
                v-model="login.password"
                class="input"
                type="password"
                name="password"
                autocomplete="current-password"
                required
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
            </template>
          </FormField>

          <FormField
            v-if="needsCode"
            id="login-code"
            :label="$t('auth.login.code')"
            :hint="$t('auth.login.codeHint')"
            :error="loginForm.fieldError('code')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="login-code"
                v-model="login.code"
                class="input"
                type="text"
                name="code"
                inputmode="numeric"
                autocomplete="one-time-code"
                required
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
            </template>
          </FormField>

          <NuxtLink to="/forgot-password">
            {{ $t('auth.login.forgot') }}
          </NuxtLink>

          <button
            type="submit"
            class="btn btn--primary"
            :disabled="loginForm.disabled.value"
          >
            {{ loginForm.pending.value ? $t('auth.login.pending') : $t('auth.login.submit') }}
          </button>

          <button
            v-if="needsConfirmation"
            type="button"
            class="btn btn--outline"
            @click="resendConfirmation(login.email)"
          >
            {{ $t('auth.login.resend') }}
          </button>
        </form>
      </section>

      <section
        id="register"
        class="card auth__card"
        aria-labelledby="register-title"
      >
        <h2 id="register-title">
          {{ $t('auth.register.title') }}
        </h2>

        <div
          v-if="registeredEmail"
          class="stack"
        >
          <AlertMessage variant="success">
            <strong>{{ $t('auth.register.doneTitle') }}</strong><br>
            {{ $t('auth.register.done', { email: registeredEmail }) }}
          </AlertMessage>
          <p class="hint">
            {{ $t('auth.register.doneHint') }}
          </p>
          <button
            type="button"
            class="btn btn--outline"
            @click="resendConfirmation(registeredEmail!)"
          >
            {{ $t('auth.login.resend') }}
          </button>
          <AlertMessage
            v-if="resendState === 'sent'"
            variant="success"
          >
            {{ $t('auth.login.resent') }}
          </AlertMessage>
        </div>

        <form
          v-else
          method="post"
          class="stack"
          @submit.prevent="onRegister"
        >
          <AlertMessage
            v-if="registerForm.message.value"
            variant="error"
          >
            {{ registerForm.message.value }}
          </AlertMessage>

          <FormField
            id="register-name"
            :label="$t('fields.displayName')"
            :error="registerForm.fieldError('displayName')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="register-name"
                v-model="register.displayName"
                class="input"
                type="text"
                name="displayName"
                autocomplete="name"
                maxlength="60"
                required
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
            </template>
          </FormField>

          <FormField
            id="register-username"
            :label="$t('fields.username')"
            :hint="$t('fields.usernameHint')"
            :error="registerForm.fieldError('username')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="register-username"
                v-model="register.username"
                class="input"
                type="text"
                name="username"
                autocomplete="off"
                autocapitalize="none"
                spellcheck="false"
                minlength="3"
                maxlength="30"
                required
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
            </template>
          </FormField>

          <FormField
            id="register-email"
            :label="$t('fields.email')"
            :error="registerForm.fieldError('email')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="register-email"
                v-model="register.email"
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

          <FormField
            id="register-password"
            :label="$t('fields.password')"
            :hint="$t('fields.passwordHint')"
            :error="registerForm.fieldError('password')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="register-password"
                v-model="register.password"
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

          <div class="stack">
            <label class="checkbox">
              <input
                v-model="register.acceptTerms"
                type="checkbox"
                name="acceptTerms"
                required
                :aria-describedby="registerForm.fieldError('acceptTerms') ? 'register-terms-error' : undefined"
                :aria-invalid="Boolean(registerForm.fieldError('acceptTerms'))"
              >
              <span>
                <i18n-t
                  keypath="auth.register.terms"
                  scope="global"
                >
                  <template #terms>
                    <NuxtLink to="/terms">{{ $t('auth.register.termsLink') }}</NuxtLink>
                  </template>
                  <template #privacy>
                    <NuxtLink to="/privacy">{{ $t('auth.register.privacyLink') }}</NuxtLink>
                  </template>
                </i18n-t>
              </span>
            </label>
            <p
              v-if="registerForm.fieldError('acceptTerms')"
              id="register-terms-error"
              class="field-error"
            >
              {{ registerForm.fieldError('acceptTerms') }}
            </p>
          </div>

          <p class="hint">
            {{ $t('auth.register.publicNote') }}
          </p>

          <button
            type="submit"
            class="btn btn--primary"
            :disabled="registerForm.disabled.value"
          >
            {{ registerForm.pending.value ? $t('auth.register.pending') : $t('auth.register.submit') }}
          </button>
        </form>
      </section>
    </div>
  </div>
</template>

<style lang="scss" scoped>
.auth {
  display: flex;
  flex-direction: column;
  gap: var(--space-6);

  &__intro {
    text-align: center;

    p {
      margin-top: var(--space-2);
    }
  }

  &__cards {
    display: grid;
    grid-template-columns: repeat(2, minmax(0, 1fr));
    gap: var(--space-6);
    align-items: start;

    @media (width <= 800px) {
      grid-template-columns: minmax(0, 1fr);
    }
  }

  &__card {
    padding: var(--space-6);

    h2 {
      margin-bottom: var(--space-5);
    }
  }
}
</style>
