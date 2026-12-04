<script setup lang="ts">
import {
  AVATAR_MAX_BYTES,
  BANNER_MAX_BYTES,
  BIO_MAX_LENGTH,
  DISPLAY_NAME_MAX_LENGTH,
  LINK_LABEL_MAX_LENGTH,
  LINK_URL_MAX_LENGTH,
  MAX_DISCIPLINES,
  MAX_LINKS,
  megabytes,
  profilePath,
  type DisciplineInfo,
  type ImageInfo,
  type Profile
} from '~/utils/profile'

definePageMeta({ middleware: 'auth' })

const { t } = useI18n()
const nuxtApp = useNuxtApp()
const auth = useAuth()
useHead({ title: () => `${t('studio.profile.title')} – ${t('app.name')}` })

const loading = ref(true)
const loadError = ref(false)
const profile = ref<Profile | null>(null)
const catalog = ref<DisciplineInfo[]>([])

const form = reactive({
  displayName: '',
  bio: '',
  disciplines: [] as string[],
  links: [] as Array<{ label: string, url: string }>,
  commentsEnabled: true
})

const saveForm = useFormSubmit()
const saved = ref(false)

function applyProfile(p: Profile) {
  profile.value = p
  form.displayName = p.displayName
  form.bio = p.bio ?? ''
  form.disciplines = p.disciplines.map(d => d.slug)
  form.links = p.links.map(l => ({ ...l }))
  form.commentsEnabled = p.commentsEnabled
}

onMounted(async () => {
  try {
    const [own, disciplines] = await Promise.all([
      nuxtApp.$api.get<Profile>('/api/me/profile'),
      nuxtApp.$api.get<DisciplineInfo[]>('/api/disciplines')
    ])
    catalog.value = disciplines
    applyProfile(own)
  } catch {
    loadError.value = true
  } finally {
    loading.value = false
  }
})

const disciplineLimitReached = computed(() => form.disciplines.length >= MAX_DISCIPLINES)
const linkLimitReached = computed(() => form.links.length >= MAX_LINKS)

function addLink() {
  if (!linkLimitReached.value) {
    form.links.push({ label: '', url: '' })
  }
}

function removeLink(index: number) {
  form.links.splice(index, 1)
}

function onImageUpdated(kind: 'avatar' | 'banner', image: ImageInfo | null) {
  if (profile.value) {
    profile.value[kind] = image
  }
}

