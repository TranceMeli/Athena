<script setup lang="ts">
import { collectionPath, type OwnerCollectionListItem } from '~/utils/collections'
import { workStatus } from '~/utils/works'

definePageMeta({ middleware: 'auth' })

const { t } = useI18n()
const nuxtApp = useNuxtApp()
const auth = useAuth()
useHead({ title: () => `${t('studio.collections.title')} – ${t('app.name')}` })

const loading = ref(true)
const loadError = ref(false)
const items = ref<OwnerCollectionListItem[]>([])

onMounted(async () => {
  try {
    items.value = await nuxtApp.$api.get<OwnerCollectionListItem[]>('/api/me/collections')
  } catch {
    loadError.value = true
  } finally {
    loading.value = false
  }
})

const username = computed(() => auth.user.value?.profile?.username ?? '')
</script>

<template>
  <div class="studio">
    <StudioNav />

    <header class="studio__head">
      <div>
        <h1>{{ $t('studio.collections.title') }}</h1>
        <p class="muted">
          {{ $t('studio.collections.intro') }}
        </p>
      </div>
      <NuxtLink
        class="btn btn--primary"
        to="/studio/collections/new"
      >
        {{ $t('studio.collections.new') }}
      </NuxtLink>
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
      {{ $t('studio.collections.loadFailed') }}
    </AlertMessage>
    <p
      v-else-if="items.length === 0"
      class="muted"
    >
      {{ $t('studio.collections.empty') }}
    </p>

    <ul
      v-else
      class="studio__grid"
    >
      <li
        v-for="item in items"
        :key="item.collection.id"
        class="studio__item"
      >
        <CollectionCard
          :collection="item.collection"
          :to="`/studio/collections/${item.collection.id}`"
        />
        <p class="studio__status">
          <span :class="['badge', workStatus(item) === 'public' ? 'badge--ok' : 'badge--warn']">
            {{ $t(`studio.works.status.${workStatus(item)}`) }}
          </span>
          <NuxtLink
            v-if="item.isLive"
            :to="collectionPath(username, item.collection.slug)"
          >
            {{ $t('studio.collections.view') }}<span class="visually-hidden"> {{ item.collection.title }}</span>
          </NuxtLink>
        </p>
      </li>
    </ul>
  </div>
</template>

<style lang="scss" scoped>
.studio {
  display: flex;
  max-width: 1056px;
  flex-direction: column;
  gap: var(--space-5);
  margin-inline: auto;

  &__head {
    display: flex;
    flex-wrap: wrap;
    align-items: flex-start;
    justify-content: space-between;
    gap: var(--space-4);
  }

  &__grid {
    display: grid;
    grid-template-columns: repeat(auto-fill, minmax(260px, 1fr));
    gap: var(--space-4);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  &__item {
    display: flex;
    flex-direction: column;
    gap: var(--space-2);
  }

  &__status {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-3);
    margin: 0;
  }
}
</style>
