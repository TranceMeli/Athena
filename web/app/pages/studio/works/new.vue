<script setup lang="ts">
import { parseApiError } from '~/utils/api'
import { coverRatio, LICENSES, WORK_ALT_MAX_LENGTH, WORK_CREDIT_MAX_LENGTH, WORK_DESCRIPTION_MAX_LENGTH, WORK_DIMENSIONS_MAX_LENGTH, WORK_GENRE_MAX_LENGTH, WORK_MAX_CREDITS, WORK_MAX_TAGS, WORK_MEDIUM_MAX_LENGTH, WORK_TITLE_MAX_LENGTH, WORK_TRANSCRIPT_MAX_LENGTH, parseTags, sharePath, toLocalInput, workPath, type CreatedShareLink, type MediaKind, type OwnerWork } from '~/utils/works'
import type { DisciplineInfo } from '~/utils/profile'
import {
  PLACEHOLDER_TITLE,
  TEMPLATES,
  WIZARD_STEPS,
  buildWorkPayload,
  canPublish,
  checklist,
  hasRealTitle,
  isWizardStep,
  templateById,
  templateFor,
  type TemplateId,
  type VisibilityChoice,
  type WizardForm,
  type WizardStep
} from '~/utils/wizard'

/**
 * Upload-Assistent in vier Schritten: Medium, Dateien, Details, Sichtbarkeit.
 * Nach Schritt 1 gibt es einen Entwurf (Adresse ?work=<id>), der Assistent laesst sich also jederzeit verlassen
 * und spaeter fortsetzen; ein Neuladen verliert nichts.
 */
definePageMeta({ middleware: 'auth' })

const route = useRoute()
const router = useRouter()
const { t } = useI18n()
const nuxtApp = useNuxtApp()
const auth = useAuth()
useHead({ title: () => `${t('studio.works.wizard.title')} – ${t('app.name')}` })

const workId = computed(() => (typeof route.query.work === 'string' ? route.query.work : ''))
const requested = computed(() => (isWizardStep(route.query.step) ? route.query.step : 'medium'))
const step = computed<WizardStep>(() => (workId.value ? requested.value : 'medium'))
const reached = computed(() => (workId.value ? WIZARD_STEPS.length - 1 : 0))

const loading = ref(true)
const loadError = ref(false)
const catalog = ref<DisciplineInfo[]>([])
const owner = ref<OwnerWork | null>(null)

const emptyForm = (): WizardForm => ({
  title: '', description: '', discipline: '', year: '', medium: '', dimensions: '',
  license: 'all-rights-reserved', tags: '', genre: '', credits: '', transcript: ''
})
const form = reactive<WizardForm>(emptyForm())
const templateId = ref<TemplateId>('photography')
const choice = ref<VisibilityChoice>('Draft')
const publishAt = ref('')
const expiry = ref<'never' | '1' | '7' | '30'>('never')

const template = computed(() => templateById(templateId.value))
const kind = computed<MediaKind>(() => owner.value?.work.mediaKind ?? template.value.kind)
const work = computed(() => owner.value?.work ?? null)
const items = computed(() => checklist({
  title: form.title,
  kind: kind.value,
  images: work.value?.images ?? [],
  audio: work.value?.audio ?? null,
  transcript: form.transcript
}))
const publishable = computed(() => canPublish(items.value))

const submit = useFormSubmit()
const stepError = ref<string | null>(null)
const titleError = ref<string | null>(null)
watch(() => form.title, () => {
  titleError.value = null
})

function fill(value: OwnerWork) {
  owner.value = value
  const w = value.work
  Object.assign(form, {
    title: hasRealTitle(w.title) ? w.title : '',
    description: w.description ?? '',
    discipline: w.discipline.slug,
    year: w.year ? String(w.year) : '',
    medium: w.medium ?? '',
    dimensions: w.dimensions ?? '',
    license: w.license,
    tags: w.tags.join(', '),
    genre: w.genre ?? '',
    credits: w.credits.join('\n'),
    transcript: w.transcript ?? ''
  })
  templateId.value = templateFor(w.mediaKind, w.discipline.slug).id
  publishAt.value = toLocalInput(value.publishAt)
  choice.value = value.visibility === 'Public' ? 'Public' : value.visibility === 'Private' ? (value.shareLink ? 'LinkOnly' : 'Private') : 'Draft'
  for (const image of w.images) {
    altDrafts[image.id] = image.altText ?? ''
  }
}

