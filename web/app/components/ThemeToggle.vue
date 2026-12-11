<script setup lang="ts">
const { theme, toggle, sync } = useTheme()

// Take over the initial value from the boot script (data-theme), after hydration.
onMounted(sync)
</script>

<template>
  <button
    type="button"
    class="theme-toggle"
    :aria-label="$t('theme.toggle')"
    :title="$t('theme.toggle')"
    @click="toggle"
  >
    <svg
      width="20"
      height="20"
      viewBox="0 0 24 24"
      fill="none"
      stroke="currentColor"
      stroke-width="2"
      aria-hidden="true"
    >
      <circle
        cx="12"
        cy="12"
        r="9"
      />
      <path
        d="M12 3a9 9 0 0 1 0 18z"
        fill="currentColor"
      />
    </svg>
    <span class="theme-toggle__label">{{ theme === 'dark' ? $t('theme.dark') : $t('theme.light') }}</span>
  </button>
</template>

<style lang="scss" scoped>
.theme-toggle {
  display: inline-flex;
  align-items: center;
  gap: var(--space-2);
  min-height: var(--tap-target);
  min-width: var(--tap-target);
  padding-inline: var(--space-3);
  border: 1px solid var(--input-line);
  border-radius: var(--radius-m);
  background: transparent;
  color: var(--text2);
  font: inherit;
  cursor: pointer;

  &:hover {
    background: var(--surface2);
    color: var(--text);
  }
}
</style>
