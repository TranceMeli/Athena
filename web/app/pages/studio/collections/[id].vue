<script setup lang="ts">
import { parseApiError } from '~/utils/api'
import {
  COLLECTION_DESCRIPTION_MAX_LENGTH,
  COLLECTION_MAX_WORKS,
  COLLECTION_TITLE_MAX_LENGTH,
  collectionPath,
  moveItem,
  sharedCollectionPath,
  type CollectionKind,
  type OwnerCollection
} from '~/utils/collections'
import { fromLocalInput, toLocalInput, workStatus, type CreatedShareLink, type OwnerWorkListItem, type Visibility } from '~/utils/works'

definePageMeta({ middleware: 'auth' })

const route = useRoute()
const { t } = useI18n()
const nuxtApp = useNuxtApp()
const auth = useAuth()

const collectionId = computed(() => String(route.params.id ?? ''))
const isNew = computed(() => collectionId.value === 'new')
useHead({ title: () => `${isNew.value ? t('studio.collections.newTitle') : t('studio.collections.editTitle')} – ${t('app.name')}` })

const loading = ref(true)
const loadError = ref(false)
const owner = ref<OwnerCollection | null>(null)
const allWorks = ref<OwnerWorkListItem[]>([])

const form = reactive({
  kind: 'Collection' as CollectionKind,
  title: '',
  description: '',
  visibility: 'Draft' as Visibility,
  publishAt: ''
})

const saveForm = useFormSubmit()
const saved = ref(route.query.created === '1')

function applyOwner(value: OwnerCollection) {
  owner.value = value
  form.kind = value.collection.kind
  form.title = value.collection.title
  form.description = value.collection.description ?? ''
  form.visibility = value.visibility
  form.publishAt = toLocalInput(value.publishAt)
  selected.value = value.collection.works.map(w => w.id)
}

const selected = ref<string[]>([])

onMounted(async () => {
  try {
    allWorks.value = await nuxtApp.$api.get<OwnerWorkListItem[]>('/api/me/works')
    if (!isNew.value) {
      applyOwner(await nuxtApp.$api.get<OwnerCollection>(`/api/me/collections/${collectionId.value}`))
    }
  } catch {
    loadError.value = true
  } finally {
    loading.value = false
  }
})

const kindWord = computed(() => t(`studio.collections.kindWord.${form.kind}`))

async function onSave() {
  saved.value = false
  const payload = {
    kind: form.kind,
    title: form.title,
    description: form.description,
    visibility: form.visibility,
    publishAt: form.visibility === 'Draft' ? fromLocalInput(form.publishAt) : null
  }
  const result = await saveForm.run(() => isNew.value
    ? nuxtApp.$api.post<OwnerCollection>('/api/me/collections', payload)
    : nuxtApp.$api.put<OwnerCollection>(`/api/me/collections/${collectionId.value}`, payload))
  if (!result) {
    return
  }
  if (isNew.value) {
    // Werke lassen sich erst zuordnen, wenn es die Sammlung gibt: direkt zur Bearbeitung wechseln.
    await navigateTo({ path: `/studio/collections/${result.collection.id}`, query: { created: '1' } }, { replace: true })
    return
  }
  applyOwner(result)
  saved.value = true
}

// ---------- Werke ----------

const workById = computed(() => new Map(allWorks.value.map(w => [w.work.id, w])))
const members = computed(() => selected.value.map(id => workById.value.get(id)).filter((w): w is OwnerWorkListItem => Boolean(w)))
const available = computed(() => allWorks.value.filter(w => !selected.value.includes(w.work.id)))
const worksBusy = ref(false)
const worksError = ref<string | null>(null)
const worksNotice = ref<string | null>(null)
const worksDirty = ref(false)

function add(id: string) {
  selected.value = [...selected.value, id]
  worksDirty.value = true
  worksNotice.value = null
}

function remove(id: string) {
  selected.value = selected.value.filter(x => x !== id)
  worksDirty.value = true
  worksNotice.value = null
}

function move(index: number, delta: -1 | 1) {
  selected.value = moveItem(selected.value, index, delta)
  worksDirty.value = true
  worksNotice.value = null
}

async function saveWorks() {
  worksBusy.value = true
  worksError.value = null
  worksNotice.value = null
  try {
    applyOwner(await nuxtApp.$api.put<OwnerCollection>(`/api/me/collections/${collectionId.value}/works`, { workIds: selected.value }))
    worksDirty.value = false
    worksNotice.value = t('studio.collections.works.saved')
  } catch (e) {
    const parsed = parseApiError(e)
    worksError.value = parsed.fieldErrors.workIds?.[0] ?? parsed.title ?? t('errors.generic')
  } finally {
    worksBusy.value = false
  }
}

