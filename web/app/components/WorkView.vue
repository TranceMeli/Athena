<script setup lang="ts">
import { collectionPath } from '~/utils/collections'
import { profilePath } from '~/utils/profile'
import { trackFromWork } from '~/utils/player'
import { creditParts, formatDuration, licenseUrl, workPath, type Work } from '~/utils/works'

/** Darstellung eines Werks (oeffentliche Werkseite und Freundes-Link): Betrachter links, Angaben rechts. */
const props = defineProps<{
  work: Work
  /** Ansicht ueber einen Freundes-Link: Hinweis anzeigen. */
  shared?: boolean
  /** Zurueck zur Sammlung, ueber deren Freundes-Link das Werk geoeffnet wurde. */
  backTo?: { to: string, label: string }
}>()

const route = useRoute()
const auth = useAuth()
const isOwner = computed(() => auth.user.value?.profile?.username?.toLowerCase() === props.work.author.username.toLowerCase())

// Audio-Werke bekommen einen Player. Der Pfad (auch eines Freundes-Links) dient dem Mini-Player zum Zurueckfinden.
const track = computed(() => (props.work.audio ? trackFromWork(props.work, props.work.audio, route.path) : null))
const showViewer = computed(() => props.work.images.length > 0 || props.work.mediaKind !== 'Audio')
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
      <NuxtLink :to="backTo?.to ?? profilePath(work.author.username)">
        {{ backTo?.label ?? work.author.displayName }}
      </NuxtLink>
      <span aria-hidden="true">/</span>
      <span aria-current="page">{{ work.title }}</span>
    </nav>

    <div class="work__layout">
      <ImageViewer
        v-if="showViewer"
        class="work__viewer"
        :images="work.images"
        :zoomable="work.mediaKind !== 'Audio'"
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
          <template v-if="work.genre">
            <dt>{{ $t('works.genre') }}</dt>
            <dd>{{ work.genre }}</dd>
          </template>
          <template v-if="work.audio">
            <dt>{{ $t('works.duration') }}</dt>
            <dd>{{ formatDuration(work.audio.durationSeconds) }}</dd>
          </template>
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

        <div
          v-if="!shared"
          class="work__actions"
        >
          <FavoriteButton
            :id="work.id"
            kind="works"
            :title="work.title"
          />
          <ShareButton
            :path="workPath(work.author.username, work.slug)"
            :title="work.title"
          />
        </div>
      </div>
    </div>

    <nav
      v-if="work.series"
      class="work__series card"
      :aria-label="$t('works.series.label')"
    >
      <p class="work__series-title">
        {{ $t('works.series.part') }}
        <NuxtLink :to="collectionPath(work.author.username, work.series.slug)">
          {{ work.series.title }}
        </NuxtLink>
        <span class="muted"> · {{ $t('works.series.position', { n: work.series.position, total: work.series.total }) }}</span>
      </p>
      <div class="work__series-links">
        <NuxtLink
          v-if="work.series.previous"
          class="work__series-link"
          :to="workPath(work.author.username, work.series.previous.slug)"
        >
          <span class="muted">{{ $t('works.series.previous') }}</span>
          <strong>{{ work.series.previous.title }}</strong>
        </NuxtLink>
        <NuxtLink
          v-if="work.series.next"
          class="work__series-link work__series-link--next"
          :to="workPath(work.author.username, work.series.next.slug)"
        >
          <span class="muted">{{ $t('works.series.next') }}</span>
          <strong>{{ work.series.next.title }}</strong>
        </NuxtLink>
      </div>
    </nav>

    <section
      v-if="track"
      class="work__listen"
      aria-labelledby="work-listen"
    >
      <div class="work__listen-head">
        <h2 id="work-listen">
          {{ $t('works.listen') }}
        </h2>
        <a
          v-if="work.transcript"
          href="#transcript"
        >{{ $t('works.readTranscript') }}</a>
      </div>
      <AudioPlayer :track="track" />
    </section>

    <div
      v-if="work.transcript || work.credits.length"
      class="work__text"
    >
      <section
        v-if="work.transcript"
        id="transcript"
        class="work__section"
        aria-labelledby="work-transcript"
      >
        <h2 id="work-transcript">
          {{ $t('works.transcript') }}
        </h2>
        <p class="work__transcript">
          {{ work.transcript }}
        </p>
      </section>

      <section
        v-if="work.credits.length"
        class="work__section"
        aria-labelledby="work-credits"
      >
        <h2 id="work-credits">
          {{ $t('works.credits') }}
        </h2>
        <ul class="work__credits">
          <li
            v-for="line in work.credits"
            :key="line"
          >
            <strong v-if="creditParts(line).role">{{ creditParts(line).role }}: </strong>{{ creditParts(line).name }}
          </li>
        </ul>
      </section>
    </div>

    <template v-if="!shared">
      <ClientOnly>
        <InquiryForm
          v-if="!isOwner"
          :username="work.author.username"
          :display-name="work.author.displayName"
          :work-slug="work.slug"
          :work-title="work.title"
        />
      </ClientOnly>
      <CommentSection
        :username="work.author.username"
        :slug="work.slug"
      />
    </template>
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

  &__actions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-3);
  }

  &__series {
    display: flex;
    flex-direction: column;
    gap: var(--space-3);
    padding: var(--space-4) var(--space-5);
  }

  &__series-title {
    margin: 0;
    font-weight: 600;
  }

  &__series-links {
    display: grid;
    grid-template-columns: repeat(auto-fit, minmax(240px, 1fr));
    gap: var(--space-3);
  }

  &__series-link {
    display: flex;
    flex-direction: column;
    gap: var(--space-1);
    padding: var(--space-3) var(--space-4);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);
    background: var(--surface);
    color: var(--text);
    text-decoration: none;

    &:hover {
      border-color: var(--accent-text);
    }

    &--next {
      text-align: right;
    }
  }

  &__listen {
    display: flex;
    flex-direction: column;
    gap: var(--space-3);
  }

  &__listen-head {
    display: flex;
    flex-wrap: wrap;
    align-items: baseline;
    justify-content: space-between;
    gap: var(--space-3);

    h2 {
      font-size: 1.25rem;
    }
  }

  &__text {
    display: flex;
    flex-wrap: wrap;
    align-items: flex-start;
    gap: var(--space-6);
  }

  &__section {
    display: flex;
    flex: 1 1 320px;
    min-width: 0;
    flex-direction: column;
    gap: var(--space-3);
  }

  &__transcript {
    max-width: 66ch;
    margin: 0;
    white-space: pre-line;
  }

  &__credits {
    display: flex;
    flex-direction: column;
    gap: var(--space-2);
    margin: 0;
    padding: 0;
    list-style: none;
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
