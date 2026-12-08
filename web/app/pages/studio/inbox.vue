<script setup lang="ts">
import { parseApiError } from '~/utils/api'
import { profilePath } from '~/utils/profile'
import { workPath } from '~/utils/works'
import type { InboxResponse, InquiryListResponse } from '~/utils/conversations'

definePageMeta({ middleware: 'auth' })

const { t } = useI18n()
const nuxtApp = useNuxtApp()
const auth = useAuth()
useHead({ title: () => `${t('studio.inbox.title')} – ${t('app.name')}` })

const username = computed(() => auth.user.value?.profile?.username ?? '')
const loading = ref(true)
const loadError = ref(false)
const comments = ref<InboxResponse>({ unseen: 0, items: [] })
const inquiries = ref<InquiryListResponse>({ unread: 0, items: [] })
const message = ref<string | null>(null)

function when(value: string) {
  return new Date(value).toLocaleString('en', { dateStyle: 'medium', timeStyle: 'short' })
}

async function load() {
  try {
    ;[comments.value, inquiries.value] = await Promise.all([
      nuxtApp.$api.get<InboxResponse>('/api/me/comments/inbox'),
      nuxtApp.$api.get<InquiryListResponse>('/api/me/inquiries')
    ])
    // Wer den Posteingang oeffnet, hat die Kommentare gesehen; die Hervorhebung bleibt in dieser Ansicht stehen.
    if (comments.value.unseen > 0) {
      await nuxtApp.$api.post('/api/me/comments/inbox/seen')
    }
  } catch {
    loadError.value = true
  } finally {
    loading.value = false
  }
}

onMounted(load)

async function run(action: () => Promise<unknown>, done?: string) {
  message.value = null
  try {
    await action()
    const [c, i] = await Promise.all([
      nuxtApp.$api.get<InboxResponse>('/api/me/comments/inbox'),
      nuxtApp.$api.get<InquiryListResponse>('/api/me/inquiries')
    ])
    comments.value = { ...c, items: c.items }
    inquiries.value = i
    message.value = done ?? null
  } catch (e) {
    message.value = parseApiError(e).title ?? t('errors.generic')
  }
}

const hide = (id: string, hidden: boolean) =>
  run(() => nuxtApp.$api.put(`/api/me/comments/${id}/hidden`, { hidden }), hidden ? t('comments.hiddenDone') : t('studio.inbox.shown'))
const removeComment = (id: string) => run(() => nuxtApp.$api.delete(`/api/me/comments/${id}`), t('comments.deleted'))
const markRead = (id: string) => run(() => nuxtApp.$api.post(`/api/me/inquiries/${id}/read`))
const removeInquiry = (id: string) => run(() => nuxtApp.$api.delete(`/api/me/inquiries/${id}`), t('studio.inbox.inquiryDeleted'))
</script>

