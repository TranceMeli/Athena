<script setup lang="ts">
import type { CollectionData } from '~/utils/collections'

const route = useRoute()
const { t } = useI18n()

const token = computed(() => String(route.params.token ?? ''))

// Freundes-Link einer Sammlung: nur ansehen, nicht indexierbar, ohne Referrer.
const { data, error } = await useApiFetch<CollectionData>(() => `/api/shared/collections/${encodeURIComponent(token.value)}`)

if (error.value || !data.value) {
  const status = error.value?.statusCode
  throw createError({
    statusCode: status && status !== 404 ? 503 : 404,
    statusMessage: status && status !== 404 ? 'Service unavailable' : 'Link not found',
    fatal: true
  })
}

const collection = computed(() => data.value as CollectionData)

useSeoMeta({
  title: () => `${collection.value.title} – ${t('app.name')}`,
  robots: 'noindex, nofollow'
})
useHead({ meta: [{ name: 'referrer', content: 'no-referrer' }] })
</script>

<template>
  <CollectionView
    :collection="collection"
    :token="token"
  />
</template>
