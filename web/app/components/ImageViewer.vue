<script setup lang="ts">
import { pickVariant } from '~/utils/profile'
import { MAX_SCALE, MIN_SCALE, percent, pinchScale, toggleScale, zoomIn, zoomOut } from '~/utils/viewer'
import type { WorkImage } from '~/utils/works'

/**
 * Bildbetrachter fuer Werke: Zoom per Schaltflaeche, Tastatur (+ - 0), Doppelklick und Zwei-Finger-Zoom,
 * Vollbild, Pfeiltasten wechseln das Bild (nicht vergroessert) oder verschieben es (vergroessert).
 * Das Bild wird nie beschnitten. Die Bildbeschreibung steht auch als Text darunter.
 */
const props = withDefaults(defineProps<{
  images: WorkImage[]
  /** Zoom-Leiste und Hinweis zeigen. Bei Cover-Bildern von Audio-Werken ist Zoom unnoetig. */
  zoomable?: boolean
}>(), { zoomable: true })


const index = ref(0)
const scale = ref(MIN_SCALE)
const wrap = ref<HTMLElement | null>(null)
const stage = ref<HTMLElement | null>(null)
const fullscreen = ref(false)
const canFullscreen = ref(false)

const current = computed(() => props.images[index.value])
const large = computed(() => pickVariant(current.value?.image, ['l', 'm']))
const thumbs = computed(() => props.images.map(i => pickVariant(i.image, ['s', 'm'])))

const imageStyle = computed(() =>
  scale.value <= MIN_SCALE
    ? { maxWidth: '100%', maxHeight: '80vh', width: 'auto' }
    : { maxWidth: 'none', maxHeight: 'none', width: `${scale.value * 100}%` }
)

function select(next: number) {
  if (next < 0 || next >= props.images.length) {
    return
  }
  index.value = next
  scale.value = MIN_SCALE
  if (stage.value) {
    stage.value.scrollTo({ left: 0, top: 0 })
  }
}

function setScale(value: number) {
  scale.value = value
}

function onKeydown(event: KeyboardEvent) {
  if (event.key === '+' || event.key === '=') {
    setScale(zoomIn(scale.value))
  } else if (event.key === '-') {
    setScale(zoomOut(scale.value))
  } else if (event.key === '0') {
    setScale(MIN_SCALE)
  } else if (scale.value <= MIN_SCALE && event.key === 'ArrowLeft') {
    select(index.value - 1)
  } else if (scale.value <= MIN_SCALE && event.key === 'ArrowRight') {
    select(index.value + 1)
  } else {
    return
  }
  event.preventDefault()
}

// Zwei-Finger-Zoom ueber Pointer-Events.
const pointers = new Map<number, { x: number, y: number }>()
let pinchStart: { distance: number, scale: number } | null = null

function distance(): number {
  const [a, b] = [...pointers.values()]
  return a && b ? Math.hypot(a.x - b.x, a.y - b.y) : 0
}

function onPointerDown(event: PointerEvent) {
  pointers.set(event.pointerId, { x: event.clientX, y: event.clientY })
  if (pointers.size === 2) {
    pinchStart = { distance: distance(), scale: scale.value }
  }
}

function onPointerMove(event: PointerEvent) {
  if (!pointers.has(event.pointerId)) {
    return
  }
  pointers.set(event.pointerId, { x: event.clientX, y: event.clientY })
  if (pointers.size === 2 && pinchStart) {
    setScale(pinchScale(pinchStart.scale, pinchStart.distance, distance()))
  }
}

function onPointerEnd(event: PointerEvent) {
  pointers.delete(event.pointerId)
  if (pointers.size < 2) {
    pinchStart = null
  }
}

async function toggleFullscreen() {
  try {
    if (document.fullscreenElement) {
      await document.exitFullscreen()
    } else {
      await wrap.value?.requestFullscreen()
    }
  } catch {
    // Vollbild nicht erlaubt: der Betrachter bleibt wie er ist.
  }
}

function onFullscreenChange() {
  fullscreen.value = document.fullscreenElement === wrap.value
}

onMounted(() => {
  canFullscreen.value = Boolean(document.fullscreenEnabled)
  document.addEventListener('fullscreenchange', onFullscreenChange)
})
onBeforeUnmount(() => document.removeEventListener('fullscreenchange', onFullscreenChange))
</script>