const altDrafts = reactive<Record<string, string>>({})

onMounted(async () => {
  try {
    catalog.value = await nuxtApp.$api.get<DisciplineInfo[]>('/api/disciplines')
    if (workId.value) {
      fill(await nuxtApp.$api.get<OwnerWork>(`/api/me/works/${workId.value}`))
    }
  } catch {
    loadError.value = true
  } finally {
    loading.value = false
  }
})

async function goTo(next: WizardStep) {
  stepError.value = null
  submit.reset()
  await router.push({ path: '/studio/works/new', query: { work: workId.value || undefined, step: next } })
  window.scrollTo({ top: 0 })
}

function fail(e: unknown) {
  stepError.value = parseApiError(e).title ?? t('errors.generic')
}

// ---------- Schritt 1: Medium ----------

function pickTemplate(id: TemplateId) {
  templateId.value = id
}

async function onStart() {
  stepError.value = null
  const picked = template.value
  if (owner.value) {
    if (picked.kind !== owner.value.work.mediaKind) {
      stepError.value = t('studio.works.wizard.kindLocked')
      return
    }
    if (picked.discipline) {
      form.discipline = picked.discipline
    }
    await goTo('files')
    return
  }
  const result = await submit.run(() => nuxtApp.$api.post<OwnerWork>('/api/me/works', buildWorkPayload(
    { ...emptyForm(), title: PLACEHOLDER_TITLE, discipline: picked.discipline ?? catalog.value[0]?.slug ?? '' },
    picked.kind,
    'Draft',
    ''
  )))
  if (!result) {
    return
  }
  fill(result)
  await router.push({ path: '/studio/works/new', query: { work: result.work.id, step: 'files' } })
}

// ---------- Schritt 2: Dateien ----------

const hasFiles = computed(() => (kind.value === 'Audio' ? Boolean(work.value?.audio) : (work.value?.images.length ?? 0) > 0))

// ---------- Schritt 3: Details ----------

const showField = (field: string) => template.value.fields.includes(field as never)

async function saveDetails(asChoice: VisibilityChoice = 'Draft') {
  if (!owner.value) {
    return null
  }
  const result = await submit.run(() => nuxtApp.$api.put<OwnerWork>(
    `/api/me/works/${workId.value}`,
    buildWorkPayload(form, owner.value!.work.mediaKind, asChoice, asChoice === 'Draft' ? publishAt.value : '')
  ))
  if (result) {
    // Bilder und Audio bleiben wie sie sind, der Rest kommt frisch von der API (inklusive neuem Slug).
    owner.value = { ...result, work: { ...result.work, images: owner.value.work.images, audio: owner.value.work.audio } }
  }
  return result
}

async function onDetailsContinue() {
  stepError.value = null
  if (!hasRealTitle(form.title)) {
    titleError.value = t('studio.works.wizard.needTitle')
    await nextTick()
    document.getElementById('wiz-title')?.focus()
    return
  }
  if (await saveDetails()) {
    await goTo('visibility')
  }
}

async function saveAlt(imageId: string) {
  const image = owner.value?.work.images.find(i => i.id === imageId)
  if (!image) {
    return
  }
  const text = altDrafts[imageId] ?? ''
  if ((image.altText ?? '') === text.trim()) {
    return
  }
  try {
    await nuxtApp.$api.put(`/api/me/works/${workId.value}/images/${imageId}`, { altText: text })
    image.altText = text.trim() || null
  } catch (e) {
    fail(e)
  }
}

// ---------- Schritt 4: Sichtbarkeit ----------

interface Finished {
  choice: VisibilityChoice
  slug: string
  shareUrl: string | null
  live: boolean
}
const finished = ref<Finished | null>(null)
const copied = ref(false)

