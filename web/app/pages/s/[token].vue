<script setup lang="ts">
import type { Work } from '~/utils/works'

const route = useRoute()
const { t } = useI18n()

const token = computed(() => String(route.params.token ?? ''))

// Friend link: view only. Not indexable, and the link (with token) is not passed on as a referrer when external links are clicked.
const { data, error } = await useApiFetch<Work>(() => `/api/shared/${encodeURIComponent(token.value)}`)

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
  />
</template>