<template>
  <section
    ref="wrap"
    class="viewer"
    :aria-label="$t('works.viewer.label')"
  >
    <figure class="viewer__figure">
      <div
        ref="stage"
        class="viewer__stage"
        tabindex="0"
        role="group"
        :aria-label="$t('works.viewer.stage', { n: index + 1, total: images.length })"
        :aria-describedby="images.length && zoomable ? 'viewer-hint' : undefined"
        @keydown="onKeydown"
        @dblclick="setScale(toggleScale(scale))"
        @pointerdown="onPointerDown"
        @pointermove="onPointerMove"
        @pointerup="onPointerEnd"
        @pointercancel="onPointerEnd"
      >
        <img
          v-if="large && current"
          :src="large.url"
          :width="large.width"
          :height="large.height"
          :alt="current.altText ?? ''"
          :style="imageStyle"
          draggable="false"
        >
        <p
          v-else
          class="viewer__empty muted"
        >
          {{ $t('works.viewer.noImages') }}
        </p>
      </div>
      <figcaption class="muted">
        {{ $t('works.viewer.imageOf', { n: index + 1, total: images.length }) }}
      </figcaption>
    </figure>

    <div
      v-if="images.length && zoomable"
      class="viewer__tools"
      role="toolbar"
      :aria-label="$t('works.viewer.tools')"
    >
      <button
        type="button"
        class="btn btn--outline viewer__icon"
        :disabled="scale <= MIN_SCALE"
        :aria-label="$t('works.viewer.zoomOut')"
        @click="setScale(zoomOut(scale))"
      >
        −
      </button>
      <button
        type="button"
        class="btn btn--outline viewer__icon"
        :disabled="scale >= MAX_SCALE"
        :aria-label="$t('works.viewer.zoomIn')"
        @click="setScale(zoomIn(scale))"
      >
        +
      </button>
      <button
        type="button"
        class="btn btn--outline"
        :disabled="scale <= MIN_SCALE"
        @click="setScale(MIN_SCALE)"
      >
        {{ $t('works.viewer.fit') }}
      </button>
      <button
        v-if="canFullscreen"
        type="button"
        class="btn btn--outline"
        :aria-pressed="fullscreen"
        @click="toggleFullscreen"
      >
        {{ fullscreen ? $t('works.viewer.exitFullscreen') : $t('works.viewer.fullscreen') }}
      </button>
      <span
        class="muted viewer__level"
        role="status"
      >{{ $t('works.viewer.level', { percent: percent(scale) }) }}</span>
    </div>
    <p
      v-if="images.length && zoomable"
      id="viewer-hint"
      class="hint"
    >
      {{ $t('works.viewer.hint') }}
    </p>

    <details
      v-if="current"
      class="viewer__description"
    >
      <summary>{{ $t('works.viewer.description') }}</summary>
      <p>{{ current.altText || $t('works.viewer.noDescription') }}</p>
    </details>

    <ul
      v-if="images.length > 1"
      class="viewer__thumbs"
      :aria-label="$t('works.images')"
    >
      <li
        v-for="(image, i) in images"
        :key="image.id"
      >
        <button
          type="button"
          class="viewer__thumb"
          :aria-pressed="i === index"
          :aria-label="$t('works.viewer.show', { n: i + 1, total: images.length })"
          @click="select(i)"
        >
          <img
            v-if="thumbs[i]"
            :src="thumbs[i]!.url"
            :width="thumbs[i]!.width"
            :height="thumbs[i]!.height"
            :alt="image.altText ?? ''"
          >
        </button>
      </li>
    </ul>
  </section>
</template>

<style lang="scss" scoped>
.viewer {
  display: flex;
  min-width: 0;
  flex-direction: column;
  gap: var(--space-4);
  background: var(--bg);

  &__figure {
    display: flex;
    flex-direction: column;
    gap: var(--space-2);
    margin: 0;
  }

  &__stage {
    display: flex;
    overflow: auto;
    max-height: 80vh;
    border: 1px solid var(--line);
    border-radius: var(--radius-l);
    background: var(--surface2);
    touch-action: pan-x pan-y;

    img {
      display: block;
      flex: none;
      height: auto;
      margin: auto;
      user-select: none;
    }

    &:focus-visible {
      outline: 2px solid var(--accent-text);
      outline-offset: 2px;
    }
  }

  &__empty {
    padding: var(--space-6);
  }

  &__tools {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-2);
  }

  &__icon {
    min-width: var(--tap-target);
    padding-inline: 0;
    font-size: 1.25rem;
  }

  &__level {
    margin-left: var(--space-2);
    font-size: 0.875rem;
  }

  &__description {
    padding-inline: var(--space-4);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);
    background: var(--surface);

    summary {
      display: flex;
      align-items: center;
      min-height: var(--tap-target);
      cursor: pointer;
      font-weight: 600;
    }

    p {
      margin: 0 0 var(--space-4);
    }
  }

  &__thumbs {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(96px, 1fr));
    gap: var(--space-3);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  &__thumb {
    display: block;
    width: 100%;
    padding: var(--space-1);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);
    background: var(--surface);
    cursor: pointer;

    img {
      display: block;
      width: 100%;
      height: 72px;
      object-fit: cover;
      border-radius: var(--radius-s);
    }

    &[aria-pressed='true'] {
      border: 2px solid var(--accent-text);
    }

    &:focus-visible {
      outline: 2px solid var(--accent-text);
      outline-offset: 2px;
    }
  }
}

.hint {
  margin: 0;
  color: var(--muted);
  font-size: 0.875rem;
}
</style>
