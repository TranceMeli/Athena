<script setup lang="ts">
import { parseApiError } from '~/utils/api'
import { IMAGE_ACCEPT, megabytes } from '~/utils/profile'
import {
  AUDIO_ACCEPT,
  AUDIO_MAX_BYTES,
  WORK_IMAGE_MAX_BYTES,
  WORK_MAX_IMAGES,
  formatBytes,
  formatDuration,
  type AudioInfo,
  type MediaKind,
  type WorkImage
} from '~/utils/works'
import { checkFile, type FileProblem } from '~/utils/wizard'

/**
 * Schritt "Dateien": mehrere Dateien auf einmal (Ablegen oder Auswaehlen), eine Datei nach der anderen hochladen,
 * Reihenfolge per Ziehen oder Schaltflaechen aendern, Titelbild ist das erste Bild.
 * Der Fortschritt wird je Datei angezeigt (Wartend, Laedt, Fertig, Fehler) und insgesamt als Balken.
 */
const props = defineProps<{
  workId: string
  kind: MediaKind
}>()

/** Bilder und Audiodatei des Werks (v-model), damit der Assistent und die Vorschau sie sofort sehen. */
const images = defineModel<WorkImage[]>('images', { required: true })
const audio = defineModel<AudioInfo | null>('audio', { required: true })

const { t } = useI18n()
const nuxtApp = useNuxtApp()

type ItemState = 'queued' | 'uploading' | 'done' | 'error'
interface QueueItem {
  key: number
  file: File
  state: ItemState
  error: string | null
}

const queue = ref<QueueItem[]>([])
const processing = ref(false)
const dragOver = ref(false)
const message = ref<string | null>(null)
const notice = ref<string | null>(null)
let counter = 0

const isAudio = computed(() => props.kind === 'Audio')
const finished = computed(() => queue.value.filter(i => i.state === 'done' || i.state === 'error').length)
const overall = computed(() => (queue.value.length === 0 ? 0 : Math.round((finished.value / queue.value.length) * 100)))
const activeUploads = computed(() => queue.value.some(i => i.state === 'queued' || i.state === 'uploading'))

function problemText(problem: FileProblem): string {
  return t(`studio.works.wizard.files.problem.${problem}`, {
    size: megabytes(isAudio.value ? AUDIO_MAX_BYTES : WORK_IMAGE_MAX_BYTES)
  })
}

function apiMessage(e: unknown): string {
  const parsed = parseApiError(e)
  return parsed.fieldErrors.file?.[0] ?? parsed.title ?? t('errors.generic')
}

// ---------- Hinzufuegen ----------

function addFiles(files: File[]) {
  message.value = null
  notice.value = null
  if (queue.value.every(i => i.state === 'done' || i.state === 'error')) {
    queue.value = [] // neue Runde: alte, abgeschlossene Eintraege ausblenden
  }

  // Audio: genau eine Datei (sie ersetzt die vorhandene). Bilder: bis zur Obergrenze.
  const wanted = isAudio.value ? files.slice(0, 1) : files
  let room = WORK_MAX_IMAGES - images.value.length - queue.value.filter(i => i.state !== 'error').length

  for (const file of wanted) {
    const problem = checkFile(isAudio.value ? 'audio' : 'image', file)
    const item: QueueItem = { key: ++counter, file, state: 'queued', error: null }
    if (problem) {
      item.state = 'error'
      item.error = problemText(problem)
    } else if (!isAudio.value && room <= 0) {
      item.state = 'error'
      item.error = t('studio.works.images.limit', { max: WORK_MAX_IMAGES })
    } else {
      room--
    }
    queue.value.push(item)
  }

  void processQueue()
}

async function processQueue() {
  if (processing.value) {
    return
  }
  processing.value = true
  try {
    let next = queue.value.find(i => i.state === 'queued')
    while (next) {
      next.state = 'uploading'
      try {
        await upload(next.file)
        next.state = 'done'
      } catch (e) {
        next.state = 'error'
        next.error = apiMessage(e)
      }
      next = queue.value.find(i => i.state === 'queued')
    }
  } finally {
    processing.value = false
  }
  const done = queue.value.filter(i => i.state === 'done').length
  if (done > 0) {
    notice.value = t('studio.works.wizard.files.uploaded', done)
  }
}

async function upload(file: File) {
  const form = new FormData()
  form.append('file', file)
  if (isAudio.value) {
    audio.value = await nuxtApp.$api.post<AudioInfo>(`/api/me/works/${props.workId}/audio`, form)
  } else {
    images.value = [...images.value, await nuxtApp.$api.post<WorkImage>(`/api/me/works/${props.workId}/images`, form)]
  }
}

function onPick(event: Event) {
  const input = event.target as HTMLInputElement
  addFiles(Array.from(input.files ?? []))
  input.value = ''
}

function onDropFiles(event: DragEvent) {
  dragOver.value = false
  addFiles(Array.from(event.dataTransfer?.files ?? []))
}

// ---------- Reihenfolge und Entfernen ----------

const dragIndex = ref<number | null>(null)

