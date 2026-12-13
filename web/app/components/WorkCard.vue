<script setup lang="ts">
import { coverRatio, formatDuration, type DiscoverWork, type WorkSummary } from '~/utils/works'

/** Tile for a work: cover image, title, discipline. The whole tile is a link. */
defineProps<{
  work: WorkSummary | DiscoverWork
  to: string
  /** Show the image in its own aspect ratio (no cropping), e.g. in a grid without a fixed height. */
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
      <span
        v-if="work.cover"
        class="work-card__badge"
      >
        <MediumIcon :slug="work.discipline.slug" />
      </span>
      <MediumIcon
        v-else
        class="work-card__icon"
        :slug="work.discipline.slug"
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
  transition: border-color 0.15s ease, transform 0.15s ease;

  &:hover {
    border-color: var(--accent-text);
    transform: translateY(-2px);
  }

  &:focus-visible {
    outline: 2px solid var(--accent-text);
    outline-offset: 2px;
  }

  &__media {
    position: relative;
    display: flex;
    align-items: center;
    justify-content: center;
    aspect-ratio: 4 / 3;
    background: linear-gradient(135deg, var(--surface2), var(--accent-line));

    img {
      display: block;
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
  }

  // With a cover image: small badge at the top left, so the medium is recognizable at a glance.
  &__badge {
    position: absolute;
    top: var(--space-3);
    left: var(--space-3);
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 36px;
    height: 36px;
    border: 1px solid var(--line);
    border-radius: 10px;
    background: var(--surface);
    color: var(--accent-text);

    svg {
      width: 20px;
      height: 20px;
    }
  }

  // Works without a cover image show the symbol of their medium on the gradient.
  &__icon {
    width: 28%;
    max-width: 96px;
    height: auto;
    color: var(--accent-text);
    opacity: 0.85;
  }

  &__body {
    display: flex;
    flex-direction: column;
    gap: var(--space-1);
    padding: var(--space-4) var(--space-4) var(--space-5);

    // Room for the preview button at the bottom right (it sits outside the link, above the tile).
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
