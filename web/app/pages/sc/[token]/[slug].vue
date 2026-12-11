<script setup lang="ts">
import { sharedCollectionPath } from '~/utils/collections'
import type { Work } from '~/utils/works'

const route = useRoute()
const { t } = useI18n()

const token = computed(() => String(route.params.token ?? ''))
const slug = computed(() => String(route.params.slug ?? ''))

// A work through the friend link of its collection (even if the work is private): view only.
const { data, error } = await useApiFetch<Work>(
  () => `/api/shared/collections/${encodeURIComponent(token.value)}/works/${encodeURIComponent(slug.value)}`
)

if (error.value || !data.value) {
  const status = error.value?.statusCode
  throw createError({
    statusCode: status && status !== 404 ? 503 : 404,
    statusMessage: status && status !== 404 ? 'Service unavailable' : 'Link not found',
    fatal: true
  })
}

const work = computed(() => data.value as Work)

useSeoMeta({
  title: () => `${work.value.title} – ${t('app.name')}`,
  robots: 'noindex, nofollow'
})
useHead({ meta: [{ name: 'referrer', content: 'no-referrer' }] })
</script>

<template>
  <WorkView
    :work="work"
    shared
    :back-to="{ to: sharedCollectionPath(token), label: $t('collections.backToCollection') }"
  />
</template>