async function reorder(from: number, to: number) {
  const before = images.value
  if (from === to || to < 0 || to >= before.length) {
    return
  }
  message.value = null
  const list = [...before]
  const [moved] = list.splice(from, 1)
  list.splice(to, 0, moved!)
  images.value = list
  try {
    await nuxtApp.$api.put(`/api/me/works/${props.workId}/images/order`, { imageIds: list.map(i => i.id) })
    notice.value = t('studio.works.images.moved')
  } catch (e) {
    images.value = before
    message.value = apiMessage(e)
  }
}

function onDragStart(index: number, event: DragEvent) {
  dragIndex.value = index
  event.dataTransfer?.setData('text/plain', String(index))
}

async function onDropOn(index: number) {
  const from = dragIndex.value
  dragIndex.value = null
  if (from !== null) {
    await reorder(from, index)
  }
}

async function removeImage(image: WorkImage) {
  message.value = null
  try {
    await nuxtApp.$api.delete(`/api/me/works/${props.workId}/images/${image.id}`)
    images.value = images.value.filter(i => i.id !== image.id)
    notice.value = t('studio.works.images.removed')
  } catch (e) {
    message.value = apiMessage(e)
  }
}

async function removeAudio() {
  message.value = null
  try {
    await nuxtApp.$api.delete(`/api/me/works/${props.workId}/audio`)
    audio.value = null
    notice.value = t('studio.works.audio.removed')
  } catch (e) {
    message.value = apiMessage(e)
  }
}
</script>

<template>
  <div class="files">
    <section
      class="card files__card"
      aria-labelledby="files-upload"
    >
      <h2 id="files-upload">
        {{ isAudio ? $t('studio.works.wizard.files.audioTitle') : $t('studio.works.wizard.files.imagesTitle') }}
      </h2>

      <div
        :class="['files__drop', { 'files__drop--over': dragOver }]"
        @dragenter.prevent="dragOver = true"
        @dragover.prevent="dragOver = true"
        @dragleave.prevent="dragOver = false"
        @drop.prevent="onDropFiles"
      >
        <p class="files__drop-title">
          {{ $t('studio.works.wizard.files.drop') }}
        </p>
        <p class="muted">
          {{ $t('studio.works.wizard.files.or') }}
        </p>
        <label class="btn btn--outline files__choose">
          {{ isAudio ? (audio ? $t('studio.works.audio.replace') : $t('studio.works.audio.add')) : $t('studio.works.wizard.files.choose') }}
          <input
            class="visually-hidden"
            type="file"
            :multiple="!isAudio"
            :accept="isAudio ? AUDIO_ACCEPT : IMAGE_ACCEPT"
            :disabled="activeUploads"
            @change="onPick"
          >
        </label>
        <p class="hint">
          {{ isAudio
            ? $t('studio.works.audio.intro', { size: megabytes(AUDIO_MAX_BYTES) })
            : $t('studio.works.wizard.files.imageHint', { size: megabytes(WORK_IMAGE_MAX_BYTES), max: WORK_MAX_IMAGES }) }}
        </p>
      </div>

      <div
        v-if="queue.length"
        class="files__progress"
      >
        <div class="files__overall">
          <span>{{ $t('studio.works.wizard.files.progress', { done: finished, total: queue.length }) }}</span>
          <div
            class="bar"
            role="progressbar"
            :aria-label="$t('studio.works.wizard.files.overall')"
            aria-valuemin="0"
            aria-valuemax="100"
            :aria-valuenow="overall"
          >
            <div
              class="bar__fill"
              :style="{ width: `${overall}%` }"
            />
          </div>
        </div>
        <ul class="files__queue">
          <li
            v-for="item in queue"
            :key="item.key"
            class="files__queue-item"
          >
            <span class="files__name">{{ item.file.name }}</span>
            <span :class="['files__state', `files__state--${item.state}`]">
              {{ item.state === 'error' ? item.error : $t(`studio.works.wizard.files.state.${item.state}`) }}
              <template v-if="item.state !== 'error'"> · {{ formatBytes(item.file.size) }}</template>
            </span>
          </li>
        </ul>
      </div>

      <div
        class="files__status"
        role="status"
      >
        <template v-if="message">
          <AlertMessage variant="error">
            {{ message }}
          </AlertMessage>
        </template>
        <template v-else-if="notice && !activeUploads">
          <AlertMessage variant="success">
            {{ notice }}
          </AlertMessage>
        </template>
      </div>
    </section>

    <section
      v-if="isAudio && audio"
      class="card files__card"
      aria-labelledby="files-audio"
    >
      <h2 id="files-audio">
        {{ $t('studio.works.audio.title') }}
      </h2>
      <p class="files__audio">
        <strong>{{ audio.contentType === 'audio/mpeg' ? 'MP3' : 'WAV' }}</strong>
        · {{ formatDuration(audio.durationSeconds) }} · {{ formatBytes(audio.sizeBytes) }}
      </p>
      <div>
        <button
          type="button"
          class="btn btn--danger"
          @click="removeAudio"
        >
          {{ $t('studio.works.audio.remove') }}
        </button>
      </div>
    </section>

    <section
      v-if="!isAudio || images.length"
      class="card files__card"
      aria-labelledby="files-list"
    >
      <h2 id="files-list">
        {{ isAudio ? $t('studio.works.images.coverTitle') : $t('studio.works.wizard.files.listTitle', { count: images.length, max: WORK_MAX_IMAGES }) }}
      </h2>
      <p
        v-if="images.length === 0"
        class="muted"
      >
        {{ $t('studio.works.wizard.files.empty') }}
      </p>
      <ul
        v-else
        class="files__images"
      >
        <li
          v-for="(image, index) in images"
          :key="image.id"
          class="files__image"
          :draggable="images.length > 1"
          @dragstart="onDragStart(index, $event)"
          @dragover.prevent
          @drop.prevent="onDropOn(index)"
        >
          <span
            v-if="images.length > 1"
            class="files__handle"
            aria-hidden="true"
            :title="$t('studio.works.wizard.files.dragHint')"
          >
            <svg
              width="18"
              height="18"
              viewBox="0 0 24 24"
              fill="currentColor"
            ><circle
              cx="9"
              cy="6"
              r="1.6"
            /><circle
              cx="15"
              cy="6"
              r="1.6"
            /><circle
              cx="9"
              cy="12"
              r="1.6"
            /><circle
              cx="15"
              cy="12"
              r="1.6"
            /><circle
              cx="9"
              cy="18"
              r="1.6"
            /><circle
              cx="15"
              cy="18"
              r="1.6"
            /></svg>
          </span>
          <span class="files__thumb">
            <ProfileImage
              :image="image.image"
              sizes="96px"
              :prefer="['s', 'm']"
              :alt="image.altText"
            />
          </span>
          <span class="files__label">
            {{ index === 0 ? $t('studio.works.images.cover') : $t('studio.works.images.position', { n: index + 1 }) }}
          </span>
          <span class="files__actions">
            <button
              type="button"
              class="btn btn--outline"
              :disabled="index === 0"
              :aria-label="$t('studio.works.images.moveEarlierLabel', { n: index + 1 })"
              @click="reorder(index, index - 1)"
            >
              {{ $t('studio.works.images.moveEarlier') }}
            </button>
            <button
              type="button"
              class="btn btn--outline"
              :disabled="index === images.length - 1"
              :aria-label="$t('studio.works.images.moveLaterLabel', { n: index + 1 })"
              @click="reorder(index, index + 1)"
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
          </span>
        </li>
      </ul>
      <p
        v-if="images.length > 1"
        class="hint"
      >
        {{ $t('studio.works.wizard.files.orderHint') }}
      </p>
    </section>
  </div>
