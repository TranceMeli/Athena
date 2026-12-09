<script setup lang="ts">
import { absoluteUrl, excerpt, pickVariant } from '~/utils/profile'
import { workPath, type Work } from '~/utils/works'

definePageMeta({ wide: true })

const route = useRoute()
const { t } = useI18n()
const config = useRuntimeConfig()

const username = computed(() => String(route.params.username ?? ''))
const slug = computed(() => String(route.params.slug ?? ''))

// Oeffentliche Seite: serverseitig gerendert. Entwuerfe und private Werke liefern 404.
const { data, error } = await useApiFetch<Work>(
  () => `/api/profiles/${encodeURIComponent(username.value)}/works/${encodeURIComponent(slug.value)}`
)

if (error.value || !data.value) {
  const status = error.value?.statusCode
  throw createError({
    statusCode: status && status !== 404 ? 503 : 404,
    statusMessage: status && status !== 404 ? 'Service unavailable' : 'Work not found',
    fatal: true
  })
}

const work = computed(() => data.value as Work)
const canonical = computed(() => absoluteUrl(config.public.siteOrigin, workPath(work.value.author.username, work.value.slug)))
const description = computed(() =>
  excerpt(work.value.description) || t('works.description', { title: work.value.title, name: work.value.author.displayName })
)
const shareImage = computed(() => {
  const variant = pickVariant(work.value.images[0]?.image, ['l', 'm'])
  return variant ? absoluteUrl(config.public.siteOrigin, variant.url) : undefined
})

useSeoMeta({
  title: () => `${work.value.title} – ${work.value.author.displayName} – ${t('app.name')}`,
  description: () => description.value,
  ogTitle: () => work.value.title,
  ogDescription: () => description.value,
  ogType: 'article',
  ogUrl: () => canonical.value,
  ogImage: () => shareImage.value,
  twitterCard: () => (shareImage.value ? 'summary_large_image' : 'summary')
})
useHead({ link: [{ rel: 'canonical', href: () => canonical.value }] })
</script>

<template>
  <WorkView :work="work" />
</template>
