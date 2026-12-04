<script setup lang="ts">
import { parseApiError } from '~/utils/api'
import type { FavoriteKind } from '~/composables/useSocial'

/**
 * Favorit merken oder entfernen. Der Zustand ist privat (nur man selbst sieht seine Favoriten) und es gibt keine Zaehler.
 * Das Beschriftungs-Wort bleibt gleich, der Zustand steht in aria-pressed und im ausgefuellten Herz.
 */
const props = defineProps<{
  kind: FavoriteKind
  id: string
  title: string
}>()

const { t } = useI18n()
const route = useRoute()
const auth = useAuth()
const social = useSocial()

const busy = ref(false)
const error = ref<string | null>(null)
const active = computed(() => social.isFavorite(props.kind, props.id))

if (import.meta.client) {
  watch(() => [auth.ready.value, auth.user.value], () => {
    void social.load()
  }, { immediate: true })
}

async function onClick() {
  busy.value = true
  error.value = null
  try {
    await social.toggleFavorite(props.kind, props.id)
  } catch (e) {
    error.value = parseApiError(e).title ?? t('errors.generic')
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <ClientOnly>
    <div class="favorite">
      <button
        v-if="auth.user.value"
        type="button"
        class="btn btn--outline"
        :aria-pressed="active"
        :disabled="busy"
        @click="onClick"
      >
        <svg
          width="18"
          height="18"
          viewBox="0 0 24 24"
          :fill="active ? 'currentColor' : 'none'"
          stroke="currentColor"
          stroke-width="2"
          aria-hidden="true"
        ><path d="M12 21s-7-4.6-9.2-9A5.2 5.2 0 0 1 12 6.6 5.2 5.2 0 0 1 21.2 12C19 16.4 12 21 12 21z" /></svg>
        {{ $t('social.favorite') }}<span class="visually-hidden"> {{ title }}</span>
      </button>
      <NuxtLink
        v-else-if="auth.ready.value"
        class="btn btn--outline"
        :to="{ path: '/login', query: { redirect: route.fullPath } }"
      >
        {{ $t('social.signInToSave') }}
      </NuxtLink>
      <p
        v-if="error"
        class="favorite__error"
        role="alert"
      >
        {{ error }}
      </p>
    </div>
  </ClientOnly>
</template>

<style lang="scss" scoped>
.favorite {
  display: inline-flex;
  flex-direction: column;
  gap: var(--space-1);

  &__error {
    margin: 0;
    color: var(--danger-text);
    font-size: 0.875rem;
  }
}
</style>