<template>
  <div class="studio">
    <StudioNav />

    <header class="studio__head">
      <div>
        <h1>{{ $t('studio.inbox.title') }}</h1>
        <p class="muted">
          {{ $t('studio.inbox.intro') }}
        </p>
      </div>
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
      {{ $t('studio.inbox.loadFailed') }}
    </AlertMessage>

    <template v-else>
      <AlertMessage
        v-if="message"
        variant="info"
      >
        {{ message }}
      </AlertMessage>

      <section
        class="inbox"
        aria-labelledby="inquiries-title"
      >
        <h2 id="inquiries-title">
          {{ $t('studio.inbox.inquiries') }}<span
            v-if="inquiries.unread"
            class="muted"
          > ({{ $t('studio.inbox.unread', { count: inquiries.unread }) }})</span>
        </h2>
        <p
          v-if="!inquiries.items.length"
          class="muted"
        >
          {{ $t('studio.inbox.noInquiries') }}
        </p>
        <ul
          v-else
          class="inbox__list"
        >
          <li
            v-for="i in inquiries.items"
            :key="i.id"
            class="card inbox__item"
          >
            <p class="inbox__meta">
              <strong>{{ i.senderName }}</strong>
              <a :href="`mailto:${i.senderEmail}`">{{ i.senderEmail }}</a>
              <span class="chip">{{ $t(`inquiry.kinds.${i.kind}`) }}</span>
              <span
                v-if="i.isNew"
                class="chip chip--new"
              >{{ $t('studio.inbox.new') }}</span>
            </p>
            <p
              v-if="i.workTitle"
              class="muted"
            >
              {{ $t('inquiry.about', { title: i.workTitle }) }}
            </p>
            <p class="inbox__text">
              {{ i.message }}
            </p>
            <p class="muted">
              {{ when(i.createdAt) }}
            </p>
            <div class="inbox__actions">
              <button
                v-if="i.isNew"
                class="btn btn--outline"
                type="button"
                @click="markRead(i.id)"
              >
                {{ $t('studio.inbox.markRead') }}<span class="visually-hidden"> {{ $t('comments.by', { name: i.senderName }) }}</span>
              </button>
              <button
                class="btn btn--outline"
                type="button"
                @click="removeInquiry(i.id)"
              >
                {{ $t('comments.delete') }}<span class="visually-hidden"> {{ $t('comments.by', { name: i.senderName }) }}</span>
              </button>
            </div>
          </li>
        </ul>
      </section>

      <section
        class="inbox"
        aria-labelledby="comments-inbox-title"
      >
        <h2 id="comments-inbox-title">
          {{ $t('studio.inbox.comments') }}<span
            v-if="comments.unseen"
            class="muted"
          > ({{ $t('studio.inbox.unread', { count: comments.unseen }) }})</span>
        </h2>
        <p
          v-if="!comments.items.length"
          class="muted"
        >
          {{ $t('studio.inbox.noComments') }}
        </p>
        <ul
          v-else
          class="inbox__list"
        >
          <li
            v-for="c in comments.items"
            :key="c.id"
            class="card inbox__item"
          >
            <p class="inbox__meta">
              <NuxtLink
                v-if="c.authorUsername"
                :to="profilePath(c.authorUsername)"
              >
                <strong>{{ c.authorName }}</strong>
              </NuxtLink>
              <strong v-else>{{ $t('comments.deletedUser') }}</strong>
              <NuxtLink
                v-if="c.workSlug"
                :to="workPath(username, c.workSlug)"
              >
                {{ c.workTitle }}
              </NuxtLink>
              <NuxtLink
                v-else
                :to="profilePath(username)"
              >
                {{ $t('studio.inbox.onProfile') }}
              </NuxtLink>
              <span
                v-if="c.status === 'Hidden'"
                class="chip"
              >{{ $t('studio.inbox.hidden') }}</span>
              <span
                v-if="c.isNew"
                class="chip chip--new"
              >{{ $t('studio.inbox.new') }}</span>
            </p>
            <p class="inbox__text">
              {{ c.body }}
            </p>
            <p class="muted">
              {{ when(c.createdAt) }}
            </p>
            <div class="inbox__actions">
              <button
                class="btn btn--outline"
                type="button"
                @click="hide(c.id, c.status !== 'Hidden')"
              >
                {{ c.status === 'Hidden' ? $t('studio.inbox.show') : $t('comments.hide') }}<span class="visually-hidden"> {{ $t('comments.by', { name: c.authorName || $t('comments.deletedUser') }) }}</span>
              </button>
              <button
                class="btn btn--outline"
                type="button"
                @click="removeComment(c.id)"
              >
                {{ $t('comments.delete') }}<span class="visually-hidden"> {{ $t('comments.by', { name: c.authorName || $t('comments.deletedUser') }) }}</span>
              </button>
            </div>
          </li>
        </ul>
      </section>
    </template>
  </div>
</template>

<style lang="scss" scoped>
.inbox {
  display: grid;
  gap: var(--space-3);
  margin-top: var(--space-5);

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

  &__actions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2);
  }
}
</style>
