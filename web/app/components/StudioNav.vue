<template>
  <nav
    class="studio-nav"
    :aria-label="$t('studio.sections.label')"
  >
    <NuxtLink
      to="/studio"
      exact-active-class="router-link-exact-active"
    >
      {{ $t('studio.sections.overview') }}
    </NuxtLink>
    <NuxtLink to="/studio/profile">
      {{ $t('studio.sections.profile') }}
    </NuxtLink>
    <NuxtLink to="/studio/works">
      {{ $t('studio.sections.works') }}
    </NuxtLink>
    <NuxtLink to="/studio/collections">
      {{ $t('studio.sections.collections') }}
    </NuxtLink>
    <NuxtLink to="/studio/inbox">
      {{ $t('studio.sections.inbox') }}
    </NuxtLink>
  </nav>
</template>

<style lang="scss" scoped>
.studio-nav {
  display: flex;
  flex-wrap: wrap;
  gap: var(--space-2);
  padding-bottom: var(--space-3);
  border-bottom: 1px solid var(--line);

  a {
    display: inline-flex;
    align-items: center;
    min-height: var(--tap-target);
    padding-inline: var(--space-4);
    border-radius: var(--radius-m);
    color: var(--accent-text);
    font-weight: 600;
    text-decoration: none;

    &:hover {
      background: var(--surface2);
    }

    &:focus-visible {
      outline: 2px solid var(--accent-text);
      outline-offset: 2px;
    }

    &[aria-current='page'] {
      background: var(--chip-selected);
      color: var(--text);
    }
  }
}
</style>
