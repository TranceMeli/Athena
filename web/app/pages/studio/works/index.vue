<script setup lang="ts">
import { workStatus, type OwnerWorkListItem } from '~/utils/works'

definePageMeta({ middleware: 'auth' })

const { t } = useI18n()
const nuxtApp = useNuxtApp()
useHead({ title: () => `${t('studio.works.title')} – ${t('app.name')}` })

const loading = ref(true)
const loadError = ref(false)
const items = ref<OwnerWorkListItem[]>([])

onMounted(async () => {
  try {
    items.value = await nuxtApp.$api.get<OwnerWorkListItem[]>('/api/me/works')
  } catch {
    loadError.value = true
  } finally {
    loading.value = false
  }
})
</script>

<template>
  <div class="studio">
    <StudioNav />

    <header class="studio__head">
      <div>
        <h1>{{ $t('studio.works.title') }}</h1>
        <p class="muted">
          {{ $t('studio.works.intro') }}
        </p>
      </div>
      <NuxtLink
        class="btn btn--primary"
        to="/studio/works/new"
      >
        {{ $t('studio.works.new') }}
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
      {{ $t('studio.works.loadFailed') }}
    </AlertMessage>

    <p
      v-else-if="items.length === 0"
      class="muted"
    >
      {{ $t('studio.works.empty') }}
    </p>

    <ul
      v-else
      class="studio__grid"
    >
      <li
        v-for="item in items"
        :key="item.work.id"
      >
        <WorkCard
          :work="item.work"
          :to="`/studio/works/${item.work.id}`"
        >
          <span class="studio__status">
            <span :class="['badge', workStatus(item) === 'public' ? 'badge--ok' : 'badge--warn']">
              {{ $t(`studio.works.status.${workStatus(item)}`) }}
            </span>
            <span
              v-if="item.work.mediaKind === 'Audio'"
              class="badge badge--kind"
            >{{ $t('studio.works.kind.Audio') }}</span>
          </span>
        </WorkCard>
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
    grid-template-columns: repeat(auto-fill, minmax(240px, 1fr));
    gap: var(--space-4);
    margin: 0;
    padding: 0;
    list-style: none;
  }

  &__status {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2);
    padding: 0 var(--space-4) var(--space-4);
  }

  .badge--kind {
    background: var(--surface2);
    color: var(--text2);
  }
}
</style>
