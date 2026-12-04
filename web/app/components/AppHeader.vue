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
      <!-- Der Anmeldezustand ist nur im Browser bekannt: erst nach der Hydration anzeigen. -->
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
  background: var(--surface);
  border-bottom: 1px solid var(--line);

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
      background: var(--surface2);
      color: var(--text);
    }
  }

  &__spacer {
    flex: 1;
  }
}
</style>
