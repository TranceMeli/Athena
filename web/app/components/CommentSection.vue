<script setup lang="ts">
import { parseApiError } from '~/utils/api'
import type { CommentItem, CommentList } from '~/utils/conversations'
import { profilePath } from '~/utils/profile'

/**
 * Kommentare unter einem Profil oder Werk. Lesen darf jeder, schreiben nur angemeldete Nutzer.
 * Antworten gehen eine Ebene tief. Autoren bearbeiten und loeschen ihre Kommentare, der Besitzer blendet aus oder loescht,
 * alle anderen melden. Der Bereich wird nur im Browser geladen (er ist persoenlich: "mein Kommentar").
 */
const props = defineProps<{
  username: string
  /** Slug des Werks; ohne Angabe sind es die Kommentare des Profils. */
  slug?: string
}>()

const { t } = useI18n()
const route = useRoute()
const nuxtApp = useNuxtApp()
const auth = useAuth()

const base = computed(() => props.slug
  ? `/api/profiles/${props.username}/works/${props.slug}/comments`
  : `/api/profiles/${props.username}/comments`)

const enabled = ref(true)
const items = ref<CommentItem[]>([])
const loaded = ref(false)
const loadFailed = ref(false)

const isOwner = computed(() => auth.user.value?.profile?.username?.toLowerCase() === props.username.toLowerCase())

async function load() {
  try {
    const result = await nuxtApp.$api.get<CommentList>(base.value)
    enabled.value = result.enabled
    items.value = result.items
    loadFailed.value = false
  } catch {
    loadFailed.value = true
  } finally {
    loaded.value = true
  }
}

onMounted(() => {
  watch(() => [auth.ready.value, auth.user.value?.id], () => {
    if (auth.ready.value) {
      void load()
    }
  }, { immediate: true })
})

// ---------- Schreiben ----------

const MAX = 2000
const draft = ref('')
const replyTo = ref<string | null>(null)
const replyDraft = ref('')
const editing = ref<string | null>(null)
const editDraft = ref('')
const reporting = ref<string | null>(null)
const reportReason = ref('')
const busy = ref(false)
const message = ref<{ kind: 'error' | 'success', text: string } | null>(null)

function fail(e: unknown) {
  const parsed = parseApiError(e)
  message.value = { kind: 'error', text: parsed.fieldErrors.body?.[0] ?? parsed.fieldErrors.reason?.[0] ?? (parsed.status === 429 ? t('errors.rateLimit') : (parsed.title ?? t('errors.generic'))) }
}

async function act(action: () => Promise<unknown>, success?: string) {
  busy.value = true
  message.value = null
  try {
    await action()
    if (success) {
      message.value = { kind: 'success', text: success }
    }
    await load()
    return true
  } catch (e) {
    fail(e)
    return false
  } finally {
    busy.value = false
  }
}

async function post(parentId: string | null, text: string, done: () => void) {
  if (await act(() => nuxtApp.$api.post(base.value, { body: text, parentId }))) {
    done()
  }
}

const sendTop = () => post(null, draft.value, () => { draft.value = '' })
const sendReply = () => post(replyTo.value, replyDraft.value, () => {
  replyTo.value = null
  replyDraft.value = ''
})

function startEdit(c: CommentItem) {
  editing.value = c.id
  editDraft.value = c.body ?? ''
}

async function saveEdit() {
  if (await act(() => nuxtApp.$api.put(`/api/me/comments/${editing.value}`, { body: editDraft.value }))) {
    editing.value = null
  }
}

const remove = (c: CommentItem) => act(() => nuxtApp.$api.delete(`/api/me/comments/${c.id}`), t('comments.deleted'))
const hide = (c: CommentItem) => act(() => nuxtApp.$api.put(`/api/me/comments/${c.id}/hidden`, { hidden: true }), t('comments.hiddenDone'))

async function sendReport() {
  if (await act(() => nuxtApp.$api.post(`/api/me/comments/${reporting.value}/report`, { reason: reportReason.value }), t('comments.reported'))) {
    reporting.value = null
    reportReason.value = ''
  }
}

function toggleReply(id: string) {
  replyTo.value = replyTo.value === id ? null : id
  replyDraft.value = ''
}

function nameOf(entry: CommentItem) {
  return entry.authorName ?? t('comments.deletedUser')
}

