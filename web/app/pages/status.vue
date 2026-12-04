<script setup lang="ts">
const { t } = useI18n()

useHead({ title: () => `${t('status.title')} – ${t('app.name')}` })
</script>

<template>
  <div class="status-page">
    <h1>{{ $t('status.title') }}</h1>
    <StatusCard />
  </div>
</template>

<style lang="scss" scoped>
.status-page {
  display: flex;
  flex-direction: column;
  gap: var(--space-5);
}
</style>
