<script setup lang="ts">
import { profilePath } from '~/utils/profile'
import { sharedCollectionWorkPath, type CollectionData } from '~/utils/collections'
import { workPath } from '~/utils/works'

/** Oeffentliche Seite einer Sammlung oder Serie, auch ueber einen Freundes-Link (dann ohne Favoriten und mit Links ueber den Link). */
const props = defineProps<{
  collection: CollectionData
  /** Token des Freundes-Links, wenn die Sammlung darueber geoeffnet wurde. */
  token?: string
}>()

const isSeries = computed(() => props.collection.kind === 'Series')

function linkFor(slug: string): string {
  return props.token
    ? sharedCollectionWorkPath(props.token, slug)
    : workPath(props.collection.author.username, slug)
}
</script>

<template>
  <article class="collection">
    <p
      v-if="token"
      class="collection__notice card"
      role="note"
    >
      {{ $t('collections.sharedNotice', { name: collection.author.displayName }) }}
    </p>

    <header class="collection__head">
      <p class="collection__kind">
        {{ $t(`collections.kind.${collection.kind}`) }}
      </p>
      <h1>{{ collection.title }}</h1>
      <p class="muted">
        {{ $t('works.by') }}
        <NuxtLink :to="profilePath(collection.author.username)">
          {{ collection.author.displayName }}
        </NuxtLink>
        · {{ $t('collections.workCount', collection.works.length) }}
      </p>
      <p
        v-if="collection.description"
        class="collection__description"
      >
        {{ collection.description }}
      </p>
      <div
        v-if="!token"
        class="collection__actions"
      >
        <FavoriteButton
          :id="collection.id"
          kind="collections"
          :title="collection.title"
        />
        <FollowButton
          :username="collection.author.username"
          :display-name="collection.author.displayName"
        />
      </div>
    </header>

    <component
      :is="isSeries ? 'ol' : 'ul'"
      v-if="collection.works.length"
      class="collection__grid"
      :aria-label="$t('collections.works')"
    >
      <li
        v-for="(work, index) in collection.works"
        :key="work.id"
        class="collection__item"
      >
        <p
          v-if="isSeries"
          class="collection__number"
        >
          {{ $t('collections.part', { n: index + 1 }) }}
        </p>
        <WorkCard
          :work="work"
          :to="linkFor(work.slug)"
          natural
        />
        <WorkPlayButton
          v-if="work.audio"
          class="collection__play"
          :work="work"
          :artist="collection.author.displayName"
          :path="linkFor(work.slug)"
        />
      </li>
    </component>
    <p
      v-else
      class="muted"
    >
      {{ $t('collections.empty') }}
    </p>
  </article>
</template>

<style lang="scss" scoped>
.collection {
  display: flex;
  flex-direction: column;
  gap: var(--space-5);

  &__notice {
    margin: 0;
    padding: var(--space-4);
  }

  &__head {
    display: flex;
    max-width: 720px;
    flex-direction: column;
    gap: var(--space-2);

    h1 {
      overflow-wrap: anywhere;
    }
  }

  &__kind {
    margin: 0;
    color: var(--accent-text);
    font-size: 0.875rem;
    font-weight: 600;
    letter-spacing: 0.06em;
    text-transform: uppercase;
  }

  &__description {
    max-width: 66ch;
    font-size: 1.0625rem;
    white-space: pre-line;
  }

  &__actions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-3);
    margin-top: var(--space-2);
  }

  &__grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(240px, 1fr));
    align-items: start;
    gap: var(--space-5);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  &__item {
    position: relative;
    display: flex;
    flex-direction: column;
    gap: var(--space-2);
  }

  &__number {
    margin: 0;
    color: var(--muted);
    font-size: 0.8125rem;
    font-weight: 600;
    letter-spacing: 0.04em;
    text-transform: uppercase;
  }

  &__play {
    position: absolute;
    right: var(--space-3);
    bottom: var(--space-3);
  }
}
</style>
