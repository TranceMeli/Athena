<script setup lang="ts">
import type { CollectionSummary, DiscoverCollection } from '~/utils/collections'

/** Kachel fuer eine Sammlung oder Serie: Titelbild (nie beschnitten), Art, Titel und Anzahl der Werke. */
defineProps<{
  collection: CollectionSummary | DiscoverCollection
  to: string
}>()
</script>

<template>
  <NuxtLink
    :to="to"
    class="collection-card card"
  >
    <span class="collection-card__media">
      <ProfileImage
        v-if="collection.cover"
        :image="collection.cover.image"
        sizes="(min-width: 900px) 320px, 100vw"
        :prefer="['m', 's']"
      />
    </span>
    <span class="collection-card__body">
      <span class="collection-card__kind">{{ $t(`collections.kind.${collection.kind}`) }}</span>
      <span class="collection-card__title">{{ collection.title }}</span>
      <span class="muted collection-card__meta">
        <template v-if="'author' in collection">{{ collection.author.displayName }} · </template>{{ $t('collections.workCount', collection.workCount) }}
      </span>
    </span>
  </NuxtLink>
</template>

<style lang="scss" scoped>
.collection-card {
  display: flex;
  flex-direction: column;
  overflow: hidden;
  color: var(--text);
  text-decoration: none;

  &:hover {
    border-color: var(--accent-text);
  }

  &:focus-visible {
    outline: 2px solid var(--accent-text);
    outline-offset: 2px;
  }

  &__media {
    display: block;
    aspect-ratio: 16 / 9;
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
  }

  &__kind {
    color: var(--accent-text);
    font-size: 0.75rem;
    font-weight: 600;
    letter-spacing: 0.06em;
    text-transform: uppercase;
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
