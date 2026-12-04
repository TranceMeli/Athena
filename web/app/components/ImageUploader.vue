<script setup lang="ts">
import { parseApiError } from '~/utils/api'
import { IMAGE_ACCEPT, megabytes, type ImageInfo } from '~/utils/profile'

const props = defineProps<{
  id: string
  kind: 'avatar' | 'banner'
  label: string
  hint: string
  image: ImageInfo | null
  maxBytes: number
}>()

const emit = defineEmits<{ updated: [image: ImageInfo | null] }>()

const { t } = useI18n()
const nuxtApp = useNuxtApp()

const pending = ref(false)
const error = ref<string | null>(null)
const notice = ref<string | null>(null)
const input = ref<HTMLInputElement | null>(null)

const hintId = computed(() => `${props.id}-hint`)
const statusId = computed(() => `${props.id}-status`)

async function onFileChange(event: Event) {
  const file = (event.target as HTMLInputElement).files?.[0]
  if (!file) {
    return
  }

  error.value = null
  notice.value = null

  // Schnelle Vorpruefung; verbindlich prueft die API (Inhalt, Format, Groesse).
  if (file.size > props.maxBytes) {
    error.value = t('studio.profile.images.tooLarge', { size: megabytes(props.maxBytes) })
    resetInput()
    return
  }

  pending.value = true
  try {
    const form = new FormData()
    form.append('file', file)
    const saved = await nuxtApp.$api.post<ImageInfo>(`/api/me/profile/${props.kind}`, form)
    emit('updated', saved)
    notice.value = t('studio.profile.images.uploaded')
  } catch (e) {
    const parsed = parseApiError(e)
    error.value = parsed.fieldErrors.file?.[0] ?? parsed.title ?? t('errors.generic')
  } finally {
    pending.value = false
    resetInput()
  }
}

async function onRemove() {
  error.value = null
  notice.value = null
  pending.value = true
  try {
    await nuxtApp.$api.delete(`/api/me/profile/${props.kind}`)
    emit('updated', null)
    notice.value = t('studio.profile.images.removed')
  } catch (e) {
    error.value = parseApiError(e).title ?? t('errors.generic')
  } finally {
    pending.value = false
  }
}

// Gleiche Datei spaeter nochmals waehlen koennen.
function resetInput() {
  if (input.value) {
    input.value.value = ''
  }
}
</script>

<template>
  <div class="uploader">
    <label :for="id">{{ label }}</label>

    <div :class="['uploader__preview', `uploader__preview--${kind}`]">
      <ProfileImage
        v-if="image"
        :image="image"
        :sizes="kind === 'banner' ? '(min-width: 800px) 640px, 100vw' : '128px'"
        :prefer="kind === 'banner' ? ['m', 'l'] : ['m', 'l', 's']"
      />
      <PersonIcon v-else-if="kind === 'avatar'" />
    </div>

    <input
      :id="id"
      ref="input"
      class="input uploader__input"
      type="file"
      :accept="IMAGE_ACCEPT"
      :disabled="pending"
      :aria-describedby="`${hintId} ${statusId}`"
      @change="onFileChange"
    >
    <p
      :id="hintId"
      class="hint"
    >
      {{ hint }}
    </p>

    <div
      :id="statusId"
      class="uploader__status"
    >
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

    <div v-if="image">
      <button
        type="button"
        class="btn btn--outline"
        :disabled="pending"
        @click="onRemove"
      >
        {{ $t('studio.profile.images.remove') }}
      </button>
    </div>
  </div>
</template>

<style lang="scss" scoped>
.uploader {
  display: flex;
  flex-direction: column;
  gap: var(--space-2);

  > label {
    color: var(--text);
    font-size: 0.875rem;
    font-weight: 600;
  }

  &__preview {
    position: relative;
    overflow: hidden;
    border: 1px solid var(--line);
    background: var(--surface2);

    img {
      display: block;
      width: 100%;
      height: 100%;
      object-fit: cover;
    }

    &--banner {
      width: 100%;
      aspect-ratio: 16 / 5;
      border-radius: var(--radius-m);
      background: linear-gradient(135deg, var(--surface2), var(--accent-line));
    }

    &--avatar {
      display: flex;
      align-items: center;
      justify-content: center;
      width: 128px;
      height: 128px;
      border-radius: 50%;
    }
  }

  &__input {
    padding-block: var(--space-2);
  }

  &__status:empty {
    display: none;
  }
}
</style>
