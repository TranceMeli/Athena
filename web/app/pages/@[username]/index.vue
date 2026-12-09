<script setup lang="ts">
import { absoluteUrl, excerpt, pickVariant, profilePath, type Profile } from '~/utils/profile'
import { collectionPath, highlightsOf, type CollectionSummary } from '~/utils/collections'
import { workPath, type WorkSummary } from '~/utils/works'

definePageMeta({ wide: true })

const route = useRoute()
const { t } = useI18n()
const config = useRuntimeConfig()
const auth = useAuth()

const username = computed(() => String(route.params.username ?? ''))

// Oeffentliche Seite: wird auf dem Server gerendert (HTML mit Inhalt fuer Suchmaschinen und Link-Vorschauen).
const { data, error } = await useApiFetch<Profile>(() => `/api/profiles/${encodeURIComponent(username.value)}`)

if (error.value || !data.value) {
  const status = error.value?.statusCode
  throw createError({
    statusCode: status && status !== 404 ? 503 : 404,
    statusMessage: status && status !== 404 ? 'Service unavailable' : 'Profile not found',
    fatal: true
  })
}

const profile = computed(() => data.value as Profile)

// Veroeffentlichte Werke (serverseitig geladen). Ein Fehler hier laesst das Profil trotzdem erscheinen.
const { data: worksData } = await useApiFetch<WorkSummary[]>(
  () => `/api/profiles/${encodeURIComponent(username.value)}/works`
)
const works = computed(() => worksData.value ?? [])
const highlights = computed(() => highlightsOf(works.value))

// Sammlungen und Serien (leere sind oeffentlich nicht sichtbar).
const { data: collectionsData } = await useApiFetch<CollectionSummary[]>(
  () => `/api/profiles/${encodeURIComponent(username.value)}/collections`
)
const seriesList = computed(() => (collectionsData.value ?? []).filter(c => c.kind === 'Series'))
const collectionList = computed(() => (collectionsData.value ?? []).filter(c => c.kind === 'Collection'))
const isOwner = computed(() => auth.user.value?.profile?.username === profile.value.username)

// Titel, Beschreibung und Vorschaubild fuer Suchergebnisse und das Teilen von Links.
const shareImage = computed(() => {
  const variant = pickVariant(profile.value.banner, ['l', 'm']) ?? pickVariant(profile.value.avatar, ['l', 'm'])
  return variant ? absoluteUrl(config.public.siteOrigin, variant.url) : undefined
})
const canonical = computed(() => absoluteUrl(config.public.siteOrigin, profilePath(profile.value.username)))
const description = computed(() =>
  excerpt(profile.value.bio) || t('profile.description', { name: profile.value.displayName })
)

useSeoMeta({
  title: () => `${profile.value.displayName} (@${profile.value.username}) – ${t('app.name')}`,
  description: () => description.value,
  ogTitle: () => profile.value.displayName,
  ogDescription: () => description.value,
  ogType: 'profile',
  ogUrl: () => canonical.value,
  ogImage: () => shareImage.value,
  twitterCard: () => (shareImage.value ? 'summary_large_image' : 'summary')
})
useHead({ link: [{ rel: 'canonical', href: () => canonical.value }] })
</script>

