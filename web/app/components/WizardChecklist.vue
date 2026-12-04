<script setup lang="ts">
import type { CheckItem } from '~/utils/wizard'

/** Checkliste vor dem Veroeffentlichen: ok, Hinweis (!) oder fehlt (blockiert). Status steht auch als Text da, nie nur als Farbe. */
defineProps<{
  checks: CheckItem[]
}>()
</script>

<template>
  <ul class="checks">
    <li
      v-for="check in checks"
      :key="check.id"
      class="checks__item"
    >
      <span
        :class="['checks__mark', `checks__mark--${check.status}`]"
        aria-hidden="true"
      >{{ check.status === 'ok' ? '✓' : '!' }}</span>
      <span>
        <span class="visually-hidden">{{ $t(`studio.works.wizard.checkStatus.${check.status}`) }}: </span>
        {{ $t(`studio.works.wizard.check.${check.id}.${check.status}`, check.count ?? 0) }}
      </span>
    </li>
  </ul>
</template>

<style lang="scss" scoped>
.checks {
  display: flex;
  flex-direction: column;
  gap: var(--space-2);
  margin: 0;
  padding: 0;
  list-style: none;

  &__item {
    display: flex;
    align-items: flex-start;
    gap: var(--space-2);
    font-size: 0.9375rem;
  }

  &__mark {
    flex: none;
    width: 1.25rem;
    font-weight: 700;
    text-align: center;

    &--ok {
      color: var(--ok-text);
    }

    &--warn {
      color: var(--warn-text);
    }

    &--missing {
      color: var(--danger-text);
    }
  }
}
</style>
