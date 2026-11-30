<template>
  <header class="header">
    <div class="container header__inner">
      <NuxtLink
        to="/"
        class="header__logo"
      >
        {{ $t('app.name') }}
      </NuxtLink>
      <nav
        class="header__nav"
        :aria-label="$t('nav.main')"
      >
        <NuxtLink
          class="header__link"
          to="/"
          exact-active-class="is-active"
        >
          {{ $t('nav.discover') }}
        </NuxtLink>
      </nav>
      <span class="header__spacer" />
      <ThemeToggle />
    </div>
  </header>
</template>

<style lang="scss" scoped>
.header {
  background: var(--surface);
  border-bottom: 1px solid var(--line);

  &__inner {
    display: flex;
    align-items: center;
    gap: var(--space-5);
    min-height: 72px;
  }

  &__logo {
    color: var(--text);
    font-family: var(--font-head);
    font-size: 1.375rem;
    font-weight: 700;
    letter-spacing: 0.14em;
    text-decoration: none;

    &:hover {
      color: var(--text);
    }
  }

  &__nav {
    display: flex;
    gap: var(--space-2);
  }

  &__link {
    display: inline-flex;
    align-items: center;
    min-height: var(--tap-target);
    padding-inline: var(--space-3);
    border-radius: var(--radius-s);
    color: var(--text2);
    text-decoration: none;

    &.is-active {
      background: var(--surface2);
      color: var(--text);
    }
  }

  &__spacer {
    flex: 1;
  }
}
</style>