async function onSave() {
  saved.value = false
  const result = await saveForm.run(() => nuxtApp.$api.put<Profile>('/api/me/profile', {
    displayName: form.displayName,
    bio: form.bio,
    disciplines: form.disciplines,
    links: form.links,
    commentsEnabled: form.commentsEnabled
  }))

  if (result) {
    applyProfile(result)
    saved.value = true
    await auth.fetchMe() // Name im Header aktualisieren
  }
}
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
      v-else-if="loadError || !profile"
      variant="error"
    >
      {{ $t('studio.profile.loadFailed') }}
    </AlertMessage>

    <template v-else>
      <header class="studio__head">
        <div>
          <h1>{{ $t('studio.profile.title') }}</h1>
          <p class="muted">
            {{ $t('studio.profile.intro') }}
          </p>
        </div>
        <NuxtLink
          class="btn btn--outline"
          :to="profilePath(profile.username)"
        >
          {{ $t('studio.profile.viewPublic') }}
        </NuxtLink>
      </header>

      <section
        class="card studio__card"
        aria-labelledby="images-title"
      >
        <h2 id="images-title">
          {{ $t('studio.profile.images.title') }}
        </h2>
        <ImageUploader
          id="banner-upload"
          kind="banner"
          :label="$t('studio.profile.images.banner')"
          :hint="$t('studio.profile.images.bannerHint', { size: megabytes(BANNER_MAX_BYTES) })"
          :image="profile.banner"
          :max-bytes="BANNER_MAX_BYTES"
          @updated="onImageUpdated('banner', $event)"
        />
        <ImageUploader
          id="avatar-upload"
          kind="avatar"
          :label="$t('studio.profile.images.avatar')"
          :hint="$t('studio.profile.images.avatarHint', { size: megabytes(AVATAR_MAX_BYTES) })"
          :image="profile.avatar"
          :max-bytes="AVATAR_MAX_BYTES"
          @updated="onImageUpdated('avatar', $event)"
        />
        <p class="hint">
          {{ $t('studio.profile.images.metadata') }}
        </p>
      </section>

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
          aria-labelledby="identity-title"
        >
          <h2 id="identity-title">
            {{ $t('studio.profile.identity.title') }}
          </h2>

          <FormField
            id="profile-display-name"
            :label="$t('studio.profile.identity.displayName')"
            :error="saveForm.fieldError('displayName')"
          >
            <template #default="{ describedBy, invalid }">
              <input
                id="profile-display-name"
                v-model="form.displayName"
                class="input"
                type="text"
                name="displayName"
                autocomplete="name"
                required
                :maxlength="DISPLAY_NAME_MAX_LENGTH"
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              >
            </template>
          </FormField>

          <FormField
            id="profile-username"
            :label="$t('studio.profile.identity.username')"
            :hint="$t('studio.profile.identity.usernameHint', { address: profilePath(profile.username) })"
          >
            <template #default="{ describedBy }">
              <input
                id="profile-username"
                class="input"
                type="text"
                readonly
                :value="profile.username"
                :aria-describedby="describedBy"
              >
            </template>
          </FormField>

          <FormField
            id="profile-bio"
            :label="$t('studio.profile.identity.bio')"
            :hint="$t('studio.profile.identity.bioHint')"
            :error="saveForm.fieldError('bio')"
          >
            <template #default="{ describedBy, invalid }">
              <textarea
                id="profile-bio"
                v-model="form.bio"
                class="input profile-bio"
                name="bio"
                rows="6"
                :maxlength="BIO_MAX_LENGTH"
                :aria-describedby="describedBy"
                :aria-invalid="invalid"
              />
            </template>
          </FormField>
          <p class="hint">
            {{ $t('studio.profile.identity.bioCount', { count: form.bio.length, max: BIO_MAX_LENGTH }) }}
          </p>
        </section>

        <section
          class="card studio__card"
          aria-labelledby="disciplines-title"
        >
          <h2 id="disciplines-title">
            {{ $t('studio.profile.disciplines.title') }}
          </h2>

          <fieldset class="disciplines">
            <legend>{{ $t('studio.profile.disciplines.legend') }}</legend>
            <p class="hint">
              {{ $t('studio.profile.disciplines.hint', { max: MAX_DISCIPLINES }) }}
            </p>
            <div class="disciplines__list">
              <label
                v-for="discipline in catalog"
                :key="discipline.slug"
                class="discipline"
              >
                <input
                  v-model="form.disciplines"
                  type="checkbox"
                  :value="discipline.slug"
                  :disabled="disciplineLimitReached && !form.disciplines.includes(discipline.slug)"
                >
                <span>{{ $t(discipline.nameKey) }}</span>
              </label>
            </div>
            <p
              v-if="disciplineLimitReached"
              class="hint"
            >
              {{ $t('studio.profile.disciplines.limit', { max: MAX_DISCIPLINES }) }}
            </p>
            <p
              v-if="saveForm.fieldError('disciplines')"
              class="field-error"
            >
              {{ saveForm.fieldError('disciplines') }}
            </p>
          </fieldset>
        </section>

        <section
          class="card studio__card"
          aria-labelledby="links-title"
        >
          <h2 id="links-title">
            {{ $t('studio.profile.links.title') }}
          </h2>
          <p class="muted">
            {{ $t('studio.profile.links.intro') }}
          </p>

          <p
            v-if="saveForm.fieldError('links')"
            class="field-error"
          >
            {{ saveForm.fieldError('links') }}
          </p>

          <ul class="links">
            <li
              v-for="(link, index) in form.links"
              :key="index"
              class="links__row"
            >
              <fieldset class="links__fieldset">
                <legend class="visually-hidden">
                  {{ $t('studio.profile.links.row', { n: index + 1 }) }}
                </legend>

                <FormField
                  :id="`link-${index}-label`"
                  :label="$t('studio.profile.links.label')"
                  :error="saveForm.fieldError(`links[${index}].label`)"
                >
                  <template #default="{ describedBy, invalid }">
                    <input
                      :id="`link-${index}-label`"
                      v-model="form.links[index]!.label"
                      class="input"
                      type="text"
                      :maxlength="LINK_LABEL_MAX_LENGTH"
                      :aria-describedby="describedBy"
                      :aria-invalid="invalid"
                    >
                  </template>
                </FormField>

                <FormField
                  :id="`link-${index}-url`"
                  :label="$t('studio.profile.links.url')"
                  :error="saveForm.fieldError(`links[${index}].url`)"
                >
                  <template #default="{ describedBy, invalid }">
                    <input
                      :id="`link-${index}-url`"
                      v-model="form.links[index]!.url"
                      class="input"
                      type="url"
                      inputmode="url"
                      autocomplete="off"
                      :placeholder="$t('studio.profile.links.urlPlaceholder')"
                      :maxlength="LINK_URL_MAX_LENGTH"
                      :aria-describedby="describedBy"
                      :aria-invalid="invalid"
                    >
                  </template>
                </FormField>

                <button
                  type="button"
                  class="btn btn--danger links__remove"
                  @click="removeLink(index)"
                >
                  {{ $t('studio.profile.links.remove', { n: index + 1 }) }}
                </button>
              </fieldset>
            </li>
          </ul>

          <div>
            <button
              type="button"
              class="btn btn--outline"
              :disabled="linkLimitReached"
              @click="addLink"
            >
              {{ $t('studio.profile.links.add') }}
            </button>
            <p
              v-if="linkLimitReached"
              class="hint"
            >
              {{ $t('studio.profile.links.limit', { max: MAX_LINKS }) }}
            </p>
          </div>
        </section>

        <section
          class="card studio__card"
          aria-labelledby="settings-title"
        >
          <h2 id="settings-title">
            {{ $t('studio.profile.settings.title') }}
          </h2>
          <label class="checkbox">
            <input
              v-model="form.commentsEnabled"
              type="checkbox"
              name="commentsEnabled"
              aria-describedby="comments-hint"
            >
            <span>{{ $t('studio.profile.settings.comments') }}</span>
          </label>
          <p
            id="comments-hint"
            class="hint"
          >
            {{ $t('studio.profile.settings.commentsHint') }}
          </p>
        </section>

        <AlertMessage
          v-if="saved"
          variant="success"
        >
          {{ $t('studio.profile.saved') }}
        </AlertMessage>

        <div>
          <button
            type="submit"
            class="btn btn--primary"
            :disabled="saveForm.disabled.value"
          >
            {{ saveForm.pending.value ? $t('studio.profile.saving') : $t('studio.profile.save') }}
          </button>
        </div>
      </form>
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

  &__card {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    padding: var(--space-5);
  }
}

