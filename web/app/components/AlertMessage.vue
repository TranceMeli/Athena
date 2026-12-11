<script setup lang="ts">
withDefaults(defineProps<{
  variant?: 'error' | 'success' | 'info'
}>(), { variant: 'info' })
</script>

<template>
  <!-- Errors are read out immediately (role=alert), success and info politely (role=status). -->
  <div
    :class="['alert', `alert--${variant}`]"
    :role="variant === 'error' ? 'alert' : 'status'"
  >
    <slot />
  </div>
</template>