<template>
  <article class="profile">
    <div class="profile__banner">
      <ProfileImage
        v-if="profile.banner"
        :image="profile.banner"
        sizes="(min-width: 1120px) 1056px, 100vw"
        :prefer="['l', 'm']"
      />
    </div>

    <header class="profile__head">
      <div class="profile__avatar">
        <ProfileImage
          v-if="profile.avatar"
          :image="profile.avatar"
          sizes="128px"
        />
        <PersonIcon v-else />
      </div>

      <div class="profile__identity">
        <h1>{{ profile.displayName }}</h1>
        <p class="muted">
          @{{ profile.username }}
        </p>
      </div>

      <FollowButton
        :username="profile.username"
        :display-name="profile.displayName"
      />

      <ShareButton
        :path="profilePath(profile.username)"
        :title="profile.displayName"
      />

      <ClientOnly>
        <NuxtLink
          v-if="isOwner"
          class="btn btn--outline"
          to="/studio/profile"
        >
          {{ $t('profile.edit') }}
        </NuxtLink>
      </ClientOnly>
    </header>

    <ul
      v-if="profile.disciplines.length"
      class="chips"
      :aria-label="$t('profile.disciplines')"
    >
      <li
        v-for="discipline in profile.disciplines"
        :key="discipline.slug"
        class="chip"
      >
        {{ $t(discipline.nameKey) }}
      </li>
    </ul>

    <p
      v-if="profile.bio"
      class="profile__bio"
    >
      {{ profile.bio }}
    </p>

    <ul
      v-if="profile.links.length"
      class="profile__links"
      :aria-label="$t('profile.links')"
    >
      <li
        v-for="link in profile.links"
        :key="link.url"
      >
        <a
          :href="link.url"
          target="_blank"
          rel="noopener noreferrer nofollow ugc"
        >{{ link.label }}<span class="visually-hidden"> {{ $t('common.opensInNewTab') }}</span></a>
      </li>
    </ul>

    <section
      v-if="highlights.length"
      class="profile__section"
      aria-labelledby="highlights-title"
    >
      <h2 id="highlights-title">
        {{ $t('profile.highlights') }}
      </h2>
      <ul class="profile__highlights">
        <li
          v-for="work in highlights"
          :key="work.id"
          class="profile__highlight"
        >
          <WorkCard
            :work="work"
            :to="workPath(profile.username, work.slug)"
            natural
          />
          <WorkPlayButton
            v-if="work.audio"
            class="profile__play"
            :work="work"
            :artist="profile.displayName"
            :path="workPath(profile.username, work.slug)"
          />
        </li>
      </ul>
    </section>

    <section
      v-if="seriesList.length"
      class="profile__section"
      aria-labelledby="series-title"
    >
      <h2 id="series-title">
        {{ $t('profile.series') }}
      </h2>
      <ul class="profile__cards">
        <li
          v-for="series in seriesList"
          :key="series.id"
        >
          <CollectionCard
            :collection="series"
            :to="collectionPath(profile.username, series.slug)"
          />
        </li>
      </ul>
    </section>

    <section
      v-if="collectionList.length"
      class="profile__section"
      aria-labelledby="collections-title"
    >
      <h2 id="collections-title">
        {{ $t('profile.collections') }}
      </h2>
      <ul class="profile__cards">
        <li
          v-for="collection in collectionList"
          :key="collection.id"
        >
          <CollectionCard
            :collection="collection"
            :to="collectionPath(profile.username, collection.slug)"
          />
        </li>
      </ul>
    </section>

    <section
      class="profile__works"
      aria-labelledby="works-title"
    >
      <h2 id="works-title">
        {{ $t('profile.works') }}
      </h2>
      <ul
        v-if="works.length"
        class="profile__grid"
      >
        <li
          v-for="work in works"
          :key="work.id"
        >
          <WorkCard
            :work="work"
            :to="workPath(profile.username, work.slug)"
            natural
          />
          <WorkPlayButton
            v-if="work.audio"
            class="profile__play"
            :work="work"
            :artist="profile.displayName"
            :path="workPath(profile.username, work.slug)"
          />
        </li>
      </ul>
      <p
        v-else
        class="muted"
      >
        {{ $t('profile.noWorks') }}
      </p>
    </section>

    <ClientOnly>
      <InquiryForm
        v-if="!isOwner"
        :username="profile.username"
        :display-name="profile.displayName"
      />
    </ClientOnly>

    <CommentSection :username="profile.username" />
  </article>
</template>

<style lang="scss" scoped>
.profile {
  display: flex;
  flex-direction: column;
  gap: var(--space-4);

  &__banner {
    overflow: hidden;
    border: 1px solid var(--line);
    border-radius: var(--radius-l);
    background: linear-gradient(135deg, var(--surface2), var(--accent-line));
    aspect-ratio: 16 / 5;
    min-height: 120px;

    img {
      display: block;
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
  }

  &__head {
    display: flex;
    flex-wrap: wrap;
    align-items: flex-end;
    gap: var(--space-5);
    margin-top: -56px;
    padding-inline: var(--space-5);
  }

  &__avatar {
    display: flex;
    flex: none;
    align-items: center;
    justify-content: center;
    width: 128px;
    height: 128px;
    overflow: hidden;
    border: 4px solid var(--bg);
    border-radius: 50%;
    background: var(--surface2);

    img {
      display: block;
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
  }

  &__identity {
    flex: 1;
    min-width: 200px;
    padding-bottom: var(--space-2);
  }

  &__section {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
  }

  &__highlights,
  &__cards {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(280px, 1fr));
    align-items: start;
    gap: var(--space-5);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  &__highlight {
    position: relative;
  }

  &__grid {
    column-gap: var(--space-4);
    column-width: 240px;
    margin: 0;
    padding: 0;
    list-style: none;

    li {
      position: relative;
      display: block;
      margin: 0 0 var(--space-4);
      break-inside: avoid;
    }
  }

  &__play {
    position: absolute;
    right: var(--space-3);
    bottom: var(--space-3);
  }

  &__bio {
    max-width: 66ch;
    font-size: 1.0625rem;
    white-space: pre-line;
  }

  &__links {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2) var(--space-5);
    margin: 0;
    padding: 0;
    list-style: none;

    a {
      display: inline-flex;
      align-items: center;
      min-height: var(--tap-target);
    }
  }

  &__works {
    display: flex;
    flex-direction: column;
    gap: var(--space-3);
    margin-top: var(--space-5);
    padding-top: var(--space-5);
    border-top: 1px solid var(--line);
  }
}
</style>
