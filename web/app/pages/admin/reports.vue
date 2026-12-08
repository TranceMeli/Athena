<script setup lang="ts">
import { parseApiError, statusOf } from '~/utils/api'
import type { AdminReport } from '~/utils/conversations'

definePageMeta({ middleware: 'auth' })

const { t } = useI18n()
const nuxtApp = useNuxtApp()
const auth = useAuth()
useHead({ title: () => `${t('admin.reports.title')} – ${t('app.name')}` })

const isAdmin = computed(() => auth.user.value?.roles.includes('Admin') ?? false)
const loading = ref(true)
const loadError = ref(false)
const items = ref<AdminReport[]>([])
const message = ref<string | null>(null)

async function load() {
  try {
    items.value = await nuxtApp.$api.get<AdminReport[]>('/api/admin/reports')
  } catch (e) {
    loadError.value = statusOf(e) !== 403
  } finally {
    loading.value = false
  }
}

onMounted(() => {
  if (isAdmin.value) {
    void load()
  } else {
    loading.value = false
  }
})

async function resolve(item: AdminReport, action: 'hide' | 'delete' | 'dismiss') {
  message.value = null
  try {
    await nuxtApp.$api.post(`/api/admin/reports/${item.commentId}/resolve`, { action })
    items.value = items.value.filter(r => r.commentId !== item.commentId)
    message.value = t('admin.reports.done')
  } catch (e) {
    message.value = parseApiError(e).title ?? t('errors.generic')
  }
}
</script>

<template>
  <div class="admin">
    <h1>{{ $t('admin.reports.title') }}</h1>
    <p class="muted">
      {{ $t('admin.reports.intro') }}
    </p>

    <AlertMessage
      v-if="!isAdmin"
      variant="error"
    >
      {{ $t('admin.forbidden') }}
    </AlertMessage>
    <p
      v-else-if="loading"
      class="muted"
      role="status"
    >
      {{ $t('common.loading') }}
    </p>
    <AlertMessage
      v-else-if="loadError"
      variant="error"
    >
      {{ $t('admin.reports.loadFailed') }}
    </AlertMessage>
    <template v-else>
      <AlertMessage
        v-if="message"
        variant="info"
      >
        {{ message }}
      </AlertMessage>
      <p
        v-if="!items.length"
        class="muted"
      >
        {{ $t('admin.reports.none') }}
      </p>
      <ul
        v-else
        class="admin__list"
      >
        <li
          v-for="r in items"
          :key="r.commentId"
          class="card admin__item"
        >
          <p class="admin__meta">
            <strong>@{{ r.authorUsername }}</strong>
            <span class="muted">{{ $t('admin.reports.on', { name: r.ownerUsername ?? '?' }) }}</span>
            <span class="chip">{{ $t('admin.reports.count', { count: r.reports }) }}</span>
            <span
              v-if="r.status !== 'Visible'"
              class="chip"
            >{{ r.status }}</span>
          </p>
          <p class="admin__text">
            {{ r.body }}
          </p>
          <ul class="admin__reasons">
            <li
              v-for="reason in r.reasons"
              :key="reason"
            >
              {{ reason }}
            </li>
          </ul>
          <div class="admin__actions">
            <button
              class="btn btn--outline"
              type="button"
              @click="resolve(r, 'dismiss')"
            >
              {{ $t('admin.reports.dismiss') }}
            </button>
            <button
              class="btn btn--outline"
              type="button"
              @click="resolve(r, 'hide')"
            >
              {{ $t('comments.hide') }}
            </button>
            <button
              class="btn btn--danger"
              type="button"
              @click="resolve(r, 'delete')"
            >
              {{ $t('comments.delete') }}
            </button>
          </div>
        </li>
      </ul>
    </template>
  </div>
</template>

<style lang="scss" scoped>
.admin {
  display: grid;
  gap: var(--space-4);

  &__list {
    display: grid;
    gap: var(--space-3);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  &__item {
    display: grid;
    gap: var(--space-2);
  }

  &__meta {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2) var(--space-3);
    align-items: center;
    margin: 0;
  }

  &__text {
    margin: 0;
    max-width: 65ch;
    white-space: pre-wrap;
    overflow-wrap: anywhere;
  }

  &__reasons {
    margin: 0;
    padding-inline-start: var(--space-5);
  }

  &__actions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2);
  }
}
</style>
