<script setup lang="ts">
const { t } = useI18n()
useHead({ title: () => `${t('legal.privacy')} – ${t('app.name')}` })
</script>

<template>
  <div class="legal">
    <h1>{{ $t('legal.privacy') }}</h1>
    <p class="muted">
      {{ $t('legal.placeholder') }}
    </p>
  </div>
</template>

<style lang="scss" scoped>
.legal {
  display: flex;
  max-width: 66ch;
  flex-direction: column;
  gap: var(--space-4);
}
</style>
