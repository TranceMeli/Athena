<script setup lang="ts">
import { absoluteUrl, excerpt, pickVariant } from '~/utils/profile'
import { collectionPath, type CollectionData } from '~/utils/collections'

definePageMeta({ wide: true })

const route = useRoute()
const { t } = useI18n()
const config = useRuntimeConfig()

const username = computed(() => String(route.params.username ?? ''))
const slug = computed(() => String(route.params.slug ?? ''))

// Oeffentliche Seite: serverseitig gerendert. Entwuerfe und private Sammlungen liefern 404.
const { data, error } = await useApiFetch<CollectionData>(
  () => `/api/profiles/${encodeURIComponent(username.value)}/collections/${encodeURIComponent(slug.value)}`
)

if (error.value || !data.value) {
  const status = error.value?.statusCode
  throw createError({
    statusCode: status && status !== 404 ? 503 : 404,
    statusMessage: status && status !== 404 ? 'Service unavailable' : 'Collection not found',
    fatal: true
  })
}

const collection = computed(() => data.value as CollectionData)
const canonical = computed(() => absoluteUrl(config.public.siteOrigin, collectionPath(collection.value.author.username, collection.value.slug)))
const description = computed(() =>
  excerpt(collection.value.description) || t('collections.description', { title: collection.value.title, name: collection.value.author.displayName })
)
const shareImage = computed(() => {
  const variant = pickVariant(collection.value.works.find(w => w.cover)?.cover?.image, ['l', 'm'])
  return variant ? absoluteUrl(config.public.siteOrigin, variant.url) : undefined
})

useSeoMeta({
  title: () => `${collection.value.title} – ${collection.value.author.displayName} – ${t('app.name')}`,
  description: () => description.value,
  ogTitle: () => collection.value.title,
  ogDescription: () => description.value,
  ogType: 'website',
  ogUrl: () => canonical.value,
  ogImage: () => shareImage.value,
  twitterCard: () => (shareImage.value ? 'summary_large_image' : 'summary')
})
useHead({ link: [{ rel: 'canonical', href: () => canonical.value }] })
</script>

<template>
  <CollectionView :collection="collection" />
</template>
