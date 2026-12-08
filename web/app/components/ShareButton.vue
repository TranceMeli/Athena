<script setup lang="ts">
import { absoluteUrl } from '~/utils/conversations'

/**
 * Teilen: kopiert den oeffentlichen Link, auf Geraeten mit Teilen-Menue (Handy) oeffnet es dieses.
 * Nur fuer oeffentliche Seiten gedacht; ein Freundes-Link wird im Studio erzeugt, nicht hier.
 */
const props = defineProps<{
  path: string
  title: string
}>()

const { t } = useI18n()
const status = ref<'idle' | 'copied' | 'failed'>('idle')
const url = computed(() => (import.meta.client ? absoluteUrl(props.path, window.location.origin) : props.path))

async function share() {
  status.value = 'idle'
  try {
    if (typeof navigator.share === 'function' && window.matchMedia('(pointer: coarse)').matches) {
      await navigator.share({ title: props.title, url: url.value })
      return
    }
    await navigator.clipboard.writeText(url.value)
    status.value = 'copied'
  } catch (e) {
    if ((e as DOMException)?.name !== 'AbortError') {
      status.value = 'failed'
    }
  }
}
</script>

<template>
  <ClientOnly>
    <div class="share">
      <button
        class="btn btn--outline"
        type="button"
        @click="share"
      >
        {{ $t('share.button') }}<span class="visually-hidden"> {{ title }}</span>
      </button>
      <p
        class="share__status"
        role="status"
      >
        <template v-if="status === 'copied'">
          {{ t('share.copied') }}
        </template>
        <template v-else-if="status === 'failed'">
          {{ t('share.failed') }}
        </template>
      </p>
    </div>
  </ClientOnly>
</template>

<style lang="scss" scoped>
.share {
  display: inline-flex;
  flex-direction: column;
  gap: var(--space-1);

  &__status {
    margin: 0;
    font-size: 0.875rem;
    min-height: 1.25rem;
  }
}
</style>
