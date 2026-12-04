<script setup lang="ts">
import type { DisciplineInfo } from '~/utils/profile'
import {
  discoverApiQuery,
  filtersFromQuery,
  filtersToQuery,
  workPath,
  type DiscoverFilters,
  type DiscoverPage,
  type DiscoverWork
} from '~/utils/works'

const { t } = useI18n()
const route = useRoute()
const router = useRouter()
const nuxtApp = useNuxtApp()

useHead({ title: () => `${t('discover.title')} – ${t('app.name')}` })
useSeoMeta({
  description: () => t('discover.intro'),
  ogTitle: () => t('app.name'),
  ogDescription: () => t('discover.intro')
})

// Die Filter stehen in der Adresse: Ergebnisse lassen sich teilen, "Zurueck" funktioniert, und die erste Seite kommt vom Server.
const filters = computed<DiscoverFilters>(() => filtersFromQuery(route.query))

const { data: disciplines } = await useApiFetch<DisciplineInfo[]>('/api/disciplines')
const { data, error } = await useApiFetch<DiscoverPage>(() => `/api/works?${discoverApiQuery(filters.value)}`)

const items = ref<DiscoverWork[]>(data.value?.items ?? [])
const hasMore = ref(data.value?.hasMore ?? false)
watch(data, (page) => {
  items.value = page?.items ?? []
  hasMore.value = page?.hasMore ?? false
})

const loadingMore = ref(false)
const moreError = ref(false)

async function loadMore() {
  loadingMore.value = true
  moreError.value = false
  try {
    const page = await nuxtApp.$api.get<DiscoverPage>(`/api/works?${discoverApiQuery(filters.value, items.value.length)}`)
    const known = new Set(items.value.map(i => i.id))
    items.value = [...items.value, ...page.items.filter(i => !known.has(i.id))]
    hasMore.value = page.hasMore
  } catch {
    moreError.value = true
  } finally {
    loadingMore.value = false
  }
}

// ---------- Filter ----------

const searchDraft = ref(filters.value.q)
watch(() => filters.value.q, (value) => {
  searchDraft.value = value
})

const currentYear = new Date().getFullYear()
const years = Array.from({ length: 30 }, (_, i) => String(currentYear - i))
const hasFilters = computed(() => Object.keys(filtersToQuery(filters.value)).length > 0)

async function apply(patch: Partial<DiscoverFilters>) {
  await router.push({ path: '/', query: filtersToQuery({ ...filters.value, ...patch }) })
}

async function onSubmit() {
  await apply({ q: searchDraft.value.trim() })
}

const statusText = computed(() => (items.value.length ? t('discover.count', items.value.length) : ''))
</script>

