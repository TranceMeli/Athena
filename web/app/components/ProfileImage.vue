<script setup lang="ts">
import { pickVariant, srcSet, type ImageInfo } from '~/utils/profile'

/**
 * Responsives Profilbild: waehlt eine passende Variante als src und liefert alle Varianten als srcset,
 * damit der Browser je nach Anzeigegroesse und Bildschirm das kleinste ausreichende Bild laedt.
 * Ohne alt-Text gilt das Bild als dekorativ oder wird vom umgebenden Text beschrieben (alt="").
 */
const props = defineProps<{
  image: ImageInfo
  /** Anzeigegroesse fuer den Browser, z. B. "128px" oder "100vw". */
  sizes: string
  /** Bevorzugte Variante fuer das src-Attribut (Fallback ohne srcset). */
  prefer?: string[]
  /** Beschreibung fuer Screenreader (Werkbilder). */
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
