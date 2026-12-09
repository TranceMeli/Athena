<script setup lang="ts">
// Mit Mini-Player unten braucht die Seite Luft, damit er nichts verdeckt.
const player = usePlayer()
const route = useRoute()
// Galerie-Seiten (Meta wide) nutzen die volle Breite grosser Bildschirme, Formulare und Text bleiben schmal.
const wide = computed(() => route.meta.wide === true)
const miniVisible = computed(() => Boolean(player.track.value) && route.path !== player.track.value?.path)
</script>

<template>
  <div :class="['shell', { 'shell--mini': miniVisible, 'shell--wide': wide }]">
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
    <footer class="footer">
      <div class="container footer__inner">
        <span class="muted">{{ $t('footer.rights') }}</span>
        <nav
          class="footer__nav"
          :aria-label="$t('footer.label')"
        >
          <NuxtLink to="/imprint">
            {{ $t('footer.imprint') }}
          </NuxtLink>
          <NuxtLink to="/privacy">
            {{ $t('footer.privacy') }}
          </NuxtLink>
          <NuxtLink to="/terms">
            {{ $t('footer.terms') }}
          </NuxtLink>
          <NuxtLink to="/preferences">
            {{ $t('footer.preferences') }}
          </NuxtLink>
          <NuxtLink to="/status">
            {{ $t('footer.status') }}
          </NuxtLink>
        </nav>
      </div>
    </footer>
    <MiniPlayer />
  </div>
</template>

<style lang="scss" scoped>
.shell {
  &--wide {
    --content-max: var(--content-max-wide);
  }

  display: flex;
  min-height: 100vh;
  flex-direction: column;

  &--mini {
    padding-bottom: 120px;
  }

  &__main {
    flex: 1;
    padding-block: var(--space-7);
  }
}

.footer {
  border-top: 1px solid var(--line);
  background: var(--surface);

  &__inner {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: var(--space-3) var(--space-5);
    min-height: 72px;
    padding-block: var(--space-3);
  }

  &__nav {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2) var(--space-5);

    a {
      display: inline-flex;
      align-items: center;
      min-height: var(--tap-target);
    }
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