<template>
  <div class="discover">
    <header class="discover__head">
      <h1>{{ $t('discover.title') }}</h1>
      <p class="discover__intro muted">
        {{ $t('discover.intro') }}
      </p>
    </header>

    <form
      class="discover__filters"
      method="get"
      action="/"
      role="search"
      :aria-label="$t('discover.filters')"
      @submit.prevent="onSubmit"
    >
      <input
        v-if="filters.discipline"
        type="hidden"
        name="discipline"
        :value="filters.discipline"
      >

      <div
        class="discover__chips"
        role="group"
        :aria-label="$t('discover.byMedium')"
      >
        <button
          type="button"
          class="filter-chip"
          :aria-pressed="!filters.discipline"
          @click="apply({ discipline: '' })"
        >
          {{ $t('discover.all') }}
        </button>
        <button
          v-for="discipline in disciplines ?? []"
          :key="discipline.slug"
          type="button"
          class="filter-chip"
          :aria-pressed="filters.discipline === discipline.slug"
          @click="apply({ discipline: discipline.slug })"
        >
          {{ $t(discipline.nameKey) }}
        </button>
      </div>

      <div class="discover__row">
        <div class="field discover__search">
          <label for="discover-q">{{ $t('discover.search') }}</label>
          <input
            id="discover-q"
            v-model="searchDraft"
            class="input"
            type="search"
            name="q"
            maxlength="100"
            autocomplete="off"
            :placeholder="$t('discover.searchPlaceholder')"
          >
        </div>
        <div class="field">
          <label for="discover-year">{{ $t('discover.year') }}</label>
          <select
            id="discover-year"
            class="input"
            name="year"
            :value="filters.year"
            @change="apply({ year: ($event.target as HTMLSelectElement).value })"
          >
            <option value="">
              {{ $t('discover.anyYear') }}
            </option>
            <option
              v-for="year in years"
              :key="year"
              :value="year"
            >
              {{ year }}
            </option>
          </select>
        </div>
        <div class="field">
          <label for="discover-sort">{{ $t('discover.sort') }}</label>
          <select
            id="discover-sort"
            class="input"
            name="sort"
            :value="filters.sort"
            @change="apply({ sort: ($event.target as HTMLSelectElement).value === 'oldest' ? 'oldest' : 'newest' })"
          >
            <option value="newest">
              {{ $t('discover.newest') }}
            </option>
            <option value="oldest">
              {{ $t('discover.oldest') }}
            </option>
          </select>
        </div>
        <button
          type="submit"
          class="btn btn--primary"
        >
          {{ $t('discover.searchButton') }}
        </button>
        <button
          v-if="hasFilters"
          type="button"
          class="btn btn--outline"
          @click="router.push({ path: '/' })"
        >
          {{ $t('discover.reset') }}
        </button>
      </div>
    </form>

    <AlertMessage
      v-if="error"
      variant="error"
    >
      {{ $t('discover.loadFailed') }}
    </AlertMessage>

    <p
      class="visually-hidden"
      role="status"
    >
      {{ statusText }}
    </p>

    <ul
      v-if="items.length"
      class="discover__grid"
      :aria-label="$t('discover.results')"
    >
      <li
        v-for="work in items"
        :key="work.id"
      >
        <WorkCard
          :work="work"
          :to="workPath(work.author.username, work.slug)"
          natural
        />
        <WorkPlayButton
          v-if="work.audio"
          class="discover__play"
          :work="work"
          :artist="work.author.displayName"
          :path="workPath(work.author.username, work.slug)"
        />
      </li>
    </ul>
    <p
      v-else-if="!error"
      class="muted"
    >
      {{ hasFilters ? $t('discover.noMatch') : $t('discover.empty') }}
    </p>

    <div
      v-if="hasMore"
      class="discover__more"
    >
      <button
        type="button"
        class="btn btn--outline"
        :disabled="loadingMore"
        @click="loadMore"
      >
        {{ loadingMore ? $t('common.loading') : $t('discover.showMore') }}
      </button>
      <AlertMessage
        v-if="moreError"
        variant="error"
      >
        {{ $t('discover.loadFailed') }}
      </AlertMessage>
    </div>
  </div>
</template>

<style lang="scss" scoped>
.discover {
  display: flex;
  flex-direction: column;
  gap: var(--space-5);

  &__head {
    display: flex;
    max-width: 680px;
    flex-direction: column;
    gap: var(--space-2);
  }

  &__intro {
    font-size: 1.125rem;
  }

  &__filters {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
  }

  &__chips {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2);
  }

  &__row {
    display: flex;
    flex-wrap: wrap;
    align-items: flex-end;
    gap: var(--space-4);
  }

  &__search {
    flex: 1 1 260px;
    max-width: 420px;
  }

  &__grid {
    column-gap: var(--space-5);
    column-width: 260px;
    margin: 0;
    padding: 0;
    list-style: none;

    li {
      position: relative;
      display: block;
      margin: 0 0 var(--space-5);
      break-inside: avoid;
    }
  }

  // Der Vorschau-Knopf liegt ueber der Kachel (nicht darin), unten rechts neben den Angaben.
  &__play {
    position: absolute;
    right: var(--space-3);
    bottom: var(--space-3);
  }

  &__more {
    display: flex;
    flex-direction: column;
    align-items: center;
    gap: var(--space-3);
  }
}

.filter-chip {
  min-height: var(--tap-target);
  padding-inline: var(--space-5);
  border: 1px solid var(--accent-line);
  border-radius: 999px;
  background: transparent;
  color: var(--accent-text);
  font: inherit;
  font-weight: 500;
  cursor: pointer;

  &:hover {
    background: var(--surface2);
  }

  &[aria-pressed='true'] {
    border-color: var(--accent-text);
    background: var(--chip-selected);
    color: var(--text);
    font-weight: 600;
  }

  &:focus-visible {
    outline: 2px solid var(--accent-text);
    outline-offset: 2px;
  }
}
</style>