.profile-bio {
  resize: vertical;
  min-height: 140px;
}

.disciplines {
  display: flex;
  flex-direction: column;
  gap: var(--space-3);
  margin: 0;
  padding: 0;
  border: 0;

  legend {
    padding: 0;
    color: var(--text);
    font-size: 0.875rem;
    font-weight: 600;
  }

  &__list {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2);
  }
}

.discipline {
  display: inline-flex;
  align-items: center;
  gap: var(--space-2);
  min-height: var(--tap-target);
  padding-inline: var(--space-4);
  border: 1px solid var(--accent-line);
  border-radius: 999px;
  color: var(--accent-text);
  cursor: pointer;

  input {
    width: 20px;
    height: 20px;
    margin: 0;
    accent-color: var(--accent);
  }

  &:has(input:checked) {
    border-color: var(--accent-text);
    background: var(--chip-selected);
    color: var(--text);
  }

  &:has(input:disabled) {
    cursor: not-allowed;
    opacity: 0.55;
  }

  &:has(input:focus-visible) {
    outline: 2px solid var(--accent-text);
    outline-offset: 2px;
  }
}

.links {
  display: flex;
  flex-direction: column;
  gap: var(--space-4);
  margin: 0;
  padding: 0;
  list-style: none;

  &__fieldset {
    display: grid;
    grid-template-columns: minmax(0, 1fr) minmax(0, 2fr);
    gap: var(--space-3);
    margin: 0;
    padding: var(--space-4);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);

    @media (width <= 640px) {
      grid-template-columns: minmax(0, 1fr);
    }
  }

  &__remove {
    grid-column: 1 / -1;
    justify-self: start;
  }
}
</style>
