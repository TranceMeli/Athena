<script setup lang="ts">
import { WIZARD_STEPS, type WizardStep } from '~/utils/wizard'

/** Fortschrittsanzeige des Assistenten. Schon erreichte Schritte lassen sich anklicken. */
const props = defineProps<{
  current: WizardStep
  /** Hoechster Schritt, der schon erreicht wurde (Index in WIZARD_STEPS). */
  reached: number
}>()

const emit = defineEmits<{ go: [step: WizardStep] }>()

const currentIndex = computed(() => WIZARD_STEPS.indexOf(props.current))
</script>

<template>
  <nav :aria-label="$t('studio.works.wizard.steps')">
    <ol class="stepper">
      <li
        v-for="(step, index) in WIZARD_STEPS"
        :key="step"
        class="stepper__item"
        :aria-current="step === current ? 'step' : undefined"
      >
        <button
          type="button"
          class="stepper__button"
          :class="{ 'stepper__button--done': index < currentIndex, 'stepper__button--current': index === currentIndex }"
          :disabled="index > reached || index === currentIndex"
          @click="emit('go', step)"
        >
          <span
            class="stepper__dot"
            aria-hidden="true"
          >{{ index < currentIndex ? '✓' : index + 1 }}</span>
          <span class="stepper__text">
            <strong>{{ $t(`studio.works.wizard.step.${step}`) }}</strong>
            <span class="stepper__state">{{ index < currentIndex ? $t('studio.works.wizard.done') : index === currentIndex ? $t('studio.works.wizard.inProgress') : $t('studio.works.wizard.next') }}</span>
          </span>
        </button>
      </li>
    </ol>
  </nav>
</template>

<style lang="scss" scoped>
.stepper {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(180px, 1fr));
  gap: var(--space-3);
  margin: 0;
  padding: 0;
  list-style: none;

  &__button {
    display: flex;
    align-items: center;
    gap: var(--space-3);
    width: 100%;
    min-height: 56px;
    padding: 0 var(--space-4);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);
    background: var(--surface);
    color: var(--text);
    font: inherit;
    text-align: left;

    &:not(:disabled) {
      cursor: pointer;

      &:hover {
        background: var(--surface2);
      }
    }

    &:focus-visible {
      outline: 2px solid var(--accent-text);
      outline-offset: 2px;
    }

    &--current {
      border-color: var(--accent-text);
      background: var(--chip-selected);
    }

    &--done .stepper__dot {
      background: var(--ok-bg);
      color: var(--ok-text);
    }

    &:disabled:not(.stepper__button--current) {
      color: var(--muted);
    }
  }

  &__dot {
    display: inline-flex;
    flex: none;
    align-items: center;
    justify-content: center;
    width: 28px;
    height: 28px;
    border-radius: 50%;
    background: var(--surface2);
    color: var(--text2);
    font-size: 0.875rem;
    font-weight: 600;
  }

  &__button--current .stepper__dot {
    background: var(--accent);
    color: var(--on-accent);
  }

  &__text {
    display: flex;
    flex-direction: column;
    line-height: 1.3;
  }

  &__state {
    color: var(--muted);
    font-size: 0.8125rem;
  }
}
</style>
