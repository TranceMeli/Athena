<script setup lang="ts">
import { profilePath } from '~/utils/profile'
import type { Work } from '~/utils/works'

/** Darstellung eines Werks (oeffentliche Werkseite und Freundes-Link). */
defineProps<{
  work: Work
  /** Ansicht ueber einen Freundes-Link: Hinweis anzeigen. */
  shared?: boolean
}>()
</script>

<template>
  <article class="work">
    <p
      v-if="shared"
      class="work__notice card"
      role="note"
    >
      {{ $t('works.sharedNotice', { name: work.author.displayName }) }}
    </p>

    <header class="work__head">
      <h1>{{ work.title }}</h1>
      <p class="muted">
        {{ $t('works.by') }}
        <NuxtLink :to="profilePath(work.author.username)">
          {{ work.author.displayName }}
        </NuxtLink>
      </p>
    </header>

    <ul
      v-if="work.images.length"
      class="work__gallery"
      :aria-label="$t('works.images')"
    >
      <li
        v-for="image in work.images"
        :key="image.id"
      >
        <ProfileImage
          :image="image.image"
          sizes="(min-width: 1120px) 1056px, 100vw"
          :prefer="['l', 'm']"
          :alt="image.altText"
        />
      </li>
    </ul>

    <p
      v-if="work.description"
      class="work__description"
    >
      {{ work.description }}
    </p>

    <dl class="work__facts">
      <div>
        <dt>{{ $t('works.discipline') }}</dt>
        <dd>{{ $t(work.discipline.nameKey) }}</dd>
      </div>
      <div v-if="work.year">
        <dt>{{ $t('works.year') }}</dt>
        <dd>{{ work.year }}</dd>
      </div>
      <div v-if="work.medium">
        <dt>{{ $t('works.medium') }}</dt>
        <dd>{{ work.medium }}</dd>
      </div>
    </dl>

    <ul
      v-if="work.tags.length"
      class="chips"
      :aria-label="$t('works.tags')"
    >
      <li
        v-for="tag in work.tags"
        :key="tag"
        class="chip"
      >
        {{ tag }}
      </li>
    </ul>
  </article>
</template>

<style lang="scss" scoped>
.work {
  display: flex;
  max-width: 1056px;
  flex-direction: column;
  gap: var(--space-5);
  margin-inline: auto;

  &__notice {
    margin: 0;
    padding: var(--space-4);
  }

  &__head {
    display: flex;
    flex-direction: column;
    gap: var(--space-1);

    h1 {
      overflow-wrap: anywhere;
    }
  }

  &__gallery {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    margin: 0;
    padding: 0;
    list-style: none;

    img {
      display: block;
      width: 100%;
      height: auto;
      border: 1px solid var(--line);
      border-radius: var(--radius-m);
      background: var(--surface2);
    }
  }

  &__description {
    max-width: 66ch;
    font-size: 1.0625rem;
    white-space: pre-line;
  }

  &__facts {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-4) var(--space-6);
    margin: 0;

    div {
      display: flex;
      flex-direction: column;
      gap: var(--space-1);
    }

    dt {
      color: var(--muted);
      font-size: 0.8125rem;
      font-weight: 600;
      text-transform: uppercase;
      letter-spacing: 0.04em;
    }

    dd {
      margin: 0;
    }
  }
}
</style>
