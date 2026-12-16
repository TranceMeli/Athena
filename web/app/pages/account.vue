<script setup lang="ts">
import { describeUserAgent } from '~/utils/device'
import type { SessionInfo } from '~/utils/api'

definePageMeta({ middleware: 'auth' })

const { t, locale } = useI18n()
const nuxtApp = useNuxtApp()
const auth = useAuth()
useHead({ title: () => `${t('account.title')} – ${t('app.name')}` })

// If the user is signed out elsewhere (session ended), the page leaves the protected area.
const accountDeleted = ref(false)
watch(() => auth.user.value, async (user) => {
  if (!user && !accountDeleted.value) {
    await navigateTo('/login')
  }
})

const dateFormat = computed(() => new Intl.DateTimeFormat(locale.value, { dateStyle: 'medium', timeStyle: 'short' }))
const formatDate = (iso: string) => dateFormat.value.format(new Date(iso))

// ---------- Change email ----------
const emailForm = useFormSubmit()
const email = reactive({ newEmail: '', currentPassword: '' })
const emailRequested = ref(false)

async function onChangeEmail() {
  emailRequested.value = false
  const ok = await emailForm.run(() => nuxtApp.$api.post('/api/auth/change-email', { ...email, newEmail: email.newEmail.trim() }).then(() => true))
  if (ok) {
    emailRequested.value = true
    email.newEmail = ''
    email.currentPassword = ''
  }
}

// ---------- Change password ----------
const passwordForm = useFormSubmit()
const password = reactive({ currentPassword: '', newPassword: '' })
const passwordChanged = ref(false)

async function onChangePassword() {
  passwordChanged.value = false
  const ok = await passwordForm.run(() => nuxtApp.$api.post('/api/auth/change-password', { ...password }).then(() => true))
  if (ok) {
    passwordChanged.value = true
    password.currentPassword = ''
    password.newPassword = ''
    await loadSessions() // all other sessions were ended
  }
}

// ---------- Sessions ----------
const sessions = ref<SessionInfo[]>([])
const sessionsLoaded = ref(false)
const sessionsError = ref(false)
const sessionForm = useFormSubmit()

async function loadSessions() {
  try {
    sessions.value = await nuxtApp.$api.get<SessionInfo[]>('/api/auth/sessions')
    sessionsError.value = false
  } catch {
    sessionsError.value = true
  } finally {
    sessionsLoaded.value = true
  }
}

function deviceLabel(session: SessionInfo): string {
  const { browser, os } = describeUserAgent(session.userAgent)
  if (browser && os) {
    return t('account.sessions.device', { browser, os })
  }
  return browser ? t('account.sessions.deviceBrowserOnly', { browser }) : t('account.sessions.unknownDevice')
}

async function revoke(session: SessionInfo) {
  const ok = await sessionForm.run(() => nuxtApp.$api.delete(`/api/auth/sessions/${session.id}`).then(() => true))
  if (ok) {
    await loadSessions()
  }
}

async function onLogout() {
  await auth.logout()
}

async function onLogoutAll() {
  await sessionForm.run(() => auth.logoutAll())
}

onMounted(loadSessions)

// ---------- Meine Daten ----------
const exportBusy = ref(false)
const exportError = ref(false)

/** Downloads the JSON file with all own data (the API answers only when signed in, cookies are sent along). */
async function onExport() {
  exportBusy.value = true
  exportError.value = false
  try {
    const response = await fetch('/api/me/export', { credentials: 'include' })
    if (!response.ok) {
      throw new Error(String(response.status))
    }
    const url = URL.createObjectURL(await response.blob())
    const link = document.createElement('a')
    link.href = url
    link.download = 'athena-export.json'
    link.click()
    URL.revokeObjectURL(url)
  } catch {
    exportError.value = true
  } finally {
    exportBusy.value = false
  }
}

