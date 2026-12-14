<script setup lang="ts">
const { user, logout } = useAuth()

async function onLogout() {
  await logout()
  await navigateTo('/')
}
</script>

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
      <!-- The sign-in state is known only in the browser: show it only after hydration. -->
      <ClientOnly>
        <template v-if="user">
          <NuxtLink
            class="header__link"
            to="/favorites"
          >
            {{ $t('nav.favorites') }}
          </NuxtLink>
          <NuxtLink
            class="header__link"
            to="/studio/profile"
          >
            {{ $t('nav.studio') }}
          </NuxtLink>
          <NuxtLink
            class="btn btn--outline"
            to="/account"
          >
            {{ user.profile?.displayName ?? $t('nav.account') }}
          </NuxtLink>
          <button
            type="button"
            class="btn btn--outline"
            @click="onLogout"
          >
            {{ $t('nav.logout') }}
          </button>
        </template>
        <template v-else>
          <NuxtLink
            class="btn btn--outline"
            to="/login"
          >
            {{ $t('nav.login') }}
          </NuxtLink>
          <NuxtLink
            class="btn btn--primary"
            to="/login#register"
          >
            {{ $t('nav.register') }}
          </NuxtLink>
        </template>
      </ClientOnly>
    </div>
  </header>
</template>

<style lang="scss" scoped>
.header {
  position: sticky;
  top: 0;
  z-index: 20;
  background: var(--surface);
  border-bottom: 1px solid var(--line);

  // Frosted glass where the browser supports it; otherwise the solid surface stays.
  @supports (backdrop-filter: blur(1px)) {
    background: color-mix(in srgb, var(--surface) 82%, transparent);
    backdrop-filter: blur(12px);
  }

  &__inner {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-3);
    min-height: 72px;
    padding-block: var(--space-2);
  }

  &__logo {
    margin-right: var(--space-3);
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
      border-radius: 0;
      box-shadow: inset 0 -2px 0 var(--accent);
      color: var(--text);
    }
  }

  &__spacer {
    flex: 1;
  }
}
</style>
