<script setup lang="ts">
import { parseApiError } from '~/utils/api'
import { IMAGE_ACCEPT, megabytes, type DisciplineInfo } from '~/utils/profile'
import { MAX_HIGHLIGHTS, toggleHighlight } from '~/utils/collections'
import { trackFromWork } from '~/utils/player'
import {
  AUDIO_ACCEPT,
  AUDIO_MAX_BYTES,
  LICENSES,
  WORK_CREDIT_MAX_LENGTH,
  WORK_GENRE_MAX_LENGTH,
  WORK_MAX_CREDITS,
  WORK_TRANSCRIPT_MAX_LENGTH,
  formatBytes,
  formatDuration,
  parseCredits,
  type AudioInfo,
  type MediaKind,
  WORK_ALT_MAX_LENGTH,
  WORK_DIMENSIONS_MAX_LENGTH,
  WORK_DESCRIPTION_MAX_LENGTH,
  WORK_IMAGE_MAX_BYTES,
  WORK_MAX_IMAGES,
  WORK_MAX_TAGS,
  WORK_MEDIUM_MAX_LENGTH,
  WORK_TITLE_MAX_LENGTH,
  fromLocalInput,
  parseTags,
  sharePath,
  toLocalInput,
  workPath,
  type CreatedShareLink,
  type OwnerWork,
  type OwnerWorkListItem,
  type Visibility,
  type WorkImage
} from '~/utils/works'

definePageMeta({ middleware: 'auth' })

const route = useRoute()
const { t } = useI18n()
const nuxtApp = useNuxtApp()
const auth = useAuth()

const workId = computed(() => String(route.params.id ?? ''))
const isNew = computed(() => workId.value === 'new')
useHead({ title: () => `${isNew.value ? t('studio.works.newTitle') : t('studio.works.editTitle')} – ${t('app.name')}` })

const loading = ref(true)
const loadError = ref(false)
const owner = ref<OwnerWork | null>(null)
const catalog = ref<DisciplineInfo[]>([])

const form = reactive({
  title: '',
  description: '',
  discipline: '',
  year: '' as string | number, // v-model auf type=number liefert eine Zahl, ein leeres Feld ''
  medium: '',
  dimensions: '',
  license: 'all-rights-reserved',
  tags: '',
  mediaKind: 'Image' as MediaKind,
  genre: '',
  credits: '',
  transcript: '',
  visibility: 'Draft' as Visibility,
  publishAt: ''
})

const saveForm = useFormSubmit()
const saved = ref(route.query.created === '1')

function applyOwner(value: OwnerWork) {
  owner.value = value
  const work = value.work
  form.title = work.title
  form.description = work.description ?? ''
  form.discipline = work.discipline.slug
  form.year = work.year ? String(work.year) : ''
  form.medium = work.medium ?? ''
  form.dimensions = work.dimensions ?? ''
  form.license = work.license
  form.tags = work.tags.join(', ')
  form.mediaKind = work.mediaKind
  form.genre = work.genre ?? ''
  form.credits = work.credits.join('\n')
  form.transcript = work.transcript ?? ''
  form.visibility = value.visibility
  form.publishAt = toLocalInput(value.publishAt)
  for (const image of work.images) {
    altDrafts[image.id] = image.altText ?? ''
  }
}

const altDrafts = reactive<Record<string, string>>({})

onMounted(async () => {
  try {
    catalog.value = await nuxtApp.$api.get<DisciplineInfo[]>('/api/disciplines')
    if (isNew.value) {
      form.discipline = catalog.value[0]?.slug ?? ''
    } else {
      applyOwner(await nuxtApp.$api.get<OwnerWork>(`/api/me/works/${workId.value}`))
      void loadFeatured()
    }
  } catch {
    loadError.value = true
  } finally {
    loading.value = false
  }
})

const tagCount = computed(() => parseTags(form.tags).length)
const isAudio = computed(() => form.mediaKind === 'Audio')

// Neues Audio-Werk: passende Disziplin vorwaehlen (aenderbar).
watch(() => form.mediaKind, (kind) => {
  if (isNew.value && kind === 'Audio' && catalog.value.some(d => d.slug === 'music-audio')) {
    form.discipline = 'music-audio'
  }
})

