<script setup lang="ts">
// Markiert, dass die Seite im Browser "scharf" ist (Hydration abgeschlossen). Die E2E-Tests warten darauf.
onMounted(() => {
  document.documentElement.dataset.hydrated = 'true'
})
</script>

<template>
  <div>
    <NuxtRouteAnnouncer />
    <NuxtLayout>
      <NuxtPage />
    </NuxtLayout>
  </div>
</template>