/** Downloads all own files as a ZIP. */
async function onExportMedia() {
  exportBusy.value = true
  exportError.value = false
  try {
    const response = await fetch('/api/me/export/media', { credentials: 'include' })
    if (!response.ok) {
      throw new Error(String(response.status))
    }
    const url = URL.createObjectURL(await response.blob())
    const link = document.createElement('a')
    link.href = url
    link.download = 'athena-files.zip'
    link.click()
    URL.revokeObjectURL(url)
  } catch {
    exportError.value = true
  } finally {
    exportBusy.value = false
  }
}

// ---------- Two-step verification ----------
interface MfaStatus { enabled: boolean, recoveryCodesLeft: number, isAdmin: boolean }
const mfa = ref<MfaStatus | null>(null)
const mfaSetup = ref<{ key: string, uri: string } | null>(null)
const mfaRecoveryCodes = ref<string[]>([])
const mfaForm = useFormSubmit()
const mfaCode = ref('')
const mfaPassword = ref('')
const mfaSetupPassword = ref('')

async function loadMfa() {
  try {
    mfa.value = await nuxtApp.$api.get<MfaStatus>('/api/me/mfa/status')
  } catch {
    mfa.value = null
  }
}

async function startMfa() {
  mfaSetup.value = await mfaForm.run(() => nuxtApp.$api.post<{ key: string, uri: string }>('/api/me/mfa/setup', { password: mfaSetupPassword.value })) ?? null
  mfaSetupPassword.value = ''
}

async function enableMfa() {
  const result = await mfaForm.run(() => nuxtApp.$api.post<{ recoveryCodes: string[] }>('/api/me/mfa/enable', { code: mfaCode.value }))
  if (result) {
    mfaRecoveryCodes.value = result.recoveryCodes
    mfaSetup.value = null
    mfaCode.value = ''
    await loadMfa()
  }
}

async function disableMfa() {
  const ok = await mfaForm.run(() => nuxtApp.$api.post('/api/me/mfa/disable', { password: mfaPassword.value, code: mfaCode.value }).then(() => true))
  if (ok !== undefined || !mfaForm.error.value) {
    mfaCode.value = ''
    mfaPassword.value = ''
    mfaRecoveryCodes.value = []
    await loadMfa()
  }
}

onMounted(() => { void loadMfa() })

// ---------- Delete account ----------
const deleteForm = useFormSubmit()
const deletion = reactive({ password: '', confirm: false })

async function onDeleteAccount() {
  const ok = await deleteForm.run(() => nuxtApp.$api.delete('/api/me/account', { password: deletion.password }).then(() => true))
  if (ok) {
    accountDeleted.value = true
    sessionHint.clear()
    auth.user.value = null
    await navigateTo('/account-deleted')
  }
}
</script>

