<script setup lang="ts">
import { statusOf } from '~/utils/api'

definePageMeta({ middleware: 'auth' })

interface AuditEvent { at: string, actorUserId: string | null, name: string, detail: string | null }

const { t, locale } = useI18n()
const nuxtApp = useNuxtApp()
const auth = useAuth()
useHead({ title: () => `${t('admin.audit.title')} – ${t('app.name')}` })

const isAdmin = computed(() => auth.user.value?.roles.includes('Admin') ?? false)
const loading = ref(true)
const loadError = ref(false)
const needsMfa = ref(false)
const items = ref<AuditEvent[]>([])
const format = computed(() => new Intl.DateTimeFormat(locale.value, { dateStyle: 'medium', timeStyle: 'short' }))

onMounted(async () => {
  if (!isAdmin.value) {
    loading.value = false
    return
  }
  try {
    items.value = await nuxtApp.$api.get<AuditEvent[]>('/api/admin/audit')
  } catch (e) {
    needsMfa.value = statusOf(e) === 403
    loadError.value = !needsMfa.value
  } finally {
    loading.value = false
  }
})
</script>

<template>
  <div class="audit">
    <h1>{{ $t('admin.audit.title') }}</h1>
    <p
      v-if="!isAdmin"
      class="muted"
    >
      {{ $t('admin.forbidden') }}
    </p>
    <template v-else>
      <p class="muted">
        {{ $t('admin.audit.intro') }}
      </p>
      <AlertMessage
        v-if="needsMfa"
        variant="error"
      >
        {{ $t('admin.mfaNeeded') }}
      </AlertMessage>
      <AlertMessage
        v-if="loadError"
        variant="error"
      >
        {{ $t('admin.audit.loadFailed') }}
      </AlertMessage>
      <p
        v-if="!loading && !needsMfa && !loadError && !items.length"
        class="muted"
      >
        {{ $t('admin.audit.empty') }}
      </p>
      <table
        v-if="items.length"
        class="audit__table"
      >
        <thead>
          <tr>
            <th scope="col">
              {{ $t('admin.audit.when') }}
            </th>
            <th scope="col">
              {{ $t('admin.audit.event') }}
            </th>
            <th scope="col">
              {{ $t('admin.audit.account') }}
            </th>
          </tr>
        </thead>
        <tbody>
          <tr
            v-for="(item, index) in items"
            :key="index"
          >
            <td>{{ format.format(new Date(item.at)) }}</td>
            <td>{{ item.name }}<template v-if="item.detail">: {{ item.detail }}</template></td>
            <td><code>{{ item.actorUserId?.slice(0, 8) ?? '–' }}</code></td>
          </tr>
        </tbody>
      </table>
    </template>
  </div>
</template>

<style lang="scss" scoped>
.audit {
  display: flex;
  max-width: 900px;
  flex-direction: column;
  gap: var(--space-4);
  margin-inline: auto;

  &__table {
    width: 100%;
    border-collapse: collapse;

    th,
    td {
      padding: var(--space-2);
      border-bottom: 1px solid var(--color-border);
      text-align: left;
    }
  }
}
</style>
