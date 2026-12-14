<script setup lang="ts">
import { workStatus, type OwnerWorkListItem, type WorkStatus } from '~/utils/works'
import type { OwnerCollectionListItem } from '~/utils/collections'
import type { InboxResponse, InquiryListResponse } from '~/utils/conversations'
import { profilePath } from '~/utils/profile'

/**
 * Studio overview: numbers about your own content. ATHENA counts no visits, views or favorites:
 * there is no tracking and no statistics about visitors.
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

const statusOrder: WorkStatus[] = ['public', 'scheduled', 'draft', 'private']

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
          <li class="card dash__tile dash__tile--main">
            <span class="dash__label">{{ $t('studio.dashboard.works') }}</span>
            <strong class="dash__value dash__value--big">{{ works }}</strong>
            <div
              class="dash__bar"
              aria-hidden="true"
            >
              <i
                v-for="status in statusOrder"
                :key="status"
                :class="`dash__seg dash__seg--${status}`"
                :style="{ flexGrow: counts[status] }"
              />
            </div>
            <p class="muted">
              {{ $t('studio.dashboard.breakdown', { public: counts.public, scheduled: counts.scheduled, draft: counts.draft, private: counts.private }) }}
            </p>
          </li>
          <li :class="['card', 'dash__tile', { 'dash__tile--hot': unseenComments > 0 }]">
            <span class="dash__label">{{ $t('studio.dashboard.newComments') }}</span>
            <strong class="dash__value">{{ unseenComments }}</strong>
            <NuxtLink to="/studio/inbox">
              {{ $t('studio.sections.inbox') }}
            </NuxtLink>
          </li>
          <li :class="['card', 'dash__tile', { 'dash__tile--hot': unreadInquiries > 0 }]">
            <span class="dash__label">{{ $t('studio.dashboard.newInquiries') }}</span>
            <strong class="dash__value">{{ unreadInquiries }}</strong>
            <NuxtLink to="/studio/inbox">
              {{ $t('studio.sections.inbox') }}
            </NuxtLink>
          </li>
          <li class="card dash__tile">
            <span class="dash__label">{{ $t('studio.dashboard.collections') }}</span>
            <strong class="dash__value">{{ collections }}</strong>
            <NuxtLink to="/studio/collections">
              {{ $t('studio.sections.collections') }}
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
    grid-template-columns: repeat(4, minmax(0, 1fr));
    grid-auto-rows: minmax(8rem, auto);
    gap: var(--space-3);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  // Bento: the main number is big, the rest supplements it.
  &__tile--main {
    grid-column: span 2;
    grid-row: span 2;
  }

  &__tile--hot {
    border-color: var(--accent);
    background: var(--accent);
    color: var(--on-accent);

    a,
    a:hover {
      color: var(--on-accent);
    }

    .muted {
      color: inherit;
    }
  }

  &__bar {
    display: flex;
    gap: 2px;
    height: 8px;
    margin-block: var(--space-3);
    overflow: hidden;
    border-radius: var(--radius-pill);
  }

  &__seg {
    display: block;
    min-width: 0;

    &--public { background: var(--accent); }
    &--scheduled { background: var(--accent-text); }
    &--draft { background: var(--accent-line); }
    &--private { background: var(--line2); }
  }

  &__tile {
    padding: var(--space-4);
    display: grid;
    gap: var(--space-1);
    align-content: start;

    .dash__label {
      font-weight: 600;
    }

    .dash__value {
      font-size: 2rem;
      font-variant-numeric: tabular-nums;

      &--big {
        font-size: 3.25rem;
      }
    }

    p {
      margin: 0;
    }
  }

  @media (width <= 760px) {
    &__grid {
      grid-template-columns: repeat(2, minmax(0, 1fr));
    }
  }

  &__note {
    margin-top: var(--space-4);
    max-width: 65ch;
  }
}
</style>
