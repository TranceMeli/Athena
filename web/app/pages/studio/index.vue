<script setup lang="ts">
import { workStatus, type OwnerWorkListItem, type WorkStatus } from '~/utils/works'
import type { OwnerCollectionListItem } from '~/utils/collections'
import type { InboxResponse, InquiryListResponse } from '~/utils/conversations'
import { profilePath } from '~/utils/profile'

/**
 * Studio-Uebersicht: Zahlen zum eigenen Inhalt. ATHENA zaehlt keine Besuche, Aufrufe oder Favoriten:
 * es gibt kein Tracking und keine Statistik ueber Besucher.
 */
definePageMeta({ middleware: 'auth' })

const { t } = useI18n()
const nuxtApp = useNuxtApp()
const auth = useAuth()
useHead({ title: () => `${t('studio.dashboard.title')} – ${t('app.name')}` })

interface Usage { files: number, bytes: number }

const loading = ref(true)
const loadError = ref(false)
const counts = reactive<Record<WorkStatus, number>>({ public: 0, scheduled: 0, draft: 0, private: 0 })
const works = ref(0)
const collections = ref(0)
const unseenComments = ref(0)
const unreadInquiries = ref(0)
const usage = ref<Usage>({ files: 0, bytes: 0 })

onMounted(async () => {
  try {
    const [w, c, inbox, inquiries, media] = await Promise.all([
      nuxtApp.$api.get<OwnerWorkListItem[]>('/api/me/works'),
      nuxtApp.$api.get<OwnerCollectionListItem[]>('/api/me/collections'),
      nuxtApp.$api.get<InboxResponse>('/api/me/comments/inbox'),
      nuxtApp.$api.get<InquiryListResponse>('/api/me/inquiries'),
      nuxtApp.$api.get<Usage>('/api/me/media/usage')
    ])
    works.value = w.length
    for (const item of w) {
      counts[workStatus(item)]++
    }
    collections.value = c.length
    unseenComments.value = inbox.unseen
    unreadInquiries.value = inquiries.unread
    usage.value = media
  } catch {
    loadError.value = true
  } finally {
    loading.value = false
  }
})

const username = computed(() => auth.user.value?.profile?.username ?? '')

function megabytes(bytes: number) {
  return (bytes / (1024 * 1024)).toLocaleString('en', { maximumFractionDigits: 1 })
}
</script>

<template>
  <div class="studio">
    <StudioNav />

    <header class="studio__head">
      <div>
        <h1>{{ $t('studio.dashboard.title') }}</h1>
        <p class="muted">
          {{ $t('studio.dashboard.intro') }}
        </p>
      </div>
      <NuxtLink
        class="btn btn--primary"
        to="/studio/works/new"
      >
        {{ $t('studio.works.new') }}
      </NuxtLink>
    </header>

    <p
      v-if="loading"
      class="muted"
      role="status"
    >
      {{ $t('common.loading') }}
    </p>
    <AlertMessage
      v-else-if="loadError"
      variant="error"
    >
      {{ $t('studio.dashboard.loadFailed') }}
    </AlertMessage>

    <template v-else>
      <section
        class="dash"
        aria-labelledby="dash-content"
      >
        <h2 id="dash-content">
          {{ $t('studio.dashboard.content') }}
        </h2>
        <ul class="dash__grid">
          <li class="card dash__tile">
            <span class="dash__label">{{ $t('studio.dashboard.works') }}</span>
            <strong class="dash__value">{{ works }}</strong>
            <p class="muted">
              {{ $t('studio.dashboard.breakdown', { public: counts.public, scheduled: counts.scheduled, draft: counts.draft, private: counts.private }) }}
            </p>
          </li>
          <li class="card dash__tile">
            <span class="dash__label">{{ $t('studio.dashboard.collections') }}</span>
            <strong class="dash__value">{{ collections }}</strong>
            <NuxtLink to="/studio/collections">
              {{ $t('studio.sections.collections') }}
            </NuxtLink>
          </li>
          <li class="card dash__tile">
            <span class="dash__label">{{ $t('studio.dashboard.newComments') }}</span>
            <strong class="dash__value">{{ unseenComments }}</strong>
            <NuxtLink to="/studio/inbox">
              {{ $t('studio.sections.inbox') }}
            </NuxtLink>
          </li>
          <li class="card dash__tile">
            <span class="dash__label">{{ $t('studio.dashboard.newInquiries') }}</span>
            <strong class="dash__value">{{ unreadInquiries }}</strong>
            <NuxtLink to="/studio/inbox">
              {{ $t('studio.sections.inbox') }}
            </NuxtLink>
          </li>
          <li class="card dash__tile">
            <span class="dash__label">{{ $t('studio.dashboard.storage') }}</span>
            <strong class="dash__value">{{ megabytes(usage.bytes) }} MB</strong>
            <p class="muted">
              {{ $t('studio.dashboard.files', { count: usage.files }) }}
            </p>
          </li>
        </ul>
      </section>

      <p class="muted dash__note">
        {{ $t('studio.dashboard.noTracking') }}
      </p>

      <p v-if="username">
        <NuxtLink :to="profilePath(username)">
          {{ $t('studio.dashboard.viewProfile') }}
        </NuxtLink>
      </p>
    </template>
  </div>
</template>

<style lang="scss" scoped>
.dash {
  display: grid;
  gap: var(--space-3);
  margin-top: var(--space-5);

  &__grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(14rem, 1fr));
    gap: var(--space-3);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  &__tile {
    display: grid;
    gap: var(--space-1);
    align-content: start;

    .dash__label {
      font-weight: 600;
    }

    .dash__value {
      font-size: 2rem;
    }

    p {
      margin: 0;
    }
  }

  &__note {
    margin-top: var(--space-4);
    max-width: 65ch;
  }
}
</style>
