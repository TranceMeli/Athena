<script setup lang="ts">
import { parseApiError } from '~/utils/api'
import { AVATAR_MAX_BYTES, BANNER_MAX_BYTES, IMAGE_ACCEPT, megabytes, type ImageInfo, type Profile } from '~/utils/profile'

/**
 * Bilder des Profils: oben die Vorschau genau wie auf der oeffentlichen Seite (Banner, Profilbild darueber),
 * darunter je Bild klare Schaltflaechen. Die Dateiauswahl ist ein echtes Eingabefeld (Tastatur, Screenreader),
 * nur unsichtbar; die Schaltflaeche davor ist sein Beschriftungs-Element.
 */
const props = defineProps<{
  profile: Pick<Profile, 'avatar' | 'banner'>
}>()

const emit = defineEmits<{ updated: [kind: 'avatar' | 'banner', image: ImageInfo | null] }>()

type Kind = 'avatar' | 'banner'

const { t } = useI18n()
const nuxtApp = useNuxtApp()

const pending = ref<Kind | null>(null)
const error = ref<string | null>(null)
const notice = ref<string | null>(null)

const maxBytes = { avatar: AVATAR_MAX_BYTES, banner: BANNER_MAX_BYTES }

async function onFileChange(kind: Kind, event: Event) {
  const input = event.target as HTMLInputElement
  const file = input.files?.[0]
  if (!file) {
    return
  }

  error.value = null
  notice.value = null

  // Schnelle Vorpruefung; verbindlich prueft die API (Inhalt, Format, Groesse).
  if (file.size > maxBytes[kind]) {
    error.value = t('studio.profile.images.tooLarge', { size: megabytes(maxBytes[kind]) })
    input.value = ''
    return
  }

  pending.value = kind
  try {
    const form = new FormData()
    form.append('file', file)
    emit('updated', kind, await nuxtApp.$api.post<ImageInfo>(`/api/me/profile/${kind}`, form))
    notice.value = t('studio.profile.images.uploaded')
  } catch (e) {
    const parsed = parseApiError(e)
    error.value = parsed.fieldErrors.file?.[0] ?? parsed.title ?? t('errors.generic')
  } finally {
    pending.value = null
    input.value = '' // dieselbe Datei spaeter nochmals waehlen koennen
  }
}

async function onRemove(kind: Kind) {
  error.value = null
  notice.value = null
  pending.value = kind
  try {
    await nuxtApp.$api.delete(`/api/me/profile/${kind}`)
    emit('updated', kind, null)
    notice.value = t('studio.profile.images.removed')
  } catch (e) {
    error.value = parseApiError(e).title ?? t('errors.generic')
  } finally {
    pending.value = null
  }
}

const controls = computed(() => [
  { kind: 'banner' as const, image: props.profile.banner },
  { kind: 'avatar' as const, image: props.profile.avatar }
])
</script>

<template>
  <div class="images">
    <div
      class="images__preview"
      aria-hidden="true"
    >
      <div class="images__banner">
        <ProfileImage
          v-if="profile.banner"
          :image="profile.banner"
          sizes="(min-width: 800px) 640px, 100vw"
          :prefer="['m', 'l']"
        />
      </div>
      <div class="images__avatar">
        <ProfileImage
          v-if="profile.avatar"
          :image="profile.avatar"
          sizes="96px"
          :prefer="['m', 'l', 's']"
        />
        <PersonIcon v-else />
      </div>
    </div>
    <p class="hint">
      {{ $t('studio.profile.images.previewHint') }}
    </p>

    <ul class="images__controls">
      <li
        v-for="control in controls"
        :key="control.kind"
        class="images__control"
      >
        <div class="images__text">
          <strong>{{ $t(`studio.profile.images.${control.kind}`) }}</strong>
          <span class="hint">{{ $t(`studio.profile.images.${control.kind}Hint`, { size: megabytes(maxBytes[control.kind]) }) }}</span>
        </div>
        <div class="images__actions">
          <label
            class="btn btn--outline images__choose"
            :for="`${control.kind}-upload`"
          >
            {{ control.image ? $t(`studio.profile.images.replace.${control.kind}`) : $t(`studio.profile.images.choose.${control.kind}`) }}
            <input
              :id="`${control.kind}-upload`"
              class="visually-hidden"
              type="file"
              :accept="IMAGE_ACCEPT"
              :disabled="pending !== null"
              @change="onFileChange(control.kind, $event)"
            >
          </label>
          <button
            v-if="control.image"
            type="button"
            class="btn btn--danger"
            :disabled="pending !== null"
            @click="onRemove(control.kind)"
          >
            {{ $t(`studio.profile.images.remove.${control.kind}`) }}
          </button>
        </div>
      </li>
    </ul>

    <div class="images__status">
      <p
        v-if="pending"
        class="muted"
        role="status"
      >
        {{ $t('studio.profile.images.uploading') }}
      </p>
      <AlertMessage
        v-else-if="error"
        variant="error"
      >
        {{ error }}
      </AlertMessage>
      <AlertMessage
        v-else-if="notice"
        variant="success"
      >
        {{ notice }}
      </AlertMessage>
    </div>

    <p class="hint">
      {{ $t('studio.profile.images.metadata') }}
    </p>
  </div>
</template>

<style lang="scss" scoped>
.images {
  display: flex;
  flex-direction: column;
  gap: var(--space-3);

  &__preview {
    position: relative;
    padding-bottom: 44px; // Platz fuer das halb ueberlappende Profilbild
  }

  &__banner {
    overflow: hidden;
    border: 1px solid var(--line);
    border-radius: var(--radius-l);
    background: linear-gradient(135deg, var(--surface2), var(--accent-line));
    aspect-ratio: 16 / 5;

    img {
      display: block;
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
  }

  &__avatar {
    position: absolute;
    bottom: 0;
    left: var(--space-5);
    display: flex;
    align-items: center;
    justify-content: center;
    width: 96px;
    height: 96px;
    overflow: hidden;
    border: 4px solid var(--surface);
    border-radius: 50%;
    background: var(--surface2);

    img {
      display: block;
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
  }

  &__controls {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(280px, 1fr));
    gap: var(--space-4);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  &__control {
    display: flex;
    flex-direction: column;
    gap: var(--space-3);
    padding: var(--space-4);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);
  }

  &__text {
    display: flex;
    flex-direction: column;
    gap: var(--space-1);
  }

  &__actions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2);
  }

  &__choose {
    cursor: pointer;

    &:has(input:focus-visible) {
      outline: 2px solid var(--accent-text);
      outline-offset: 2px;
    }

    &:has(input:disabled) {
      cursor: not-allowed;
      opacity: 0.55;
    }
  }

  &__status:empty {
    display: none;
  }
}

.hint {
  margin: 0;
  color: var(--muted);
  font-size: 0.875rem;
}
</style>