async function onSave() {
  saved.value = false
  const payload = {
    title: form.title,
    description: form.description,
    discipline: form.discipline,
    year: String(form.year ?? '').trim() ? Number(form.year) : null,
    medium: form.medium,
    dimensions: form.dimensions,
    license: form.license,
    tags: parseTags(form.tags),
    mediaKind: form.mediaKind,
    genre: form.genre,
    credits: parseCredits(form.credits),
    transcript: form.transcript,
    visibility: form.visibility,
    publishAt: form.visibility === 'Draft' ? fromLocalInput(form.publishAt) : null
  }

  const result = await saveForm.run(() => isNew.value
    ? nuxtApp.$api.post<OwnerWork>('/api/me/works', payload)
    : nuxtApp.$api.put<OwnerWork>(`/api/me/works/${workId.value}`, payload))

  if (!result) {
    return
  }
  if (isNew.value) {
    // Bilder lassen sich erst hochladen, wenn das Werk existiert: direkt zur Bearbeitung wechseln.
    await navigateTo({ path: `/studio/works/${result.work.id}`, query: { created: '1' } }, { replace: true })
    return
  }
  applyOwner(result)
  saved.value = true
}

// ---------- Audio ----------

const audioBusy = ref(false)
const audioError = ref<string | null>(null)
const audioNotice = ref<string | null>(null)

async function onAudioFile(event: Event) {
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file || !owner.value) {
    return
  }
  audioError.value = null
  audioNotice.value = null
  if (file.size > AUDIO_MAX_BYTES) {
    audioError.value = t('studio.works.audio.tooLarge', { size: megabytes(AUDIO_MAX_BYTES) })
    input.value = ''
    return
  }

  audioBusy.value = true
  try {
    const body = new FormData()
    body.append('file', file)
    owner.value.work.audio = await nuxtApp.$api.post<AudioInfo>(`/api/me/works/${workId.value}/audio`, body)
    audioNotice.value = t('studio.works.audio.uploaded')
  } catch (e) {
    const parsed = parseApiError(e)
    audioError.value = parsed.fieldErrors.file?.[0] ?? parsed.title ?? t('errors.generic')
  } finally {
    audioBusy.value = false
    input.value = ''
  }
}

async function removeAudio() {
  if (!owner.value) {
    return
  }
  audioError.value = null
  audioNotice.value = null
  audioBusy.value = true
  try {
    await nuxtApp.$api.delete(`/api/me/works/${workId.value}/audio`)
    owner.value.work.audio = null
    // Ohne Datei ist ein oeffentliches Werk wieder ein Entwurf (so macht es auch die API).
    if (owner.value.visibility === 'Public') {
      owner.value.visibility = 'Draft'
      form.visibility = 'Draft'
    }
    audioNotice.value = t('studio.works.audio.removed')
  } catch (e) {
    audioError.value = parseApiError(e).title ?? t('errors.generic')
  } finally {
    audioBusy.value = false
  }
}

// ---------- Bilder ----------

const images = computed<WorkImage[]>(() => owner.value?.work.images ?? [])
const imageBusy = ref(false)
const imageError = ref<string | null>(null)
const imageNotice = ref<string | null>(null)
const missingAlt = computed(() => images.value.filter(i => !i.altText).length)
const imageLimitReached = computed(() => images.value.length >= WORK_MAX_IMAGES)

function imageMessage(e: unknown): string {
  const parsed = parseApiError(e)
  return parsed.fieldErrors.file?.[0] ?? parsed.title ?? t('errors.generic')
}

