<script setup lang="ts">
// Das Dashboard kommt in Phase 6; bis dahin fuehrt das Studio direkt zum Profil.
definePageMeta({ middleware: 'auth' })

await navigateTo('/studio/profile', { replace: true })
</script>

<template>
  <div />
</template>
