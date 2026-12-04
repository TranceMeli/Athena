<script setup lang="ts">
import type { NuxtError } from '#app'

const props = defineProps<{ error: NuxtError }>()

const { t } = useI18n()
const isNotFound = computed(() => props.error.statusCode === 404)

useHead({
  title: () => `${isNotFound.value ? t('errorPage.notFoundTitle') : t('errorPage.genericTitle')} – ${t('app.name')}`
})

// Die Fehlerseite ersetzt app.vue: die Markierung fuer "Seite ist bereit" setzen wir hier ebenfalls.
onMounted(() => {
  document.documentElement.dataset.hydrated = 'true'
})

function goHome() {
  clearError({ redirect: '/' })
}
</script>

<template>
  <NuxtLayout>
    <div class="error-page">
      <p class="eyebrow">
        {{ error.statusCode }}
      </p>
      <h1>{{ isNotFound ? $t('errorPage.notFoundTitle') : $t('errorPage.genericTitle') }}</h1>
      <p class="muted">
        {{ isNotFound ? $t('errorPage.notFoundText') : $t('errorPage.genericText') }}
      </p>
      <div>
        <button
          type="button"
          class="btn btn--primary"
          @click="goHome"
        >
          {{ $t('errorPage.home') }}
        </button>
      </div>
    </div>
  </NuxtLayout>
</template>

<style lang="scss" scoped>
.error-page {
  display: flex;
  max-width: 560px;
  flex-direction: column;
  gap: var(--space-4);
  margin-inline: auto;
  padding-block: var(--space-6);
}

.eyebrow {
  color: var(--muted);
  font-size: 0.8125rem;
  font-weight: 600;
  letter-spacing: 0.08em;
  text-transform: uppercase;
}
</style>
