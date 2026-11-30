<script setup lang="ts">
withDefaults(defineProps<{
  variant?: 'error' | 'success' | 'info'
}>(), { variant: 'info' })
</script>

<template>
  <!-- Fehler werden sofort vorgelesen (role=alert), Erfolg und Info hoeflich (role=status). -->
  <div
    :class="['alert', `alert--${variant}`]"
    :role="variant === 'error' ? 'alert' : 'status'"
  >
    <slot />
  </div>
</template>
