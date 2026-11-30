<script setup lang="ts">
interface ReadyResponse {
  status: string
  database: string
  version: string
}

// Durchstich: Nuxt (SSR) -> API -> Datenbank. 503 liefert trotzdem den Statuskoerper.
const { data, error, status } = await useApiFetch<ReadyResponse>('/api/health/ready', {
  key: 'health-ready',
  ignoreResponseError: true
})

const apiDown = computed(() => Boolean(error.value) || (status.value === 'error'))
const databaseOk = computed(() => data.value?.database === 'ok')
</script>

<template>
  <section
    class="card status"
    aria-labelledby="status-title"
  >
    <h2
      id="status-title"
      class="status__title"
    >
      {{ $t('status.title') }}
    </h2>

    <p
      v-if="status === 'pending'"
      class="muted"
    >
      {{ $t('status.loading') }}
    </p>

    <p
      v-else-if="apiDown || !data"
      data-testid="status-api-down"
    >
      <span class="badge badge--warn">{{ $t('status.unreachable') }}</span>
      {{ $t('status.apiDown') }}
    </p>

    <dl
      v-else
      class="status__list"
    >
      <dt>{{ $t('status.api') }}</dt>
      <dd>
        <span class="badge badge--ok">{{ $t('status.ok') }}</span>
      </dd>
      <dt>{{ $t('status.database') }}</dt>
      <dd data-testid="status-database">
        <span :class="['badge', databaseOk ? 'badge--ok' : 'badge--warn']">
          {{ databaseOk ? $t('status.ok') : $t('status.unreachable') }}
        </span>
      </dd>
      <dt>{{ $t('status.version') }}</dt>
      <dd>{{ data.version }}</dd>
    </dl>
  </section>
</template>

<style lang="scss" scoped>
.status {
  max-width: 480px;
  padding: var(--space-5);

  &__title {
    margin-bottom: var(--space-4);
    font-size: 1.25rem;
  }

  &__list {
    display: grid;
    grid-template-columns: max-content 1fr;
    gap: var(--space-2) var(--space-5);
    margin: 0;

    dt {
      color: var(--muted);
    }

    dd {
      margin: 0;
      color: var(--text);
    }
  }
}
</style>