async function onFiles(event: Event) {
  const input = event.target as HTMLInputElement
  const files = Array.from(input.files ?? [])
  if (files.length === 0 || !owner.value) {
    return
  }

  imageError.value = null
  imageNotice.value = null
  imageBusy.value = true
  let uploaded = 0
  try {
    for (const file of files) {
      if (images.value.length >= WORK_MAX_IMAGES) {
        imageError.value = t('studio.works.images.limit', { max: WORK_MAX_IMAGES })
        break
      }
      if (file.size > WORK_IMAGE_MAX_BYTES) {
        imageError.value = t('studio.works.images.tooLarge', { name: file.name, size: megabytes(WORK_IMAGE_MAX_BYTES) })
        continue
      }
      const form = new FormData()
      form.append('file', file)
      try {
        const created = await nuxtApp.$api.post<WorkImage>(`/api/me/works/${workId.value}/images`, form)
        owner.value.work.images.push(created)
        altDrafts[created.id] = ''
        uploaded++
      } catch (e) {
        imageError.value = `${file.name}: ${imageMessage(e)}`
      }
    }
    if (uploaded > 0 && !imageError.value) {
      imageNotice.value = t('studio.works.images.uploaded', { count: uploaded })
    }
  } finally {
    imageBusy.value = false
    input.value = ''
  }
}

async function saveAlt(image: WorkImage) {
  imageError.value = null
  imageNotice.value = null
  try {
    await nuxtApp.$api.put(`/api/me/works/${workId.value}/images/${image.id}`, { altText: altDrafts[image.id] ?? '' })
    image.altText = altDrafts[image.id]?.trim() || null
    imageNotice.value = t('studio.works.images.altSaved')
  } catch (e) {
    imageError.value = imageMessage(e)
  }
}

async function move(index: number, delta: -1 | 1) {
  if (!owner.value) {
    return
  }
  const list = owner.value.work.images
  const target = index + delta
  if (target < 0 || target >= list.length) {
    return
  }
  imageError.value = null
  imageNotice.value = null
  const before = [...list]
  const moved = list.splice(index, 1)[0]!
  list.splice(target, 0, moved)
  try {
    await nuxtApp.$api.put(`/api/me/works/${workId.value}/images/order`, { imageIds: list.map(i => i.id) })
    imageNotice.value = t('studio.works.images.moved')
  } catch (e) {
    owner.value.work.images = before
    imageError.value = imageMessage(e)
  }
}

