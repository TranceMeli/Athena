<script setup lang="ts">
const { t } = useI18n()

useHead({ title: () => `${t('app.name')} – ${t('app.tagline')}` })
</script>

<template>
  <div class="home">
    <p class="eyebrow">
      {{ $t('home.phase') }}
    </p>
    <h1>{{ $t('home.title') }}</h1>
    <p class="home__intro">
      {{ $t('home.intro') }}
    </p>
    <StatusCard />
  </div>
</template>

<style lang="scss" scoped>
.home {
  display: flex;
  flex-direction: column;
  gap: var(--space-5);

  &__intro {
    max-width: 66ch;
    font-size: 1.0625rem;
  }
}

.eyebrow {
  color: var(--muted);
  font-size: 0.8125rem;
  font-weight: 600;
  letter-spacing: 0.08em;
  text-transform: uppercase;
}
</style>