</template>

<style lang="scss" scoped>
.files {
  display: flex;
  flex-direction: column;
  gap: var(--space-5);

  &__card {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    padding: var(--space-5);
  }

  &__drop {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: var(--space-2);
    padding: var(--space-6);
    border: 2px dashed var(--input-line);
    border-radius: var(--radius-m);
    background: var(--bg);
    text-align: center;

    &--over {
      border-color: var(--accent-text);
      background: var(--chip-selected);
    }

    p {
      margin: 0;
    }
  }

  &__drop-title {
    color: var(--text);
    font-weight: 600;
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

  &__progress {
    display: flex;
    flex-direction: column;
    gap: var(--space-3);
  }

  &__overall {
    display: flex;
    flex-direction: column;
    gap: var(--space-2);
    font-size: 0.875rem;
    font-weight: 600;
  }

  &__queue {
    display: flex;
    flex-direction: column;
    gap: var(--space-2);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  &__queue-item {
    display: flex;
    flex-wrap: wrap;
    justify-content: space-between;
    gap: var(--space-2);
    padding: var(--space-3) var(--space-4);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);
    font-size: 0.9375rem;
  }

  &__name {
    overflow-wrap: anywhere;
    font-weight: 600;
  }

  &__state {
    color: var(--muted);

    &--done {
      color: var(--ok-text);
    }

    &--error {
      color: var(--danger-text);
      font-weight: 600;
    }
  }

  &__status:empty {
    display: none;
  }

  &__audio {
    margin: 0;
  }

  &__images {
    display: flex;
    flex-direction: column;
    gap: var(--space-3);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  &__image {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-3);
    padding: var(--space-3);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);
    background: var(--surface);
  }

  &__handle {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: var(--tap-target);
    height: var(--tap-target);
    color: var(--muted);
    cursor: grab;
  }

  &__thumb img {
    display: block;
    width: 96px;
    height: 72px;
    border-radius: var(--radius-s);
    background: var(--surface2);
    object-fit: cover;
  }

  &__label {
    flex: 1;
    min-width: 100px;
    font-weight: 600;
  }

  &__actions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2);
  }
}

.bar {
  height: 8px;
  overflow: hidden;
  border-radius: 4px;
  background: var(--surface2);

  &__fill {
    height: 100%;
    background: var(--accent);
    transition: width 0.2s ease;
  }
}

.hint {
  margin: 0;
  color: var(--muted);
  font-size: 0.875rem;
}
</style>