function formatDate(value: string) {
  return new Date(value).toLocaleDateString('en', { year: 'numeric', month: 'short', day: 'numeric' })
}

const count = computed(() => items.value.reduce((n, c) => n + (c.deleted ? 0 : 1) + c.replies.length, 0))
</script>

<template>
  <section
    class="comments"
    aria-labelledby="comments-title"
  >
    <h2 id="comments-title">
      {{ $t('comments.title') }}<span
        v-if="loaded && enabled && count"
        class="muted"
      > ({{ count }})</span>
    </h2>

    <ClientOnly>
      <p
        v-if="!loaded"
        class="muted"
        role="status"
      >
        {{ $t('common.loading') }}
      </p>
      <AlertMessage
        v-else-if="loadFailed"
        variant="error"
      >
        {{ $t('comments.loadFailed') }}
      </AlertMessage>
      <p
        v-else-if="!enabled"
        class="muted"
      >
        {{ $t('comments.off') }}
      </p>

      <template v-else>
        <AlertMessage
          v-if="message"
          :variant="message.kind"
        >
          {{ message.text }}
        </AlertMessage>

        <form
          v-if="auth.user.value"
          class="comments__form"
          method="post"
          @submit.prevent="sendTop"
        >
          <FormField
            :id="`comment-new-${slug ?? 'profile'}`"
            :label="$t('comments.write')"
          >
            <template #default="{ describedBy }">
              <textarea
                :id="`comment-new-${slug ?? 'profile'}`"
                v-model="draft"
                rows="3"
                :maxlength="MAX"
                :aria-describedby="describedBy"
              />
            </template>
          </FormField>
          <button
            class="btn btn--primary"
            type="submit"
            :disabled="busy || !draft.trim()"
          >
            {{ $t('comments.post') }}
          </button>
        </form>
        <p
          v-else-if="auth.ready.value"
          class="muted"
        >
          <NuxtLink :to="{ path: '/login', query: { redirect: route.fullPath } }">
            {{ $t('comments.signIn') }}
          </NuxtLink>
        </p>

        <p
          v-if="!items.length"
          class="muted"
        >
          {{ $t('comments.empty') }}
        </p>

        <ul
          v-else
          class="comments__list"
          :aria-label="$t('comments.title')"
        >
          <li
            v-for="c in items"
            :key="c.id"
            class="comment"
          >
            <template
              v-for="entry in [c, ...c.replies]"
              :key="entry.id"
            >
              <article
                :class="['comment__body', { 'comment__body--reply': entry.id !== c.id }]"
              >
                <p
                  v-if="entry.deleted"
                  class="muted"
                >
                  {{ $t('comments.deletedPlaceholder') }}
                </p>
                <template v-else>
                  <header class="comment__head">
                    <NuxtLink
                      v-if="entry.authorUsername"
                      :to="profilePath(entry.authorUsername)"
                    >
                      <strong>{{ entry.authorName }}</strong>
                    </NuxtLink>
                    <strong v-else>{{ $t('comments.deletedUser') }}</strong>
                    <time
                      class="muted"
                      :datetime="entry.createdAt"
                    >{{ formatDate(entry.createdAt) }}</time>
                    <span
                      v-if="entry.editedAt"
                      class="muted"
                    >{{ $t('comments.edited') }}</span>
                  </header>

                  <form
                    v-if="editing === entry.id"
                    method="post"
                    class="comments__form"
                    @submit.prevent="saveEdit"
                  >
                    <FormField
                      :id="`comment-edit-${entry.id}`"
                      :label="$t('comments.edit')"
                    >
                      <template #default="{ describedBy }">
                        <textarea
                          :id="`comment-edit-${entry.id}`"
                          v-model="editDraft"
                          rows="3"
                          :maxlength="MAX"
                          :aria-describedby="describedBy"
                        />
                      </template>
                    </FormField>
                    <div class="comment__actions">
                      <button
                        class="btn btn--primary"
                        type="submit"
                        :disabled="busy || !editDraft.trim()"
                      >
                        {{ $t('comments.save') }}
                      </button>
                      <button
                        class="btn btn--outline"
                        type="button"
                        @click="editing = null"
                      >
                        {{ $t('common.cancel') }}
                      </button>
                    </div>
                  </form>
                  <p
                    v-else
                    class="comment__text"
                  >
                    {{ entry.body }}
                  </p>

                  <div
                    v-if="auth.user.value && editing !== entry.id"
                    class="comment__actions"
                  >
                    <button
                      v-if="entry.id === c.id"
                      class="btn btn--outline comment__btn"
                      type="button"
                      :aria-expanded="replyTo === entry.id"
                      @click="toggleReply(entry.id)"
                    >
                      {{ $t('comments.reply') }}<span class="visually-hidden"> {{ $t('comments.to', { name: nameOf(entry) }) }}</span>
                    </button>
                    <button
                      v-if="entry.mine"
                      class="btn btn--outline comment__btn"
                      type="button"
                      @click="startEdit(entry)"
                    >
                      {{ $t('comments.edit') }}
                    </button>
                    <button
                      v-if="entry.mine || isOwner"
                      class="btn btn--outline comment__btn"
                      type="button"
                      @click="remove(entry)"
                    >
                      {{ $t('comments.delete') }}<span class="visually-hidden"> {{ $t('comments.by', { name: nameOf(entry) }) }}</span>
                    </button>
                    <button
                      v-if="isOwner && !entry.mine"
                      class="btn btn--outline comment__btn"
                      type="button"
                      @click="hide(entry)"
                    >
                      {{ $t('comments.hide') }}<span class="visually-hidden"> {{ $t('comments.by', { name: nameOf(entry) }) }}</span>
                    </button>
                    <button
                      v-if="!entry.mine"
                      class="btn btn--outline comment__btn"
                      type="button"
                      :aria-expanded="reporting === entry.id"
                      @click="reporting = reporting === entry.id ? null : entry.id"
                    >
                      {{ $t('comments.report') }}<span class="visually-hidden"> {{ $t('comments.by', { name: nameOf(entry) }) }}</span>
                    </button>
                  </div>

                  <form
                    v-if="reporting === entry.id"
                    class="comments__form"
                    method="post"
                    @submit.prevent="sendReport"
                  >
                    <FormField
                      :id="`report-${entry.id}`"
                      :label="$t('comments.reportReason')"
                    >
                      <template #default="{ describedBy }">
                        <input
                          :id="`report-${entry.id}`"
                          v-model="reportReason"
                          type="text"
                          maxlength="500"
                          :aria-describedby="describedBy"
                        >
                      </template>
                    </FormField>
                    <button
                      class="btn btn--primary"
                      type="submit"
                      :disabled="busy || !reportReason.trim()"
                    >
                      {{ $t('comments.sendReport') }}
                    </button>
                  </form>
                </template>
              </article>
            </template>

            <form
              v-if="replyTo === c.id"
              class="comments__form comment__reply"
              method="post"
              @submit.prevent="sendReply"
            >
              <FormField
                :id="`reply-${c.id}`"
                :label="$t('comments.yourReply')"
              >
                <template #default="{ describedBy }">
                  <textarea
                    :id="`reply-${c.id}`"
                    v-model="replyDraft"
                    rows="2"
                    :maxlength="MAX"
                    :aria-describedby="describedBy"
                  />
                </template>
              </FormField>
              <button
                class="btn btn--primary"
                type="submit"
                :disabled="busy || !replyDraft.trim()"
              >
                {{ $t('comments.postReply') }}
              </button>
            </form>
          </li>
        </ul>
      </template>
    </ClientOnly>
  </section>
</template>

<style lang="scss" scoped>
.comments {
  display: grid;
  gap: var(--space-4);
  margin-top: var(--space-6);

  &__form {
    display: grid;
    gap: var(--space-3);
    justify-items: start;
    width: min(100%, 40rem);
  }

  &__list {
    display: grid;
    gap: var(--space-4);
    margin: 0;
    padding: 0;
    list-style: none;
  }
}

.comment {
  display: grid;
  gap: var(--space-3);
  padding-bottom: var(--space-4);
  border-bottom: 1px solid var(--line);

  &__body {
    display: grid;
    gap: var(--space-2);

    &--reply {
      margin-inline-start: var(--space-6);
      padding-inline-start: var(--space-4);
      border-inline-start: 2px solid var(--line);
    }
  }

  &__head {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2);
    align-items: baseline;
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

  &__btn {
    min-height: var(--tap-target);
    padding-inline: var(--space-3);
    font-size: 0.875rem;
  }

  &__reply {
    margin-inline-start: var(--space-6);
  }
}
</style>
