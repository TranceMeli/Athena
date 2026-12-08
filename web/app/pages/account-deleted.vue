<script setup lang="ts">
const { t } = useI18n()
useHead({ title: () => `${t('account.deleted.title')} – ${t('app.name')}`, meta: [{ name: 'robots', content: 'noindex' }] })
</script>

<template>
  <div class="gone">
    <h1>{{ $t('account.deleted.title') }}</h1>
    <p>{{ $t('account.deleted.text') }}</p>
    <p>
      <NuxtLink
        class="btn btn--primary"
        to="/"
      >
        {{ $t('errorPage.home') }}
      </NuxtLink>
    </p>
  </div>
</template>

<style lang="scss" scoped>
.gone {
  display: flex;
  max-width: 66ch;
  flex-direction: column;
  gap: var(--space-4);
  margin-inline: auto;
}
</style>