// ---------- Freundes-Link ----------

const expiry = ref<'never' | '1' | '7' | '30'>('never')
const shareBusy = ref(false)
const shareError = ref<string | null>(null)
const shareUrl = ref<string | null>(null)
const copied = ref(false)

async function createShareLink() {
  if (!owner.value) {
    return
  }
  shareError.value = null
  copied.value = false
  shareBusy.value = true
  try {
    const body = expiry.value === 'never' ? undefined : { expiresInDays: Number(expiry.value) }
    const created = await nuxtApp.$api.post<CreatedShareLink>(`/api/me/collections/${collectionId.value}/share-link`, body)
    owner.value.shareLink = { createdAt: created.createdAt, expiresAt: created.expiresAt }
    shareUrl.value = `${window.location.origin}${sharedCollectionPath(created.token)}`
  } catch (e) {
    shareError.value = parseApiError(e).title ?? t('errors.generic')
  } finally {
    shareBusy.value = false
  }
}

async function revokeShareLink() {
  if (!owner.value) {
    return
  }
  shareError.value = null
  shareBusy.value = true
  try {
    await nuxtApp.$api.delete(`/api/me/collections/${collectionId.value}/share-link`)
    owner.value.shareLink = null
    shareUrl.value = null
  } catch (e) {
    shareError.value = parseApiError(e).title ?? t('errors.generic')
  } finally {
    shareBusy.value = false
  }
}

async function copyShareUrl() {
  try {
    await navigator.clipboard.writeText(shareUrl.value ?? '')
    copied.value = true
  } catch {
    copied.value = false // Kopieren nicht erlaubt: der Link steht im Feld und laesst sich markieren.
  }
}