const finishLabel = computed(() => t(`studio.works.wizard.finish.${choice.value}`))

async function onFinish(asDraft = false) {
  stepError.value = null
  const effective: VisibilityChoice = asDraft ? 'Draft' : choice.value
  if (!asDraft && !publishable.value) {
    return
  }
  const saved = await saveDetails(effective)
  if (!saved) {
    return
  }

  let shareUrl: string | null = null
  if (effective === 'LinkOnly') {
    try {
      const body = expiry.value === 'never' ? undefined : { expiresInDays: Number(expiry.value) }
      const created = await nuxtApp.$api.post<CreatedShareLink>(`/api/me/works/${workId.value}/share-link`, body)
      shareUrl = `${window.location.origin}${sharePath(created.token)}`
    } catch (e) {
      fail(e)
      return
    }
  }
  finished.value = { choice: effective, slug: saved.work.slug, shareUrl, live: saved.isLive }
  window.scrollTo({ top: 0 })
}

async function copyLink() {
  try {
    await navigator.clipboard.writeText(finished.value?.shareUrl ?? '')
    copied.value = true
  } catch {
    copied.value = false // Kopieren nicht erlaubt: der Link steht im Feld und laesst sich markieren.
  }
}

async function leaveAsDraft() {
  if (step.value === 'details' || step.value === 'visibility') {
    if (hasRealTitle(form.title) ? !(await saveDetails()) : false) {
      return
    }
  }
  await navigateTo('/studio/works')
}

const username = computed(() => auth.user.value?.profile?.username ?? '')
const previewRatio = computed(() => coverRatio(work.value?.images[0]))
const previewTitle = computed(() => (hasRealTitle(form.title) ? form.title : t('studio.works.wizard.untitled')))
const tagCount = computed(() => parseTags(form.tags).length)
const stepIndex = computed(() => WIZARD_STEPS.indexOf(step.value))
</script>