<template>
  <div
    v-if="auth.user.value"
    class="account"
  >
    <header class="account__head">
      <div>
        <h1>{{ $t('account.title') }}</h1>
        <p class="muted">
          {{ $t('account.signedInAs', { name: auth.user.value.profile?.displayName ?? auth.user.value.email }) }}
          <template v-if="auth.user.value.profile">
            (@{{ auth.user.value.profile.username }})
          </template>
        </p>
      </div>
      <button
        type="button"
        class="btn btn--outline"
        @click="onLogout"
      >
        {{ $t('account.logout') }}
      </button>
    </header>

    <section
      class="card account__card"
      aria-labelledby="email-title"
    >
      <h2 id="email-title">
        {{ $t('account.email.title') }}
      </h2>
      <p class="muted">
        {{ $t('account.email.intro', { email: auth.user.value.email }) }}
      </p>

      <AlertMessage
        v-if="emailRequested"
        variant="success"
      >
        {{ $t('account.email.done') }}
      </AlertMessage>

      <form
        method="post"
        class="stack"
        @submit.prevent="onChangeEmail"
      >
        <AlertMessage
          v-if="emailForm.message.value"
          variant="error"
        >
          {{ emailForm.message.value }}
        </AlertMessage>

        <FormField
          id="account-new-email"
          :label="$t('fields.newEmail')"
          :error="emailForm.fieldError('newEmail')"
        >
          <template #default="{ describedBy, invalid }">
            <input
              id="account-new-email"
              v-model="email.newEmail"
              class="input"
              type="email"
              name="new-email"
              autocomplete="email"
              required
              :aria-describedby="describedBy"
              :aria-invalid="invalid"
            >
          </template>
        </FormField>

        <FormField
          id="account-email-password"
          :label="$t('fields.currentPassword')"
          :error="emailForm.fieldError('currentPassword')"
        >
          <template #default="{ describedBy, invalid }">
            <input
              id="account-email-password"
              v-model="email.currentPassword"
              class="input"
              type="password"
              name="current-password"
              autocomplete="current-password"
              required
              :aria-describedby="describedBy"
              :aria-invalid="invalid"
            >
          </template>
        </FormField>

        <div>
          <button
            type="submit"
            class="btn btn--primary"
            :disabled="emailForm.disabled.value"
          >
            {{ emailForm.pending.value ? $t('account.email.pending') : $t('account.email.submit') }}
          </button>
        </div>
      </form>
    </section>

    <section
      class="card account__card"
      aria-labelledby="password-title"
    >
      <h2 id="password-title">
        {{ $t('account.password.title') }}
      </h2>
      <p class="muted">
        {{ $t('account.password.intro') }}
      </p>

      <AlertMessage
        v-if="passwordChanged"
        variant="success"
      >
        {{ $t('account.password.done') }}
      </AlertMessage>

      <form
        method="post"
        class="stack"
        @submit.prevent="onChangePassword"
      >
        <AlertMessage
          v-if="passwordForm.message.value"
          variant="error"
        >
          {{ passwordForm.message.value }}
        </AlertMessage>

        <FormField
          id="account-current-password"
          :label="$t('fields.currentPassword')"
          :error="passwordForm.fieldError('currentPassword')"
        >
          <template #default="{ describedBy, invalid }">
            <input
              id="account-current-password"
              v-model="password.currentPassword"
              class="input"
              type="password"
              name="current-password"
              autocomplete="current-password"
              required
              :aria-describedby="describedBy"
              :aria-invalid="invalid"
            >
          </template>
        </FormField>

        <FormField
          id="account-new-password"
          :label="$t('fields.newPassword')"
          :hint="$t('fields.passwordHint')"
          :error="passwordForm.fieldError('newPassword')"
        >
          <template #default="{ describedBy, invalid }">
            <input
              id="account-new-password"
              v-model="password.newPassword"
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

        <div>
          <button
            type="submit"
            class="btn btn--primary"
            :disabled="passwordForm.disabled.value"
          >
            {{ passwordForm.pending.value ? $t('account.password.pending') : $t('account.password.submit') }}
          </button>
        </div>
      </form>
    </section>

    <section
      class="card account__card"
      aria-labelledby="sessions-title"
    >
      <h2 id="sessions-title">
        {{ $t('account.sessions.title') }}
      </h2>
      <p class="muted">
        {{ $t('account.sessions.intro') }}
      </p>

      <AlertMessage
        v-if="sessionsError"
        variant="error"
      >
        {{ $t('account.sessions.loadFailed') }}
      </AlertMessage>

      <AlertMessage
        v-if="sessionForm.message.value"
        variant="error"
      >
        {{ sessionForm.message.value }}
      </AlertMessage>

      <ul
        v-if="sessions.length"
        class="sessions"
      >
        <li
          v-for="session in sessions"
          :key="session.id"
          class="sessions__item"
        >
          <div class="sessions__info">
            <p class="sessions__device">
              {{ deviceLabel(session) }}
              <span
                v-if="session.isCurrent"
                class="badge badge--ok"
              >
                {{ $t('account.sessions.current') }}
              </span>
            </p>
            <p class="muted sessions__meta">
              {{ $t('account.sessions.lastUsed', { date: formatDate(session.lastSeenAt) }) }}
              ·
              {{ $t('account.sessions.started', { date: formatDate(session.startedAt) }) }}
            </p>
          </div>
          <button
            v-if="!session.isCurrent"
            type="button"
            class="btn btn--outline"
            :aria-label="$t('account.sessions.revokeLabel', { device: deviceLabel(session) })"
            @click="revoke(session)"
          >
            {{ $t('account.sessions.revoke') }}
          </button>
        </li>
      </ul>
      <p
        v-else-if="sessionsLoaded && !sessionsError"
        class="muted"
      >
        {{ $t('account.sessions.empty') }}
      </p>

      <div>
        <button
          type="button"
          class="btn btn--danger"
          @click="onLogoutAll"
        >
          {{ $t('account.sessions.revokeAll') }}
        </button>
      </div>
    </section>

    <section
      class="card account__card"
      aria-labelledby="mfa-title"
    >
      <h2 id="mfa-title">
        {{ $t('account.mfa.title') }}
      </h2>
      <p class="muted">
        {{ mfa?.isAdmin ? $t('account.mfa.introAdmin') : $t('account.mfa.intro') }}
      </p>
      <AlertMessage
        v-if="mfaForm.message.value"
        variant="error"
      >
        {{ mfaForm.message.value }}
      </AlertMessage>

      <template v-if="mfaRecoveryCodes.length">
        <AlertMessage variant="success">
          {{ $t('account.mfa.recoveryIntro') }}
        </AlertMessage>
        <ul class="account__codes">
          <li
            v-for="code in mfaRecoveryCodes"
            :key="code"
          >
            <code>{{ code }}</code>
          </li>
        </ul>
      </template>

      <template v-if="mfa && !mfa.enabled">
        <form
          v-if="!mfaSetup"
          class="account__form"
          @submit.prevent="startMfa"
        >
          <FormField
            id="mfa-setup-password"
            :label="$t('account.mfa.passwordToStart')"
            :error="mfaForm.fieldError('currentPassword')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="mfa-setup-password"
                v-model="mfaSetupPassword"
                class="input"
                type="password"
                autocomplete="current-password"
                required
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
            </template>
          </FormField>
          <button
            type="submit"
            class="btn btn--outline"
            :disabled="mfaForm.disabled.value"
          >
            {{ $t('account.mfa.start') }}
          </button>
        </form>
        <form
          v-else
          class="account__form"
          @submit.prevent="enableMfa"
        >
          <p>{{ $t('account.mfa.scan') }}</p>
          <p><code>{{ mfaSetup.key }}</code></p>
          <FormField
            id="mfa-enable-code"
            :label="$t('account.mfa.code')"
            :error="mfaForm.fieldError('code')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="mfa-enable-code"
                v-model="mfaCode"
                class="input"
                type="text"
                inputmode="numeric"
                autocomplete="one-time-code"
                required
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
            </template>
          </FormField>
          <button
            type="submit"
            class="btn btn--primary"
            :disabled="mfaForm.disabled.value"
          >
            {{ $t('account.mfa.enable') }}
          </button>
        </form>
      </template>

      <form
        v-else-if="mfa"
        class="account__form"
        @submit.prevent="disableMfa"
      >
        <p>{{ $t('account.mfa.on', { count: mfa.recoveryCodesLeft }) }}</p>
        <FormField
          id="mfa-disable-password"
          :label="$t('fields.password')"
        >
          <template #default="{ describedBy }">
            <input
              id="mfa-disable-password"
              v-model="mfaPassword"
              class="input"
              type="password"
              autocomplete="current-password"
              required
              :aria-describedby="describedBy"
            >
          </template>
        </FormField>
        <FormField
          id="mfa-disable-code"
          :label="$t('account.mfa.code')"
          :error="mfaForm.fieldError('code')"
        >
          <template #default="{ describedBy, invalid }">
            <input
              id="mfa-disable-code"
              v-model="mfaCode"
              class="input"
              type="text"
              autocomplete="one-time-code"
              required
              :aria-describedby="describedBy"
              :aria-invalid="invalid"
            >
          </template>
        </FormField>
        <button
          type="submit"
          class="btn btn--outline"
          :disabled="mfaForm.disabled.value"
        >
          {{ $t('account.mfa.disable') }}
        </button>
      </form>
    </section>

    <section
      class="card account__card"
      aria-labelledby="data-title"
    >
      <h2 id="data-title">
        {{ $t('account.data.title') }}
      </h2>
      <p class="muted">
        {{ $t('account.data.intro') }}
      </p>
      <AlertMessage
        v-if="exportError"
        variant="error"
      >
        {{ $t('account.data.failed') }}
      </AlertMessage>
      <div class="account__actions">
        <button
          type="button"
          class="btn btn--outline"
          :disabled="exportBusy"
          @click="onExport"
        >
          {{ $t('account.data.download') }}
        </button>
        <button
          type="button"
          class="btn btn--outline"
          :disabled="exportBusy"
          @click="onExportMedia"
        >
          {{ $t('account.data.downloadFiles') }}
        </button>
      </div>
    </section>

    <section
      class="card account__card"
      aria-labelledby="delete-title"
    >
      <h2 id="delete-title">
        {{ $t('account.delete.title') }}
      </h2>
      <p class="muted">
        {{ $t('account.delete.intro') }}
      </p>
      <form
        class="account__form"
        method="post"
        novalidate
        @submit.prevent="onDeleteAccount"
      >
        <AlertMessage
          v-if="deleteForm.message.value && !deleteForm.fieldError('password') && !deleteForm.fieldError('currentPassword')"
          variant="error"
        >
          {{ deleteForm.message.value }}
        </AlertMessage>
        <FormField
          id="delete-password"
          :label="$t('account.delete.password')"
          :error="deleteForm.fieldError('password') ?? deleteForm.fieldError('currentPassword')"
        >
          <template #default="{ describedBy, invalid }">
            <input
              id="delete-password"
              v-model="deletion.password"
              type="password"
              autocomplete="current-password"
              :aria-describedby="describedBy"
              :aria-invalid="invalid"
            >
          </template>
        </FormField>
        <label class="checkbox">
          <input
            v-model="deletion.confirm"
            type="checkbox"
          >
          <span>{{ $t('account.delete.confirm') }}</span>
        </label>
        <div>
          <button
            type="submit"
            class="btn btn--danger"
            :disabled="deleteForm.disabled.value || !deletion.confirm || !deletion.password"
          >
            {{ $t('account.delete.submit') }}
          </button>
        </div>
      </form>
    </section>
  </div>
</template>

<style lang="scss" scoped>
.account {
  display: flex;
  max-width: 720px;
  flex-direction: column;
  gap: var(--space-5);
  margin-inline: auto;

  &__head {
    display: flex;
    flex-wrap: wrap;
    align-items: flex-start;
    justify-content: space-between;
    gap: var(--space-4);
  }

  &__actions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-3);
  }

  &__codes {
    display: grid;
    padding: 0;
    margin: 0;
    gap: var(--space-2);
    grid-template-columns: repeat(auto-fill, minmax(11rem, 1fr));
    list-style: none;
  }

  &__form {
    display: flex;
    flex-direction: column;
    gap: var(--space-3);
  }

  &__card {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    padding: var(--space-5);
  }
}

.sessions {
  display: flex;
  flex-direction: column;
  gap: var(--space-3);
  margin: 0;
  padding: 0;
  list-style: none;

  &__item {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: var(--space-3);
    padding: var(--space-3) var(--space-4);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);
    background: var(--surface2);
  }

  &__device {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-2);
    color: var(--text);
    font-weight: 600;
  }

  &__meta {
    font-size: 0.875rem;
  }
}
</style>