function formatDate(iso: string): string {
  return new Intl.DateTimeFormat('en', { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(iso))
}

// ---------- Loeschen ----------

const confirmingDelete = ref(false)
const deleteBusy = ref(false)
const deleteError = ref<string | null>(null)

async function deleteCollection() {
  deleteBusy.value = true
  deleteError.value = null
  try {
    await nuxtApp.$api.delete(`/api/me/collections/${collectionId.value}`)
    await navigateTo('/studio/collections', { replace: true })
  } catch (e) {
    deleteError.value = parseApiError(e).title ?? t('errors.generic')
    deleteBusy.value = false
  }
}

const publicPath = computed(() => {
  const username = auth.user.value?.profile?.username
  return owner.value?.isLive && username ? collectionPath(username, owner.value.collection.slug) : null
})
</script>

<template>
  <div class="studio">
    <StudioNav />

    <p
      v-if="loading"
      class="muted"
      role="status"
    >
      {{ $t('common.loading') }}
    </p>
    <AlertMessage
      v-else-if="loadError || (!isNew && !owner)"
      variant="error"
    >
      {{ $t('studio.collections.loadOneFailed') }}
    </AlertMessage>

    <template v-else>
      <header class="studio__head">
        <div>
          <h1>{{ isNew ? $t('studio.collections.newTitle') : $t('studio.collections.editTitle') }}</h1>
          <p class="muted">
            {{ $t('studio.collections.editIntro') }}
          </p>
        </div>
        <div class="studio__actions">
          <NuxtLink
            class="btn btn--outline"
            to="/studio/collections"
          >
            {{ $t('studio.collections.back') }}
          </NuxtLink>
          <NuxtLink
            v-if="publicPath"
            class="btn btn--outline"
            :to="publicPath"
          >
            {{ $t('studio.collections.viewPublic') }}
          </NuxtLink>
        </div>
      </header>

      <form
        method="post"
        class="stack"
        @submit.prevent="onSave"
      >
        <AlertMessage
          v-if="saveForm.message.value"
          variant="error"
        >
          {{ saveForm.message.value }}
        </AlertMessage>

        <section
          class="card studio__card"
          aria-labelledby="col-details"
        >
          <h2 id="col-details">
            {{ $t('studio.collections.details') }}
          </h2>

          <fieldset
            v-if="isNew"
            class="choices"
          >
            <legend>{{ $t('studio.collections.kindLegend') }}</legend>
            <label
              v-for="option in (['Collection', 'Series'] as const)"
              :key="option"
              class="choices__option"
            >
              <input
                v-model="form.kind"
                type="radio"
                name="kind"
                :value="option"
              >
              <span>
                <strong>{{ $t(`collections.kind.${option}`) }}</strong>
                <span class="hint">{{ $t(`studio.collections.kindHint.${option}`) }}</span>
              </span>
            </label>
          </fieldset>
          <p
            v-else
            class="hint"
          >
            {{ $t(`studio.collections.kindFixed.${form.kind}`) }}
          </p>

          <FormField
            id="col-title"
            :label="$t('studio.works.details.name')"
            :error="saveForm.fieldError('title')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="col-title"
                v-model="form.title"
                class="input"
                type="text"
                name="title"
                required
                :maxlength="COLLECTION_TITLE_MAX_LENGTH"
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
            </template>
          </FormField>

          <FormField
            id="col-description"
            :label="$t('studio.works.details.description')"
            :hint="$t('studio.collections.descriptionHint', { count: form.description.length, max: COLLECTION_DESCRIPTION_MAX_LENGTH })"
            :error="saveForm.fieldError('description')"
          >
            <template #default="{ describedBy, invalid }">
              <textarea
                id="col-description"
                v-model="form.description"
                class="input studio__textarea"
                name="description"
                rows="4"
                :maxlength="COLLECTION_DESCRIPTION_MAX_LENGTH"
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              />
            </template>
          </FormField>
        </section>

        <section
          class="card studio__card"
          aria-labelledby="col-visibility"
        >
          <h2 id="col-visibility">
            {{ $t('studio.works.visibility.title') }}
          </h2>
          <fieldset class="choices">
            <legend class="visually-hidden">
              {{ $t('studio.works.visibility.title') }}
            </legend>
            <label
              v-for="option in (['Draft', 'Public', 'Private'] as const)"
              :key="option"
              class="choices__option"
            >
              <input
                v-model="form.visibility"
                type="radio"
                name="visibility"
                :value="option"
              >
              <span>
                <strong>{{ $t(`studio.works.visibility.${option}`) }}</strong>
                <span class="hint">{{ $t(`studio.collections.visibility.${option}Hint`) }}</span>
              </span>
            </label>
          </fieldset>
          <FormField
            id="col-publish-at"
            :label="$t('studio.works.visibility.publishAt')"
            :hint="form.visibility === 'Draft' ? $t('studio.works.visibility.publishAtHint') : $t('studio.works.visibility.publishAtOnlyDraft')"
            :error="saveForm.fieldError('publishAt')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="col-publish-at"
                v-model="form.publishAt"
                class="input"
                type="datetime-local"
                name="publishAt"
                :disabled="form.visibility !== 'Draft'"
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
            </template>
          </FormField>
        </section>

        <AlertMessage
          v-if="saved"
          variant="success"
        >
          {{ $t('studio.collections.saved') }}
        </AlertMessage>

        <div>
          <button
            type="submit"
            class="btn btn--primary"
            :disabled="saveForm.disabled.value"
          >
            {{ saveForm.pending.value ? $t('studio.works.saving') : $t('studio.collections.save') }}
          </button>
        </div>
      </form>

      <template v-if="owner">
        <section
          class="card studio__card"
          aria-labelledby="col-works"
        >
          <h2 id="col-works">
            {{ $t('studio.collections.works.title') }}
          </h2>
          <p class="muted">
            {{ $t('studio.collections.works.intro', { kind: kindWord, max: COLLECTION_MAX_WORKS }) }}
          </p>

          <h3 class="studio__sub">
            {{ $t('studio.collections.works.inside', { kind: kindWord }) }}
          </h3>
          <p
            v-if="members.length === 0"
            class="muted"
          >
            {{ $t('studio.collections.works.none') }}
          </p>
          <ol
            v-else
            class="works"
            :aria-label="$t('studio.collections.works.inside', { kind: kindWord })"
          >
            <li
              v-for="(item, index) in members"
              :key="item.work.id"
              class="works__item"
            >
              <span class="works__thumb">
                <ProfileImage
                  v-if="item.work.cover"
                  :image="item.work.cover.image"
                  sizes="64px"
                  :prefer="['s', 'm']"
                />
              </span>
              <span class="works__text">
                <strong>{{ index + 1 }}. {{ item.work.title }}</strong>
                <span :class="['badge', workStatus(item) === 'public' ? 'badge--ok' : 'badge--warn']">{{ $t(`studio.works.status.${workStatus(item)}`) }}</span>
              </span>
              <span class="works__actions">
                <button
                  type="button"
                  class="btn btn--outline"
                  :disabled="index === 0"
                  :aria-label="$t('studio.collections.works.moveUp', { title: item.work.title })"
                  @click="move(index, -1)"
                >
                  {{ $t('studio.works.images.moveEarlier') }}
                </button>
                <button
                  type="button"
                  class="btn btn--outline"
                  :disabled="index === members.length - 1"
                  :aria-label="$t('studio.collections.works.moveDown', { title: item.work.title })"
                  @click="move(index, 1)"
                >
                  {{ $t('studio.works.images.moveLater') }}
                </button>
                <button
                  type="button"
                  class="btn btn--danger"
                  :aria-label="$t('studio.collections.works.remove', { title: item.work.title })"
                  @click="remove(item.work.id)"
                >
                  {{ $t('studio.works.images.remove') }}
                </button>
              </span>
            </li>
          </ol>
          <p
            v-if="members.some(m => workStatus(m) !== 'public')"
            class="hint"
          >
            {{ $t('studio.collections.works.hiddenHint') }}
          </p>

          <h3 class="studio__sub">
            {{ $t('studio.collections.works.add') }}
          </h3>
          <p
            v-if="available.length === 0"
            class="muted"
          >
            {{ $t('studio.collections.works.noneLeft') }}
          </p>
          <ul
            v-else
            class="works"
            :aria-label="$t('studio.collections.works.add')"
          >
            <li
              v-for="item in available"
              :key="item.work.id"
              class="works__item"
            >
              <span class="works__thumb">
                <ProfileImage
                  v-if="item.work.cover"
                  :image="item.work.cover.image"
                  sizes="64px"
                  :prefer="['s', 'm']"
                />
              </span>
              <span class="works__text">
                <strong>{{ item.work.title }}</strong>
                <span :class="['badge', workStatus(item) === 'public' ? 'badge--ok' : 'badge--warn']">{{ $t(`studio.works.status.${workStatus(item)}`) }}</span>
              </span>
              <span class="works__actions">
                <button
                  type="button"
                  class="btn btn--outline"
                  :disabled="selected.length >= COLLECTION_MAX_WORKS"
                  :aria-label="$t('studio.collections.works.addLabel', { title: item.work.title })"
                  @click="add(item.work.id)"
                >
                  {{ $t('studio.collections.works.addButton') }}
                </button>
              </span>
            </li>
          </ul>

          <div
            class="studio__status"
            role="status"
          >
            <AlertMessage
              v-if="worksError"
              variant="error"
            >
              {{ worksError }}
            </AlertMessage>
            <AlertMessage
              v-else-if="worksNotice"
              variant="success"
            >
              {{ worksNotice }}
            </AlertMessage>
          </div>
          <div>
            <button
              type="button"
              class="btn btn--primary"
              :disabled="worksBusy || !worksDirty"
              @click="saveWorks"
            >
              {{ worksBusy ? $t('studio.works.saving') : $t('studio.collections.works.save') }}
            </button>
          </div>
        </section>

        <section
          class="card studio__card"
          aria-labelledby="col-share"
        >
          <h2 id="col-share">
            {{ $t('studio.collections.share.title') }}
          </h2>
          <p class="muted">
            {{ $t('studio.collections.share.intro') }}
          </p>

          <p
            v-if="owner.shareLink"
            class="studio__row"
          >
            <span class="badge badge--ok">{{ $t('studio.works.share.active') }}</span>
            <span class="muted">
              {{ owner.shareLink.expiresAt
                ? $t('studio.works.share.expiresOn', { date: formatDate(owner.shareLink.expiresAt) })
                : $t('studio.works.share.noExpiry') }}
            </span>
          </p>
          <p
            v-else
            class="muted"
          >
            {{ $t('studio.works.share.none') }}
          </p>

          <div
            v-if="shareUrl"
            class="studio__url"
          >
            <FormField
              id="col-share-url"
              :label="$t('studio.works.share.urlLabel')"
              :hint="$t('studio.works.share.urlHint')"
            >
              <template #default="{ describedBy }">
                <input
                  id="col-share-url"
                  class="input"
                  type="text"
                  readonly
                  :value="shareUrl"
                  :aria-describedby="describedBy"
                  @focus="($event.target as HTMLInputElement).select()"
                >
              </template>
            </FormField>
            <div>
              <button
                type="button"
                class="btn btn--outline"
                @click="copyShareUrl"
              >
                {{ $t('studio.works.share.copy') }}
              </button>
              <span
                v-if="copied"
                class="muted"
                role="status"
              > {{ $t('studio.works.share.copied') }}</span>
            </div>
          </div>

          <div class="field studio__expiry">
            <label for="col-expiry">{{ $t('studio.works.share.expiry') }}</label>
            <select
              id="col-expiry"
              v-model="expiry"
              class="input"
            >
              <option value="never">
                {{ $t('studio.works.share.never') }}
              </option>
              <option value="1">
                {{ $t('studio.works.share.days', 1) }}
              </option>
              <option value="7">
                {{ $t('studio.works.share.days', 7) }}
              </option>
              <option value="30">
                {{ $t('studio.works.share.days', 30) }}
              </option>
            </select>
          </div>

          <AlertMessage
            v-if="shareError"
            variant="error"
          >
            {{ shareError }}
          </AlertMessage>

          <div class="studio__actions">
            <button
              type="button"
              class="btn btn--outline"
              :disabled="shareBusy"
              @click="createShareLink"
            >
              {{ owner.shareLink ? $t('studio.works.share.replace') : $t('studio.works.share.create') }}
            </button>
            <button
              v-if="owner.shareLink"
              type="button"
              class="btn btn--danger"
              :disabled="shareBusy"
              @click="revokeShareLink"
            >
              {{ $t('studio.works.share.revoke') }}
            </button>
          </div>
        </section>

        <section
          class="card studio__card"
          aria-labelledby="col-delete"
        >
          <h2 id="col-delete">
            {{ $t('studio.collections.delete.title') }}
          </h2>
          <p class="muted">
            {{ $t('studio.collections.delete.intro') }}
          </p>
          <AlertMessage
            v-if="deleteError"
            variant="error"
          >
            {{ deleteError }}
          </AlertMessage>
          <div
            v-if="!confirmingDelete"
            class="studio__actions"
          >
            <button
              type="button"
              class="btn btn--danger"
              @click="confirmingDelete = true"
            >
              {{ $t('studio.collections.delete.start', { kind: kindWord }) }}
            </button>
          </div>
          <div
            v-else
            class="studio__actions"
            role="group"
            :aria-label="$t('studio.collections.delete.title')"
          >
            <button
              type="button"
              class="btn btn--danger"
              :disabled="deleteBusy"
              @click="deleteCollection"
            >
              {{ $t('studio.works.delete.confirm') }}
            </button>
            <button
              type="button"
              class="btn btn--outline"
              :disabled="deleteBusy"
              @click="confirmingDelete = false"
            >
              {{ $t('studio.works.delete.cancel') }}
            </button>
          </div>
        </section>
      </template>
      <p
        v-else
        class="muted"
      >
        {{ $t('studio.collections.works.saveFirst') }}
      </p>
    </template>
  </div>
</template>

<style lang="scss" scoped>
.studio {
  display: flex;
  max-width: 800px;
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

  &__card {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    padding: var(--space-5);
  }

  &__sub {
    margin-top: var(--space-2);
    font-size: 1.0625rem;
  }

  &__textarea {
    min-height: 100px;
    resize: vertical;
  }

  &__row {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-3);
    margin: 0;
  }

  &__url {
    display: flex;
    flex-direction: column;
    gap: var(--space-3);
  }

  &__expiry {
    max-width: 320px;
  }

  &__status:empty {
    display: none;
  }
}