<template>
  <div class="wizard">
    <StudioNav />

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
      {{ $t('studio.works.loadOneFailed') }}
    </AlertMessage>

    <template v-else-if="finished">
      <header class="wizard__head">
        <h1>{{ $t('studio.works.wizard.doneTitle') }}</h1>
        <p class="muted">
          {{ $t(`studio.works.wizard.doneText.${finished.choice}`) }}
        </p>
      </header>

      <section
        v-if="finished.shareUrl"
        class="card wizard__card"
        aria-labelledby="done-link"
      >
        <h2 id="done-link">
          {{ $t('studio.works.share.title') }}
        </h2>
        <FormField
          id="done-share-url"
          :label="$t('studio.works.share.urlLabel')"
          :hint="$t('studio.works.share.urlHint')"
        >
          <template #default="{ describedBy }">
            <input
              id="done-share-url"
              class="input"
              type="text"
              readonly
              :value="finished.shareUrl"
              :aria-describedby="describedBy"
              @focus="($event.target as HTMLInputElement).select()"
            >
          </template>
        </FormField>
        <div>
          <button
            type="button"
            class="btn btn--outline"
            @click="copyLink"
          >
            {{ $t('studio.works.share.copy') }}
          </button>
          <span
            v-if="copied"
            class="muted"
            role="status"
          > {{ $t('studio.works.share.copied') }}</span>
        </div>
      </section>

      <div class="wizard__actions">
        <NuxtLink
          v-if="finished.live"
          class="btn btn--primary"
          :to="workPath(username, finished.slug)"
        >
          {{ $t('studio.works.viewPublic') }}
        </NuxtLink>
        <NuxtLink
          class="btn btn--outline"
          :to="`/studio/works/${workId}`"
        >
          {{ $t('studio.works.wizard.editWork') }}
        </NuxtLink>
        <a
          class="btn btn--outline"
          href="/studio/works/new"
        >{{ $t('studio.works.wizard.addAnother') }}</a>
        <NuxtLink
          class="btn btn--outline"
          to="/studio/works"
        >
          {{ $t('studio.works.back') }}
        </NuxtLink>
      </div>
    </template>

    <template v-else>
      <header class="wizard__head">
        <h1>{{ $t('studio.works.wizard.title') }}</h1>
        <p class="muted">
          {{ $t('studio.works.wizard.intro') }}
        </p>
      </header>

      <WizardStepper
        :current="step"
        :reached="reached"
        @go="goTo"
      />

      <AlertMessage
        v-if="stepError || submit.message.value"
        variant="error"
      >
        {{ stepError ?? submit.message.value }}
      </AlertMessage>

      <!-- Schritt 1: Medium -->
      <form
        v-if="step === 'medium'"
        class="wizard__body"
        method="post"
        @submit.prevent="onStart"
      >
        <section
          class="card wizard__card"
          aria-labelledby="wiz-medium"
        >
          <h2 id="wiz-medium">
            {{ $t('studio.works.wizard.mediumTitle') }}
          </h2>
          <p class="muted">
            {{ $t('studio.works.wizard.mediumIntro') }}
          </p>
          <fieldset class="templates">
            <legend class="visually-hidden">
              {{ $t('studio.works.wizard.mediumTitle') }}
            </legend>
            <label
              v-for="option in TEMPLATES"
              :key="option.id"
              class="templates__option"
            >
              <input
                type="radio"
                name="template"
                :value="option.id"
                :checked="templateId === option.id"
                :disabled="Boolean(owner) && option.kind !== owner?.work.mediaKind"
                @change="pickTemplate(option.id)"
              >
              <span>
                <strong>{{ $t(`studio.works.wizard.template.${option.id}`) }}</strong>
                <span class="hint">{{ $t(`studio.works.wizard.template.${option.id}Hint`) }}</span>
              </span>
            </label>
          </fieldset>
        </section>
        <div class="wizard__nav">
          <NuxtLink
            class="btn btn--outline"
            to="/studio/works"
          >
            {{ $t('common.cancel') }}
          </NuxtLink>
          <button
            type="submit"
            class="btn btn--primary"
            :disabled="submit.disabled.value"
          >
            {{ $t('studio.works.wizard.continueFiles') }}
          </button>
        </div>
      </form>

      <!-- Schritt 2: Dateien -->
      <div
        v-else-if="step === 'files' && owner && work"
        class="wizard__body"
      >
        <WizardFiles
          v-model:images="work.images"
          v-model:audio="work.audio"
          :work-id="workId"
          :kind="kind"
        />
        <p
          v-if="!hasFiles"
          class="hint"
        >
          {{ kind === 'Audio' ? $t('studio.works.wizard.needAudio') : $t('studio.works.wizard.needImage') }}
        </p>
        <div class="wizard__nav">
          <button
            type="button"
            class="btn btn--outline"
            @click="goTo('medium')"
          >
            {{ $t('studio.works.wizard.back') }}
          </button>
          <div class="wizard__nav-end">
            <button
              type="button"
              class="btn btn--outline"
              @click="leaveAsDraft"
            >
              {{ $t('studio.works.wizard.saveDraft') }}
            </button>
            <button
              type="button"
              class="btn btn--primary"
              :disabled="!hasFiles"
              @click="goTo('details')"
            >
              {{ $t('studio.works.wizard.continueDetails') }}
            </button>
          </div>
        </div>
      </div>

      <!-- Schritt 3: Details -->
      <form
        v-else-if="step === 'details' && owner && work"
        class="wizard__body wizard__two"
        method="post"
        @submit.prevent="onDetailsContinue"
      >
        <div class="wizard__main">
          <section
            class="card wizard__card"
            aria-labelledby="wiz-details"
          >
            <h2 id="wiz-details">
              {{ $t('studio.works.details.title') }}
            </h2>

            <FormField
              id="wiz-title"
              :label="$t('studio.works.details.name')"
              :error="titleError ?? submit.fieldError('title')"
            >
              <template #default="{ describedBy, invalid }">
                <input
                  id="wiz-title"
                  v-model="form.title"
                  class="input"
                  type="text"
                  name="title"
                  :maxlength="WORK_TITLE_MAX_LENGTH"
                  :aria-describedby="describedBy"
                  :aria-invalid="invalid"
                >
              </template>
            </FormField>

            <FormField
              id="wiz-description"
              :label="$t('studio.works.details.description')"
              :hint="$t('studio.works.details.descriptionHint', { count: form.description.length, max: WORK_DESCRIPTION_MAX_LENGTH })"
              :error="submit.fieldError('description')"
            >
              <template #default="{ describedBy, invalid }">
                <textarea
                  id="wiz-description"
                  v-model="form.description"
                  class="input wizard__textarea"
                  name="description"
                  rows="4"
                  :maxlength="WORK_DESCRIPTION_MAX_LENGTH"
                  :aria-describedby="describedBy"
                  :aria-invalid="invalid"
                />
              </template>
            </FormField>

            <FormField
              v-if="showField('discipline')"
              id="wiz-discipline"
              :label="$t('studio.works.details.discipline')"
              :error="submit.fieldError('discipline')"
            >
              <template #default="{ describedBy, invalid }">
                <select
                  id="wiz-discipline"
                  v-model="form.discipline"
                  class="input"
                  name="discipline"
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

            <div class="wizard__row">
              <FormField
                id="wiz-year"
                :label="$t('studio.works.details.year')"
                :error="submit.fieldError('year')"
              >
                <template #default="{ describedBy, invalid }">
                  <input
                    id="wiz-year"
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
                v-if="showField('medium')"
                id="wiz-medium-field"
                :label="$t(`studio.works.wizard.medium.${templateId}`)"
                :hint="$t(`studio.works.wizard.medium.${templateId}Hint`)"
                :error="submit.fieldError('medium')"
              >
                <template #default="{ describedBy, invalid }">
                  <input
                    id="wiz-medium-field"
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

            <FormField
              v-if="showField('dimensions')"
              id="wiz-dimensions"
              :label="$t('studio.works.details.dimensions')"
              :hint="$t('studio.works.details.dimensionsHint')"
              :error="submit.fieldError('dimensions')"
            >
              <template #default="{ describedBy, invalid }">
                <input
                  id="wiz-dimensions"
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

            <template v-if="kind === 'Audio'">
              <FormField
                id="wiz-genre"
                :label="$t('studio.works.sound.genre')"
                :hint="$t('studio.works.sound.genreHint')"
                :error="submit.fieldError('genre')"
              >
                <template #default="{ describedBy, invalid }">
                  <input
                    id="wiz-genre"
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
                id="wiz-credits"
                :label="$t('studio.works.sound.credits')"
                :hint="$t('studio.works.sound.creditsHint', { max: WORK_MAX_CREDITS, length: WORK_CREDIT_MAX_LENGTH })"
                :error="submit.fieldError('credits')"
              >
                <template #default="{ describedBy, invalid }">
                  <textarea
                    id="wiz-credits"
                    v-model="form.credits"
                    class="input wizard__textarea"
                    name="credits"
                    rows="3"
                    :aria-describedby="describedBy"
                    :aria-invalid="invalid"
                  />
                </template>
              </FormField>
              <FormField
                id="wiz-transcript"
                :label="$t('studio.works.sound.transcript')"
                :hint="$t('studio.works.sound.transcriptHint', { count: form.transcript.length, max: WORK_TRANSCRIPT_MAX_LENGTH })"
                :error="submit.fieldError('transcript')"
              >
                <template #default="{ describedBy, invalid }">
                  <textarea
                    id="wiz-transcript"
                    v-model="form.transcript"
                    class="input wizard__textarea"
                    name="transcript"
                    rows="6"
                    :maxlength="WORK_TRANSCRIPT_MAX_LENGTH"
                    :aria-describedby="describedBy"
                    :aria-invalid="invalid"
                  />
                </template>
              </FormField>
            </template>

            <FormField
              id="wiz-tags"
              :label="$t('studio.works.details.tags')"
              :hint="$t('studio.works.details.tagsHint', { count: tagCount, max: WORK_MAX_TAGS })"
              :error="submit.fieldError('tags')"
            >
              <template #default="{ describedBy, invalid }">
                <input
                  id="wiz-tags"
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
            v-if="work.images.length"
            class="card wizard__card"
            aria-labelledby="wiz-alt"
          >
            <h2 id="wiz-alt">
              {{ $t('studio.works.wizard.altTitle') }}
            </h2>
            <p class="muted">
              {{ $t('studio.works.wizard.altIntro') }}
            </p>
            <ul class="alts">
              <li
                v-for="(image, index) in work.images"
                :key="image.id"
                class="alts__item"
              >
                <span class="alts__thumb">
                  <ProfileImage
                    :image="image.image"
                    sizes="96px"
                    :prefer="['s', 'm']"
                    :alt="image.altText"
                  />
                </span>
                <FormField
                  :id="`wiz-alt-${image.id}`"
                  :label="index === 0 ? $t('studio.works.wizard.altCover') : $t('studio.works.wizard.altN', { n: index + 1 })"
                  :hint="altDrafts[image.id]?.trim() ? $t('studio.works.wizard.altGood') : $t('studio.works.wizard.altMissing')"
                >
                  <template #default="{ describedBy }">
                    <input
                      :id="`wiz-alt-${image.id}`"
                      v-model="altDrafts[image.id]"
                      class="input"
                      type="text"
                      :maxlength="WORK_ALT_MAX_LENGTH"
                      :aria-describedby="describedBy"
                      @change="saveAlt(image.id)"
                    >
                  </template>
                </FormField>
              </li>
            </ul>
          </section>

          <div class="wizard__nav">
            <button
              type="button"
              class="btn btn--outline"
              @click="goTo('files')"
            >
              {{ $t('studio.works.wizard.back') }}
            </button>
            <div class="wizard__nav-end">
              <button
                type="button"
                class="btn btn--outline"
                :disabled="submit.disabled.value"
                @click="leaveAsDraft"
              >
                {{ $t('studio.works.wizard.saveDraft') }}
              </button>
              <button
                type="submit"
                class="btn btn--primary"
                :disabled="submit.disabled.value"
              >
                {{ $t('studio.works.wizard.continueVisibility') }}
              </button>
            </div>
          </div>
        </div>

        <aside
          class="wizard__side"
          :aria-label="$t('studio.works.wizard.preview')"
        >
          <WizardPreview
            :work="work"
            :title="previewTitle"
            :ratio="previewRatio"
            :form="form"
            :checks="items"
          />
        </aside>
      </form>

      <!-- Schritt 4: Sichtbarkeit -->
      <form
        v-else-if="step === 'visibility' && owner && work"
        class="wizard__body wizard__two"
        method="post"
        @submit.prevent="onFinish(false)"
      >
        <div class="wizard__main">
          <section
            class="card wizard__card"
            aria-labelledby="wiz-vis"
          >
            <h2 id="wiz-vis">
              {{ $t('studio.works.visibility.title') }}
            </h2>
            <fieldset class="templates">
              <legend class="visually-hidden">
                {{ $t('studio.works.visibility.title') }}
              </legend>
              <label
                v-for="option in (['Draft', 'Public', 'LinkOnly', 'Private'] as const)"
                :key="option"
                class="templates__option"
              >
                <input
                  v-model="choice"
                  type="radio"
                  name="visibility"
                  :value="option"
                >
                <span>
                  <strong>{{ $t(`studio.works.wizard.visibility.${option}`) }}</strong>
                  <span class="hint">{{ $t(`studio.works.wizard.visibility.${option}Hint`) }}</span>
                </span>
              </label>
            </fieldset>

            <FormField
              v-if="choice === 'Draft'"
              id="wiz-publish-at"
              :label="$t('studio.works.visibility.publishAt')"
              :hint="$t('studio.works.visibility.publishAtHint')"
              :error="submit.fieldError('publishAt')"
            >
              <template #default="{ describedBy, invalid }">
                <input
                  id="wiz-publish-at"
                  v-model="publishAt"
                  class="input"
                  type="datetime-local"
                  name="publishAt"
                  :aria-describedby="describedBy"
                  :aria-invalid="invalid"
                >
              </template>
            </FormField>

            <div
              v-if="choice === 'LinkOnly'"
              class="field wizard__expiry"
            >
              <label for="wiz-expiry">{{ $t('studio.works.share.expiry') }}</label>
              <select
                id="wiz-expiry"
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
          </section>

          <section
            class="card wizard__card"
            aria-labelledby="wiz-license"
          >
            <h2 id="wiz-license">
              {{ $t('studio.works.wizard.licenseTitle') }}
            </h2>
            <FormField
              id="wiz-license-select"
              :label="$t('studio.works.details.license')"
              :hint="$t('studio.works.details.licenseHint')"
              :error="submit.fieldError('license')"
            >
              <template #default="{ describedBy, invalid }">
                <select
                  id="wiz-license-select"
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
            <p class="hint">
              {{ $t('studio.works.wizard.metadataRemoved') }}
            </p>
          </section>

          <section
            class="card wizard__card"
            aria-labelledby="wiz-check"
          >
            <h2 id="wiz-check">
              {{ $t('studio.works.wizard.checkTitle') }}
            </h2>
            <WizardChecklist :checks="items" />
          </section>

          <div class="wizard__nav">
            <button
              type="button"
              class="btn btn--outline"
              @click="goTo('details')"
            >
              {{ $t('studio.works.wizard.back') }}
            </button>
            <div class="wizard__nav-end">
              <button
                type="button"
                class="btn btn--outline"
                :disabled="submit.disabled.value"
                @click="onFinish(true)"
              >
                {{ $t('studio.works.wizard.saveAsDraft') }}
              </button>
              <button
                type="submit"
                class="btn btn--primary"
                :disabled="submit.disabled.value || !publishable"
              >
                {{ finishLabel }}
              </button>
            </div>
          </div>
        </div>

        <aside
          class="wizard__side"
          :aria-label="$t('studio.works.wizard.preview')"
        >
          <WizardPreview
            :work="work"
            :title="previewTitle"
            :ratio="previewRatio"
            :form="form"
            :checks="items"
          />
        </aside>
      </form>
    </template>
    <span
      class="visually-hidden"
      aria-live="polite"
    >{{ $t('studio.works.wizard.stepOf', { n: stepIndex + 1, total: WIZARD_STEPS.length }) }}</span>
  </div>
