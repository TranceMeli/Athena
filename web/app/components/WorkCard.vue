<script setup lang="ts">
import { coverRatio, formatDuration, type DiscoverWork, type WorkSummary } from '~/utils/works'

/** Kachel fuer ein Werk: Titelbild, Titel, Disziplin. Die ganze Kachel ist ein Link. */
defineProps<{
  work: WorkSummary | DiscoverWork
  to: string
  /** Bild in seinem eigenen Seitenverhaeltnis zeigen (kein Zuschnitt), z. B. im Raster ohne feste Hoehe. */
  natural?: boolean
}>()
</script>

<template>
  <NuxtLink
    :to="to"
    class="work-card card"
  >
    <span
      class="work-card__media"
      :style="natural ? { aspectRatio: String(coverRatio(work.cover)) } : undefined"
    >
      <ProfileImage
        v-if="work.cover"
        :image="work.cover.image"
        sizes="(min-width: 900px) 320px, (min-width: 560px) 45vw, 100vw"
        :prefer="['m', 's', 'l']"
      />
    </span>
    <span :class="['work-card__body', { 'work-card__body--audio': work.audio }]">
      <span class="work-card__title">{{ work.title }}</span>
      <span class="work-card__meta muted">
        <template v-if="'author' in work">{{ work.author.displayName }} · </template>{{ $t(work.discipline.nameKey) }}<template v-if="work.year"> · {{ work.year }}</template><template v-if="work.audio"> · {{ formatDuration(work.audio.durationSeconds) }}</template>
      </span>
    </span>
    <slot />
  </NuxtLink>
</template>

<style lang="scss" scoped>
.work-card {
  display: flex;
  flex-direction: column;
  overflow: hidden;
  color: var(--text);
  text-decoration: none;
  transition: border-color 0.15s ease;

  &:hover {
    border-color: var(--accent-text);
  }

  &:focus-visible {
    outline: 2px solid var(--accent-text);
    outline-offset: 2px;
  }

  &__media {
    display: block;
    aspect-ratio: 4 / 3;
    background: linear-gradient(135deg, var(--surface2), var(--accent-line));

    img {
      display: block;
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
  }

  &__body {
    display: flex;
    flex-direction: column;
    gap: var(--space-1);
    padding: var(--space-4);

    // Platz fuer den Vorschau-Knopf unten rechts (liegt ausserhalb des Links ueber der Kachel).
    &--audio {
      padding-right: 120px;
    }
  }

  &__title {
    font-family: var(--font-head);
    font-size: 1.0625rem;
    font-weight: 600;
    overflow-wrap: anywhere;
  }

  &__meta {
    font-size: 0.875rem;
  }
}
</style>
