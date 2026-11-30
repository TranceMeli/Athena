<template>
  <div class="shell">
    <a
      class="skip-link"
      href="#main"
    >{{ $t('nav.skip') }}</a>
    <AppHeader />
    <main
      id="main"
      class="container shell__main"
    >
      <slot />
    </main>
  </div>
</template>

<style lang="scss" scoped>
.shell {
  display: flex;
  min-height: 100vh;
  flex-direction: column;

  &__main {
    flex: 1;
    padding-block: var(--space-7);
  }
}

.skip-link {
  position: absolute;
  left: var(--space-4);
  top: -100px;
  z-index: 10;
  padding: var(--space-3) var(--space-4);
  background: var(--accent);
  color: var(--on-accent);
  border-radius: var(--radius-s);

  &:focus {
    top: var(--space-4);
  }
}
</style>