</template>

<style lang="scss" scoped>
.wizard {
  display: flex;
  max-width: 1000px;
  flex-direction: column;
  gap: var(--space-5);
  margin-inline: auto;

  &__head {
    display: flex;
    flex-direction: column;
    gap: var(--space-2);
  }

  &__body {
    display: flex;
    flex-direction: column;
    gap: var(--space-5);
  }

  &__two {
    flex-flow: row wrap;
    align-items: flex-start;
  }

  &__main {
    display: flex;
    flex: 999 1 560px;
    min-width: 0;
    flex-direction: column;
    gap: var(--space-5);
  }

  &__side {
    flex: 1 1 280px;
    min-width: 0;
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

  &__textarea {
    min-height: 100px;
    resize: vertical;
  }

  &__nav {
    display: flex;
    flex-wrap: wrap;
    justify-content: space-between;
    gap: var(--space-3);
  }

  &__nav-end,
  &__actions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-3);
  }

  &__expiry {
    max-width: 320px;
  }
}

.templates {
  display: flex;
  flex-direction: column;
  gap: var(--space-2);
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

    &:has(input:disabled) {
      cursor: not-allowed;
      opacity: 0.55;
    }
  }
}

.alts {
  display: flex;
  flex-direction: column;
  gap: var(--space-4);
  margin: 0;
  padding: 0;
  list-style: none;

  &__item {
    display: grid;
    grid-template-columns: 96px minmax(0, 1fr);
    gap: var(--space-4);
    align-items: start;

    @media (width <= 520px) {
      grid-template-columns: minmax(0, 1fr);
    }
  }

  &__thumb img {
    display: block;
    width: 96px;
    height: 72px;
    border-radius: var(--radius-s);
    background: var(--surface2);
    object-fit: cover;
  }
}

.hint {
  margin: 0;
  color: var(--muted);
  font-size: 0.875rem;
}
</style>
