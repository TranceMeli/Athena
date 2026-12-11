<script setup lang="ts">
import { pickVariant, srcSet, type ImageInfo } from '~/utils/profile'

/**
 * Responsive profile image: picks a suitable variant as src and provides all variants as srcset,
 * so that the browser loads the smallest sufficient image depending on display size and screen.
 * Without alt text the image counts as decorative or is described by the surrounding text (alt="").
 */
const props = defineProps<{
  image: ImageInfo
  /** Display size for the browser, e.g. "128px" or "100vw". */
  sizes: string
  /** Preferred variant for the src attribute (fallback without srcset). */
  prefer?: string[]
  /** Description for screen readers (work images). */
  alt?: string | null
}>()

const fallback = computed(() => pickVariant(props.image, props.prefer ?? ['m', 'l', 's']))
</script>

<template>
  <img
    :src="fallback?.url"
    :srcset="srcSet(image)"
    :sizes="sizes"
    :width="fallback?.width"
    :height="fallback?.height"
    :alt="alt ?? ''"
    decoding="async"
  >
</template>
