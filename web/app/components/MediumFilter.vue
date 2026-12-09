<script setup lang="ts">
import type { DisciplineInfo } from '~/utils/profile'

// Filter nach Medium: eine Reihe flacher Schaltflaechen, seitlich scrollbar, mit Pfeil am Rand (wie bei DeviantArt).
defineProps<{
  disciplines: DisciplineInfo[]
  selected: string
}>()
defineEmits<{ select: [slug: string] }>()

const list = ref<HTMLElement | null>(null)
const canScrollLeft = ref(false)
const canScrollRight = ref(false)

function update() {
  const el = list.value
  if (!el) {
    return
  }
  canScrollLeft.value = el.scrollLeft > 1
  canScrollRight.value = el.scrollLeft + el.clientWidth < el.scrollWidth - 1
}

function scrollBy(direction: -1 | 1) {
  const el = list.value
  if (el) {
    const reduce = window.matchMedia('(prefers-reduced-motion: reduce)').matches
    el.scrollBy({ left: direction * el.clientWidth * 0.7, behavior: reduce ? 'auto' : 'smooth' })
  }
}

onMounted(() => {
  update()
  const observer = new ResizeObserver(update)
  if (list.value) {
    observer.observe(list.value)
  }
  onBeforeUnmount(() => observer.disconnect())
})
</script>

<template>
  <div class="medium-filter">
    <button
      v-if="canScrollLeft"
      type="button"
      class="medium-filter__arrow medium-filter__arrow--left"
      :aria-label="$t('discover.mediaPrevious')"
      @click="scrollBy(-1)"
    >
      <svg
        viewBox="0 0 24 24"
        fill="none"
        stroke="currentColor"
        stroke-width="2.2"
        stroke-linecap="round"
        stroke-linejoin="round"
        aria-hidden="true"
      >
        <path d="M15 5l-7 7 7 7" />
      </svg>
    </button>

    <div
      ref="list"
      class="medium-filter__list"
      role="group"
      :aria-label="$t('discover.byMedium')"
      @scroll.passive="update"
    >
      <button
        v-for="item in [{ slug: '', label: $t('discover.all') }, ...disciplines.map(d => ({ slug: d.slug, label: $t(d.nameKey) }))]"
        :key="item.slug"
        type="button"
        class="medium-filter__item"
        :aria-pressed="selected === item.slug"
        @click="$emit('select', item.slug)"
      >
        {{ item.label }}
      </button>
    </div>

    <button
      v-if="canScrollRight"
      type="button"
      class="medium-filter__arrow medium-filter__arrow--right"
      :aria-label="$t('discover.mediaNext')"
      @click="scrollBy(1)"
    >
      <svg
        viewBox="0 0 24 24"
        fill="none"
        stroke="currentColor"
        stroke-width="2.2"
        stroke-linecap="round"
        stroke-linejoin="round"
        aria-hidden="true"
      >
        <path d="M9 5l7 7-7 7" />
      </svg>
    </button>
  </div>
</template>

<style lang="scss" scoped>
.medium-filter {
  position: relative;

  &__list {
    display: flex;
    gap: var(--space-2);

    // Die 3 px Innenabstand halten Fokusring und Auswahlrahmen sichtbar; der negative Rand richtet die Buttons mit dem Raster aus.
    padding: 3px;
    margin-inline: -3px;
    overflow-x: auto;
    scroll-padding-inline: 48px;
    scrollbar-width: none;

    &::-webkit-scrollbar {
      display: none;
    }
  }

  &__item {
    // Die Buttons teilen sich die ganze Breite (bis zum Rand der Medien); wenn sie nicht passen, scrollt die Reihe.
    flex: 1 0 auto;
    min-height: var(--tap-target);
    padding-inline: var(--space-4);
    border: 1px solid var(--line2);
    border-radius: 6px;
    background: var(--surface);
    color: var(--text);
    font: inherit;
    font-size: 0.9375rem;
    font-weight: 600;
    cursor: pointer;
    white-space: nowrap;

    &:hover {
      border-color: var(--accent-line);
      background: var(--surface2);
    }

    // Ausgewaehlt: kraeftiger Akzentrahmen, Flaeche bleibt ruhig.
    &[aria-pressed='true'] {
      border-color: var(--accent-text);
      background: var(--chip-selected);
      box-shadow: 0 0 0 1px var(--accent-text);
    }

    &:focus-visible {
      outline: 2px solid var(--accent-text);
      outline-offset: 2px;
    }
  }

  &__arrow {
    position: absolute;
    top: 0;
    bottom: 0;
    z-index: 1;
    display: flex;
    align-items: center;
    width: 56px;
    padding: 0;
    border: 0;
    color: var(--text);
    cursor: pointer;

    svg {
      width: 22px;
      height: 22px;
    }

    &:hover {
      color: var(--accent-text);
    }

    &:focus-visible {
      outline: 2px solid var(--accent-text);
      outline-offset: -2px;
    }

    &--left {
      left: 0;
      justify-content: flex-start;
      background: linear-gradient(to right, var(--bg) 55%, transparent);
    }

    &--right {
      right: 0;
      justify-content: flex-end;
      background: linear-gradient(to left, var(--bg) 55%, transparent);
    }
  }
}
</style>
