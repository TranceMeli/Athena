<script setup lang="ts">
import { collectionPath, type DiscoverCollection } from '~/utils/collections'
import { workPath, type DiscoverPage, type DiscoverWork } from '~/utils/works'

/** Meine Favoriten und die Kuenstler, denen ich folge. Privat: nur im Browser und nur fuer den angemeldeten Nutzer. */
definePageMeta({ wide: true, middleware: 'auth' })

const { t } = useI18n()
const nuxtApp = useNuxtApp()
const social = useSocial()
useHead({ title: () => `${t('favorites.title')} – ${t('app.name')}` })

const loading = ref(true)
const loadError = ref(false)
const works = ref<DiscoverWork[]>([])
const collections = ref<DiscoverCollection[]>([])
const latest = ref<DiscoverWork[]>([])

function ordered<T extends { id: string }>(items: T[], ids: string[]): T[] {
  return [...items].sort((a, b) => ids.indexOf(a.id) - ids.indexOf(b.id))
}

onMounted(async () => {
  try {
    await social.load(true)
    const workIds = social.workIds.value.slice(0, 48)
    const collectionIds = social.collectionIds.value.slice(0, 48)
    const names = social.following.value.map(f => f.username).slice(0, 50)

    const [worksPage, collectionList, latestPage] = await Promise.all([
      workIds.length ? nuxtApp.$api.get<DiscoverPage>(`/api/works?limit=48&ids=${workIds.join(',')}`) : Promise.resolve(null),
      collectionIds.length ? nuxtApp.$api.get<DiscoverCollection[]>(`/api/collections?ids=${collectionIds.join(',')}`) : Promise.resolve([]),
      names.length ? nuxtApp.$api.get<DiscoverPage>(`/api/works?limit=12&authors=${names.map(encodeURIComponent).join(',')}`) : Promise.resolve(null)
    ])
    // Werke, die inzwischen nicht mehr oeffentlich sind, liefert die API nicht mehr: sie verschwinden still aus der Liste.
    works.value = ordered(worksPage?.items ?? [], workIds)
    collections.value = ordered(collectionList, collectionIds)
    latest.value = latestPage?.items ?? []
  } catch {
    loadError.value = true
  } finally {
    loading.value = false
  }
})
</script>

<template>
  <div class="favorites">
    <header class="favorites__head">
      <h1>{{ $t('favorites.title') }}</h1>
      <p class="muted">
        {{ $t('favorites.intro') }}
      </p>
    </header>

    <p
      v-if="loading"
      class="muted"
      role="status"
    >
      {{ $t('common.loading') }}
    </p>
    <AlertMessage
      v-else-if="loadError"
      variant="error"
    >
      {{ $t('favorites.loadFailed') }}
    </AlertMessage>

    <template v-else>
      <section
        class="favorites__section"
        aria-labelledby="fav-works"
      >
        <h2 id="fav-works">
          {{ $t('favorites.works') }}
        </h2>
        <ul
          v-if="works.length"
          class="favorites__grid"
        >
          <li
            v-for="work in works"
            :key="work.id"
          >
            <WorkCard
              :work="work"
              :to="workPath(work.author.username, work.slug)"
              natural
            />
          </li>
        </ul>
        <p
          v-else
          class="muted"
        >
          {{ $t('favorites.noWorks') }}
        </p>
      </section>

      <section
        class="favorites__section"
        aria-labelledby="fav-collections"
      >
        <h2 id="fav-collections">
          {{ $t('favorites.collections') }}
        </h2>
        <ul
          v-if="collections.length"
          class="favorites__grid"
        >
          <li
            v-for="collection in collections"
            :key="collection.id"
          >
            <CollectionCard
              :collection="collection"
              :to="collectionPath(collection.author.username, collection.slug)"
            />
          </li>
        </ul>
        <p
          v-else
          class="muted"
        >
          {{ $t('favorites.noCollections') }}
        </p>
      </section>

      <section
        class="favorites__section"
        aria-labelledby="fav-following"
      >
        <h2 id="fav-following">
          {{ $t('favorites.following') }}
        </h2>
        <ul
          v-if="social.following.value.length"
          class="favorites__artists"
        >
          <li
            v-for="artist in social.following.value"
            :key="artist.username"
            class="favorites__artist"
          >
            <NuxtLink :to="`/@${artist.username}`">
              {{ artist.displayName }}
            </NuxtLink>
            <FollowButton
              :username="artist.username"
              :display-name="artist.displayName"
            />
          </li>
        </ul>
        <p
          v-else
          class="muted"
        >
          {{ $t('favorites.noFollowing') }}
        </p>
      </section>

      <section
        v-if="social.following.value.length"
        class="favorites__section"
        aria-labelledby="fav-latest"
      >
        <h2 id="fav-latest">
          {{ $t('favorites.latest') }}
        </h2>
        <ul
          v-if="latest.length"
          class="favorites__grid"
        >
          <li
            v-for="work in latest"
            :key="work.id"
          >
            <WorkCard
              :work="work"
              :to="workPath(work.author.username, work.slug)"
              natural
            />
          </li>
        </ul>
        <p
          v-else
          class="muted"
        >
          {{ $t('favorites.noLatest') }}
        </p>
      </section>
    </template>
  </div>
</template>

<style lang="scss" scoped>
.favorites {
  display: flex;
  flex-direction: column;
  gap: var(--space-6);

  &__head {
    display: flex;
    max-width: 680px;
    flex-direction: column;
    gap: var(--space-2);
  }

  &__section {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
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

  &__artists {
    display: flex;
    flex-direction: column;
    gap: var(--space-2);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  &__artist {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: var(--space-3);
    padding: var(--space-3) var(--space-4);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);
    background: var(--surface);
    font-weight: 600;
  }
}
</style>