.choices {
  display: flex;
  flex-direction: column;
  gap: var(--space-2);
  margin: 0;
  padding: 0;
  border: 0;

  legend {
    padding: 0;
    margin-bottom: var(--space-2);
    color: var(--text);
    font-size: 0.875rem;
    font-weight: 600;
  }

  &__option {
    display: flex;
    align-items: flex-start;
    gap: var(--space-3);
    min-height: var(--tap-target);
    padding: var(--space-3) var(--space-4);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);
    cursor: pointer;

    input {
      width: 20px;
      height: 20px;
      margin: 2px 0 0;
      accent-color: var(--accent);
    }

    > span {
      display: flex;
      flex-direction: column;
      gap: var(--space-1);
    }

    &:has(input:checked) {
      border-color: var(--accent-text);
      background: var(--chip-selected);
    }

    &:has(input:focus-visible) {
      outline: 2px solid var(--accent-text);
      outline-offset: 2px;
    }
  }
}

.works {
  display: flex;
  flex-direction: column;
  gap: var(--space-2);
  margin: 0;
  padding: 0;
  list-style: none;

  &__item {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-3);
    padding: var(--space-3);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);
  }

  &__thumb {
    display: block;
    flex: none;
    width: 64px;
    height: 48px;
    overflow: hidden;
    border-radius: var(--radius-s);
    background: linear-gradient(135deg, var(--surface2), var(--accent-line));

    img {
      display: block;
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
  }

  &__text {
    display: flex;
    flex: 1;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-2);
    min-width: 160px;
    overflow-wrap: anywhere;
  }

  &__actions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2);
  }
}

.hint {
  margin: 0;
  color: var(--muted);
  font-size: 0.875rem;
}
</style>
