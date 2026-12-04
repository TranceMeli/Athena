<script setup lang="ts">
import { profilePath } from '~/utils/profile'
import { licenseUrl, type Work } from '~/utils/works'

/** Darstellung eines Werks (oeffentliche Werkseite und Freundes-Link): Betrachter links, Angaben rechts. */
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

    <nav
      class="work__crumbs muted"
      :aria-label="$t('works.breadcrumb')"
    >
      <NuxtLink :to="profilePath(work.author.username)">
        {{ work.author.displayName }}
      </NuxtLink>
      <span aria-hidden="true">/</span>
      <span aria-current="page">{{ work.title }}</span>
    </nav>

    <div class="work__layout">
      <ImageViewer
        class="work__viewer"
        :images="work.images"
      />

      <div class="work__info">
        <header class="work__head">
          <h1>{{ work.title }}</h1>
          <p class="muted">
            {{ $t('works.by') }}
            <NuxtLink :to="profilePath(work.author.username)">
              {{ work.author.displayName }}
            </NuxtLink>
          </p>
        </header>

        <p
          v-if="work.description"
          class="work__description"
        >
          {{ work.description }}
        </p>

        <dl class="work__facts card">
          <dt>{{ $t('works.discipline') }}</dt>
          <dd>{{ $t(work.discipline.nameKey) }}</dd>
          <template v-if="work.medium">
            <dt>{{ $t('works.medium') }}</dt>
            <dd>{{ work.medium }}</dd>
          </template>
          <template v-if="work.dimensions">
            <dt>{{ $t('works.dimensions') }}</dt>
            <dd>{{ work.dimensions }}</dd>
          </template>
          <template v-if="work.year">
            <dt>{{ $t('works.year') }}</dt>
            <dd>{{ work.year }}</dd>
          </template>
          <dt>{{ $t('works.license') }}</dt>
          <dd>
            <a
              v-if="licenseUrl(work.license)"
              :href="licenseUrl(work.license)!"
              target="_blank"
              rel="noopener noreferrer"
            >{{ $t(`works.licenses.${work.license}`) }}<span class="visually-hidden"> {{ $t('common.opensInNewTab') }}</span></a>
            <template v-else>
              {{ $t(`works.licenses.${work.license}`) }}
            </template>
          </dd>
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
      </div>
    </div>
  </article>
</template>

<style lang="scss" scoped>
.work {
  display: flex;
  flex-direction: column;
  gap: var(--space-4);

  &__notice {
    margin: 0;
    padding: var(--space-4);
  }

  &__crumbs {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-2);
    font-size: 0.875rem;
  }

  &__layout {
    display: flex;
    flex-wrap: wrap;
    align-items: flex-start;
    gap: var(--space-6);
  }

  &__viewer {
    flex: 999 1 600px;
    min-width: 0;
  }

  &__info {
    display: flex;
    flex: 1 1 320px;
    min-width: 0;
    flex-direction: column;
    gap: var(--space-5);
  }

  &__head {
    display: flex;
    flex-direction: column;
    gap: var(--space-1);

    h1 {
      overflow-wrap: anywhere;
    }
  }

  &__description {
    max-width: 66ch;
    font-size: 1.0625rem;
    white-space: pre-line;
  }

  &__facts {
    display: grid;
    grid-template-columns: auto 1fr;
    gap: var(--space-3) var(--space-5);
    margin: 0;
    padding: var(--space-5);

    dt {
      color: var(--muted);
      font-size: 0.8125rem;
      font-weight: 600;
      text-transform: uppercase;
      letter-spacing: 0.04em;
    }

    dd {
      margin: 0;
      overflow-wrap: anywhere;
    }
  }
}
</style>
