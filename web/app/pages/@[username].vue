<script setup lang="ts">
import { absoluteUrl, excerpt, pickVariant, profilePath, type Profile } from '~/utils/profile'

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
const isOwner = computed(() => auth.user.value?.profile?.username === profile.value.username)

const initials = computed(() =>
  profile.value.displayName
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map(part => part.charAt(0).toUpperCase())
    .join('')
)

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
        <span
          v-else
          class="profile__initials"
          aria-hidden="true"
        >{{ initials }}</span>
      </div>

      <div class="profile__identity">
        <h1>{{ profile.displayName }}</h1>
        <p class="muted">
          @{{ profile.username }}
        </p>
      </div>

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
      class="profile__works"
      aria-labelledby="works-title"
    >
      <h2 id="works-title">
        {{ $t('profile.works') }}
      </h2>
      <p class="muted">
        {{ $t('profile.noWorks') }}
      </p>
    </section>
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
    background: var(--surface2);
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

  &__initials {
    color: var(--text);
    font-family: var(--font-head);
    font-size: 2.5rem;
    font-weight: 600;
  }

  &__identity {
    flex: 1;
    min-width: 200px;
    padding-bottom: var(--space-2);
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