async function removeImage(image: WorkImage) {
  if (!owner.value) {
    return
  }
  imageError.value = null
  imageNotice.value = null
  try {
    await nuxtApp.$api.delete(`/api/me/works/${workId.value}/images/${image.id}`)
    owner.value.work.images = owner.value.work.images.filter(i => i.id !== image.id)
    imageNotice.value = t('studio.works.images.removed')
  } catch (e) {
    imageError.value = imageMessage(e)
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
    const created = await nuxtApp.$api.post<CreatedShareLink>(`/api/me/works/${workId.value}/share-link`, body)
    owner.value.shareLink = { createdAt: created.createdAt, expiresAt: created.expiresAt }
    shareUrl.value = `${window.location.origin}${sharePath(created.token)}`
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
    await nuxtApp.$api.delete(`/api/me/works/${workId.value}/share-link`)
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

// ---------- Loeschen ----------

const confirmingDelete = ref(false)
const deleteBusy = ref(false)
const deleteError = ref<string | null>(null)

async function deleteWork() {
  deleteBusy.value = true
  deleteError.value = null
  try {
    await nuxtApp.$api.delete(`/api/me/works/${workId.value}`)
    await navigateTo('/studio/works', { replace: true })
  } catch (e) {
    deleteError.value = parseApiError(e).title ?? t('errors.generic')
    deleteBusy.value = false
  }
}

function formatDate(iso: string): string {
  return new Intl.DateTimeFormat('en', { dateStyle: 'medium', timeStyle: 'short' }).format(new Date(iso))
}

// ---------- Highlight ----------

const featuredIds = ref<string[]>([])
const featuredBusy = ref(false)
const featuredError = ref<string | null>(null)
const isFeatured = computed(() => featuredIds.value.includes(workId.value))

async function loadFeatured() {
  try {
    const list = await nuxtApp.$api.get<OwnerWorkListItem[]>('/api/me/works')
    featuredIds.value = list
      .filter(w => w.work.featuredOrder !== null)
      .sort((a, b) => (a.work.featuredOrder ?? 0) - (b.work.featuredOrder ?? 0))
      .map(w => w.work.id)
  } catch {
    // Ohne die Liste fehlt nur der Schalter; das Werk selbst bleibt bearbeitbar.
  }
}

async function onFeaturedChange(event: Event) {
  const on = (event.target as HTMLInputElement).checked
  const next = toggleHighlight(featuredIds.value, workId.value, on)
  if (next === null) {
    featuredError.value = t('studio.works.featured.full', { max: MAX_HIGHLIGHTS })
    ;(event.target as HTMLInputElement).checked = false
    return
  }
  featuredError.value = null
  featuredBusy.value = true
  try {
    await nuxtApp.$api.put('/api/me/featured', { workIds: next })
    featuredIds.value = next
  } catch (e) {
    featuredError.value = parseApiError(e).title ?? t('errors.generic')
    ;(event.target as HTMLInputElement).checked = !on
  } finally {
    featuredBusy.value = false
  }
}

const publicPath = computed(() => {
  const username = auth.user.value?.profile?.username
  return owner.value?.isLive && username ? workPath(username, owner.value.work.slug) : null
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
      {{ $t('studio.works.loadOneFailed') }}
    </AlertMessage>

    <template v-else>
      <header class="studio__head">
        <div>
          <h1>{{ isNew ? $t('studio.works.newTitle') : $t('studio.works.editTitle') }}</h1>
          <p class="muted">
            {{ $t('studio.works.editIntro') }}
          </p>
        </div>
        <div class="studio__actions">
          <NuxtLink
            class="btn btn--outline"
            to="/studio/works"
          >
            {{ $t('studio.works.back') }}
          </NuxtLink>
          <NuxtLink
            v-if="publicPath"
            class="btn btn--outline"
            :to="publicPath"
          >
            {{ $t('studio.works.viewPublic') }}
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
          aria-labelledby="details-title"
        >
          <h2 id="details-title">
            {{ $t('studio.works.details.title') }}
          </h2>

          <fieldset
            v-if="isNew"
            class="kind"
          >
            <legend>{{ $t('studio.works.kind.legend') }}</legend>
            <label class="kind__option">
              <input
                v-model="form.mediaKind"
                type="radio"
                name="mediaKind"
                value="Image"
              >
              <span>
                <strong>{{ $t('studio.works.kind.Image') }}</strong>
                <span class="hint">{{ $t('studio.works.kind.ImageHint') }}</span>
              </span>
            </label>
            <label class="kind__option">
              <input
                v-model="form.mediaKind"
                type="radio"
                name="mediaKind"
                value="Audio"
              >
              <span>
                <strong>{{ $t('studio.works.kind.Audio') }}</strong>
                <span class="hint">{{ $t('studio.works.kind.AudioHint') }}</span>
              </span>
            </label>
          </fieldset>
          <p
            v-else-if="isAudio"
            class="hint"
          >
            {{ $t('studio.works.kind.audioWork') }}
          </p>

          <FormField
            id="work-title"
            :label="$t('studio.works.details.name')"
            :error="saveForm.fieldError('title')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="work-title"
                v-model="form.title"
                class="input"
                type="text"
                name="title"
                required
                :maxlength="WORK_TITLE_MAX_LENGTH"
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
            </template>
          </FormField>

          <FormField
            id="work-description"
            :label="$t('studio.works.details.description')"
            :hint="$t('studio.works.details.descriptionHint', { count: form.description.length, max: WORK_DESCRIPTION_MAX_LENGTH })"
            :error="saveForm.fieldError('description')"
          >
            <template #default="{ describedBy, invalid }">
              <textarea
                id="work-description"
                v-model="form.description"
                class="input work-description"
                name="description"
                rows="6"
                :maxlength="WORK_DESCRIPTION_MAX_LENGTH"
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              />
            </template>
          </FormField>

          <FormField
            id="work-discipline"
            :label="$t('studio.works.details.discipline')"
            :error="saveForm.fieldError('discipline')"
          >
            <template #default="{ describedBy, invalid }">
              <select
                id="work-discipline"
                v-model="form.discipline"
                class="input"
                name="discipline"
                required
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
                <option
                  v-for="discipline in catalog"
                  :key="discipline.slug"
                  :value="discipline.slug"
                >
                  {{ $t(discipline.nameKey) }}
                </option>
              </select>
            </template>
          </FormField>

          <div class="studio__row">
            <FormField
              id="work-year"
              :label="$t('studio.works.details.year')"
              :error="saveForm.fieldError('year')"
            >
              <template #default="{ describedBy, invalid }">
                <input
                  id="work-year"
                  v-model="form.year"
                  class="input"
                  type="number"
                  inputmode="numeric"
                  name="year"
                  :aria-describedby="describedBy"
                  :aria-invalid="invalid"
                >
              </template>
            </FormField>

            <FormField
              id="work-medium"
              :label="$t('studio.works.details.medium')"
              :hint="$t('studio.works.details.mediumHint')"
              :error="saveForm.fieldError('medium')"
            >
              <template #default="{ describedBy, invalid }">
                <input
                  id="work-medium"
                  v-model="form.medium"
                  class="input"
                  type="text"
                  name="medium"
                  :maxlength="WORK_MEDIUM_MAX_LENGTH"
                  :aria-describedby="describedBy"
                  :aria-invalid="invalid"
                >
              </template>
            </FormField>
          </div>

          <div class="studio__row">
            <FormField
              id="work-dimensions"
              :label="$t('studio.works.details.dimensions')"
              :hint="$t('studio.works.details.dimensionsHint')"
              :error="saveForm.fieldError('dimensions')"
            >
              <template #default="{ describedBy, invalid }">
                <input
                  id="work-dimensions"
                  v-model="form.dimensions"
                  class="input"
                  type="text"
                  name="dimensions"
                  :maxlength="WORK_DIMENSIONS_MAX_LENGTH"
                  :aria-describedby="describedBy"
                  :aria-invalid="invalid"
                >
              </template>
            </FormField>

            <FormField
              id="work-license"
              :label="$t('studio.works.details.license')"
              :hint="$t('studio.works.details.licenseHint')"
              :error="saveForm.fieldError('license')"
            >
              <template #default="{ describedBy, invalid }">
                <select
                  id="work-license"
                  v-model="form.license"
                  class="input"
                  name="license"
                  :aria-describedby="describedBy"
                  :aria-invalid="invalid"
                >
                  <option
                    v-for="license in LICENSES"
                    :key="license.id"
                    :value="license.id"
                  >
                    {{ $t(`works.licenses.${license.id}`) }}
                  </option>
                </select>
              </template>
            </FormField>
          </div>

          <FormField
            id="work-tags"
            :label="$t('studio.works.details.tags')"
            :hint="$t('studio.works.details.tagsHint', { count: tagCount, max: WORK_MAX_TAGS })"
            :error="saveForm.fieldError('tags')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="work-tags"
                v-model="form.tags"
                class="input"
                type="text"
                name="tags"
                autocomplete="off"
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
            </template>
          </FormField>
        </section>

        <section
          v-if="isAudio"
          class="card studio__card"
          aria-labelledby="sound-title"
        >
          <h2 id="sound-title">
            {{ $t('studio.works.sound.title') }}
          </h2>

          <FormField
            id="work-genre"
            :label="$t('studio.works.sound.genre')"
            :hint="$t('studio.works.sound.genreHint')"
            :error="saveForm.fieldError('genre')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="work-genre"
                v-model="form.genre"
                class="input"
                type="text"
                name="genre"
                :maxlength="WORK_GENRE_MAX_LENGTH"
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
            </template>
          </FormField>

          <FormField
            id="work-credits"
            :label="$t('studio.works.sound.credits')"
            :hint="$t('studio.works.sound.creditsHint', { max: WORK_MAX_CREDITS, length: WORK_CREDIT_MAX_LENGTH })"
            :error="saveForm.fieldError('credits')"
          >
            <template #default="{ describedBy, invalid }">
              <textarea
                id="work-credits"
                v-model="form.credits"
                class="input work-description"
                name="credits"
                rows="4"
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              />
            </template>
          </FormField>

          <FormField
            id="work-transcript"
            :label="$t('studio.works.sound.transcript')"
            :hint="$t('studio.works.sound.transcriptHint', { count: form.transcript.length, max: WORK_TRANSCRIPT_MAX_LENGTH })"
            :error="saveForm.fieldError('transcript')"
          >
            <template #default="{ describedBy, invalid }">
              <textarea
                id="work-transcript"
                v-model="form.transcript"
                class="input work-description"
                name="transcript"
                rows="8"
                :maxlength="WORK_TRANSCRIPT_MAX_LENGTH"
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              />
            </template>
          </FormField>
          <AlertMessage
            v-if="!form.transcript.trim()"
            variant="info"
          >
            {{ $t('studio.works.sound.noTranscript') }}
          </AlertMessage>
        </section>

        <section
          class="card studio__card"
          aria-labelledby="visibility-title"
        >
          <h2 id="visibility-title">
            {{ $t('studio.works.visibility.title') }}
          </h2>

          <fieldset class="visibility">
            <legend class="visually-hidden">
              {{ $t('studio.works.visibility.title') }}
            </legend>
            <label
              v-for="option in (['Draft', 'Public', 'Private'] as const)"
              :key="option"
              class="visibility__option"
            >
              <input
                v-model="form.visibility"
                type="radio"
                name="visibility"
                :value="option"
              >
              <span>
                <strong>{{ $t(`studio.works.visibility.${option}`) }}</strong>
                <span class="hint">{{ $t(`studio.works.visibility.${option}Hint`) }}</span>
              </span>
            </label>
            <p
              v-if="saveForm.fieldError('visibility')"
              class="field-error"
            >
              {{ saveForm.fieldError('visibility') }}
            </p>
            <p
              v-if="saveForm.fieldError('audio')"
              class="field-error"
            >
              {{ saveForm.fieldError('audio') }}
            </p>
          </fieldset>

          <FormField
            id="work-publish-at"
            :label="$t('studio.works.visibility.publishAt')"
            :hint="form.visibility === 'Draft' ? $t('studio.works.visibility.publishAtHint') : $t('studio.works.visibility.publishAtOnlyDraft')"
            :error="saveForm.fieldError('publishAt')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="work-publish-at"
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
          {{ $t('studio.works.saved') }}
        </AlertMessage>

        <div>
          <button
            type="submit"
            class="btn btn--primary"
            :disabled="saveForm.disabled.value"
          >
            {{ saveForm.pending.value ? $t('studio.works.saving') : $t('studio.works.save') }}
          </button>
        </div>
      </form>

      <template v-if="owner">
        <section
          v-if="owner.work.mediaKind === 'Audio'"
          class="card studio__card"
          aria-labelledby="audio-title"
        >
          <h2 id="audio-title">
            {{ $t('studio.works.audio.title') }}
          </h2>
          <p class="muted">
            {{ $t('studio.works.audio.intro', { size: megabytes(AUDIO_MAX_BYTES) }) }}
          </p>

          <template v-if="owner.work.audio">
            <p class="audio-info">
              <strong>{{ owner.work.audio.contentType === 'audio/mpeg' ? 'MP3' : 'WAV' }}</strong>
              · {{ formatDuration(owner.work.audio.durationSeconds) }}
              · {{ formatBytes(owner.work.audio.sizeBytes) }}
            </p>
            <AudioPlayer :track="trackFromWork(owner.work, owner.work.audio, publicPath ?? route.path)" />
            <div>
              <button
                type="button"
                class="btn btn--danger"
                :disabled="audioBusy"
                @click="removeAudio"
              >
                {{ $t('studio.works.audio.remove') }}
              </button>
            </div>
          </template>
          <p
            v-else
            class="muted"
          >
            {{ $t('studio.works.audio.none') }}
          </p>

          <div class="field">
            <label for="work-audio">{{ owner.work.audio ? $t('studio.works.audio.replace') : $t('studio.works.audio.add') }}</label>
            <input
              id="work-audio"
              class="input"
              type="file"
              :accept="AUDIO_ACCEPT"
              :disabled="audioBusy"
              aria-describedby="work-audio-status"
              @change="onAudioFile"
            >
          </div>
          <div
            id="work-audio-status"
            class="studio__status"
          >
            <p
              v-if="audioBusy"
              class="muted"
              role="status"
            >
              {{ $t('studio.works.audio.uploading') }}
            </p>
            <AlertMessage
              v-else-if="audioError"
              variant="error"
            >
              {{ audioError }}
            </AlertMessage>
            <AlertMessage
              v-else-if="audioNotice"
              variant="success"
            >
              {{ audioNotice }}
            </AlertMessage>
          </div>
        </section>

        <section
          class="card studio__card"
          aria-labelledby="images-title"
        >
          <h2 id="images-title">
            {{ owner.work.mediaKind === 'Audio' ? $t('studio.works.images.coverTitle') : $t('studio.works.images.title') }}
          </h2>
          <p class="muted">
            {{ owner.work.mediaKind === 'Audio' ? $t('studio.works.images.coverIntro') : $t('studio.works.images.intro', { max: WORK_MAX_IMAGES }) }}
          </p>

          <AlertMessage
            v-if="missingAlt > 0"
            variant="info"
          >
            {{ $t('studio.works.images.missingAlt', missingAlt) }}
          </AlertMessage>

          <ul
            v-if="images.length"
            class="images"
          >
            <li
              v-for="(image, index) in images"
              :key="image.id"
              class="images__item"
            >
              <div class="images__thumb">
                <ProfileImage
                  :image="image.image"
                  sizes="160px"
                  :prefer="['s', 'm']"
                  :alt="image.altText"
                />
              </div>
              <div class="images__body">
                <p class="images__label">
                  {{ index === 0 ? $t('studio.works.images.cover') : $t('studio.works.images.position', { n: index + 1 }) }}
                </p>
                <FormField
                  :id="`alt-${image.id}`"
                  :label="$t('studio.works.images.alt')"
                  :hint="$t('studio.works.images.altHint')"
                >
                  <template #default="{ describedBy }">
                    <input
                      :id="`alt-${image.id}`"
                      v-model="altDrafts[image.id]"
                      class="input"
                      type="text"
                      :maxlength="WORK_ALT_MAX_LENGTH"
                      :aria-describedby="describedBy"
                    >
                  </template>
                </FormField>
                <div class="images__actions">
                  <button
                    type="button"
                    class="btn btn--outline"
                    @click="saveAlt(image)"
                  >
                    {{ $t('studio.works.images.saveAlt') }}
                  </button>
                  <button
                    type="button"
                    class="btn btn--outline"
                    :disabled="index === 0"
                    :aria-label="$t('studio.works.images.moveEarlierLabel', { n: index + 1 })"
                    @click="move(index, -1)"
                  >
                    {{ $t('studio.works.images.moveEarlier') }}
                  </button>
                  <button
                    type="button"
                    class="btn btn--outline"
                    :disabled="index === images.length - 1"
                    :aria-label="$t('studio.works.images.moveLaterLabel', { n: index + 1 })"
                    @click="move(index, 1)"
                  >
                    {{ $t('studio.works.images.moveLater') }}
                  </button>
                  <button
                    type="button"
                    class="btn btn--danger"
                    :aria-label="$t('studio.works.images.removeLabel', { n: index + 1 })"
                    @click="removeImage(image)"
                  >
                    {{ $t('studio.works.images.remove') }}
                  </button>
                </div>
              </div>
            </li>
          </ul>

          <div class="field">
            <label for="work-images">{{ $t('studio.works.images.add') }}</label>
            <input
              id="work-images"
              class="input"
              type="file"
              multiple
              :accept="IMAGE_ACCEPT"
              :disabled="imageBusy || imageLimitReached"
              aria-describedby="work-images-hint work-images-status"
              @change="onFiles"
            >
            <p
              id="work-images-hint"
              class="hint"
            >
              {{ $t('studio.works.images.hint', { size: megabytes(WORK_IMAGE_MAX_BYTES) }) }}
            </p>
          </div>

          <div
            id="work-images-status"
            class="studio__status"
          >
            <p
              v-if="imageBusy"
              class="muted"
              role="status"
            >
              {{ $t('studio.profile.images.uploading') }}
            </p>
            <AlertMessage
              v-else-if="imageError"
              variant="error"
            >
              {{ imageError }}
            </AlertMessage>
            <AlertMessage
              v-else-if="imageNotice"
              variant="success"
            >
              {{ imageNotice }}
            </AlertMessage>
          </div>
        </section>

        <section
          class="card studio__card"
          aria-labelledby="featured-title"
        >
          <h2 id="featured-title">
            {{ $t('studio.works.featured.title') }}
          </h2>
          <label class="checkbox">
            <input
              type="checkbox"
              name="featured"
              :checked="isFeatured"
              :disabled="featuredBusy"
              aria-describedby="featured-hint"
              @change="onFeaturedChange"
            >
            <span>{{ $t('studio.works.featured.label') }}</span>
          </label>
          <p
            id="featured-hint"
            class="hint"
          >
            {{ $t('studio.works.featured.hint', { max: MAX_HIGHLIGHTS }) }}
          </p>
          <AlertMessage
            v-if="featuredError"
            variant="error"
          >
            {{ featuredError }}
          </AlertMessage>
        </section>

        <section
          class="card studio__card"
          aria-labelledby="share-title"
        >
          <h2 id="share-title">
            {{ $t('studio.works.share.title') }}
          </h2>
          <p class="muted">
            {{ $t('studio.works.share.intro') }}
          </p>

          <p
            v-if="owner.shareLink"
            class="share__state"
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
            class="share__url"
          >
            <FormField
              id="share-url"
              :label="$t('studio.works.share.urlLabel')"
              :hint="$t('studio.works.share.urlHint')"
            >
              <template #default="{ describedBy }">
                <input
                  id="share-url"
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

          <div class="field share__expiry">
            <label for="share-expiry">{{ $t('studio.works.share.expiry') }}</label>
            <select
              id="share-expiry"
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
          <p
            v-if="owner.shareLink"
            class="hint"
          >
            {{ $t('studio.works.share.replaceHint') }}
          </p>
        </section>

        <section
          class="card studio__card"
          aria-labelledby="delete-title"
        >
          <h2 id="delete-title">
            {{ $t('studio.works.delete.title') }}
          </h2>
          <p class="muted">
            {{ $t('studio.works.delete.intro') }}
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
              {{ $t('studio.works.delete.start') }}
            </button>
          </div>
          <div
            v-else
            class="studio__actions"
            role="group"
            :aria-label="$t('studio.works.delete.title')"
          >
            <button
              type="button"
              class="btn btn--danger"
              :disabled="deleteBusy"
              @click="deleteWork"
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
        {{ $t('studio.works.images.saveFirst') }}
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

  &__row {
    display: grid;
    grid-template-columns: minmax(0, 1fr) minmax(0, 2fr);
    gap: var(--space-4);

    @media (width <= 640px) {
      grid-template-columns: minmax(0, 1fr);
    }
  }

  &__status:empty {
    display: none;
  }
}

.kind {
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

.audio-info {
  margin: 0;
}

.work-description {
  resize: vertical;
  min-height: 140px;
}

.visibility {
  display: flex;
  flex-direction: column;
  gap: var(--space-3);
  margin: 0;
  padding: 0;
  border: 0;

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

.images {
  display: flex;
  flex-direction: column;
  gap: var(--space-4);
  margin: 0;
  padding: 0;
  list-style: none;

  &__item {
    display: grid;
    grid-template-columns: 160px minmax(0, 1fr);
    gap: var(--space-4);
    padding: var(--space-4);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);

    @media (width <= 640px) {
      grid-template-columns: minmax(0, 1fr);
    }
  }

  &__thumb {
    img {
      display: block;
      width: 100%;
      height: auto;
      border-radius: var(--radius-s);
      background: var(--surface2);
    }
  }

  &__body {
    display: flex;
    flex-direction: column;
    gap: var(--space-3);
  }

  &__label {
    margin: 0;
    font-weight: 600;
  }

  &__actions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2);
  }
}

.share {
  &__state {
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
}
</style>
