<template>
  <!-- Neutrale Silhouette (Kopf und Schultern) wie bei Teams oder Instagram, bis ein eigenes Bild gesetzt ist. -->
  <svg
    class="person-icon"
    viewBox="0 0 24 24"
    aria-hidden="true"
    focusable="false"
  >
    <circle
      cx="12"
      cy="9.5"
      r="4.2"
    />
    <path d="M3 25c0-5.6 4-9 9-9s9 3.4 9 9z" />
  </svg>
</template>

<style lang="scss" scoped>
.person-icon {
  display: block;
  width: 100%;
  height: 100%;
  background: var(--surface2);
  fill: var(--muted2);
}
</style>
