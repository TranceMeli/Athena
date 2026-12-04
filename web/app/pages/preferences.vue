<script setup lang="ts">
import type { TextSize, ThemeMode } from '~/utils/preferences'

const { t } = useI18n()
const { mode, setMode, sync } = useTheme()
const { prefs, load, update, reset } = usePreferences()
useHead({ title: () => `${t('prefs.title')} – ${t('app.name')}` })

// Einstellungen gibt es nur im Browser: nach der Hydration einlesen.
onMounted(() => {
  sync()
  load()
})

const themeOptions: ThemeMode[] = ['system', 'light', 'dark']
const sizeOptions: TextSize[] = ['default', 'large', 'xlarge']

function onReset() {
  reset()
  setMode('system')
}
</script>

<template>
  <div class="prefs">
    <header class="prefs__head">
      <h1>{{ $t('prefs.title') }}</h1>
      <p class="muted">
        {{ $t('prefs.intro') }}
      </p>
    </header>

    <section
      class="card prefs__card"
      aria-labelledby="prefs-theme"
    >
      <h2 id="prefs-theme">
        {{ $t('prefs.theme.title') }}
      </h2>
      <fieldset class="prefs__options">
        <legend class="visually-hidden">
          {{ $t('prefs.theme.title') }}
        </legend>
        <label
          v-for="option in themeOptions"
          :key="option"
          class="prefs__option"
        >
          <input
            type="radio"
            name="theme"
            :value="option"
            :checked="mode === option"
            @change="setMode(option)"
          >
          <span>
            <strong>{{ $t(`prefs.theme.${option}`) }}</strong>
            <span class="hint">{{ $t(`prefs.theme.${option}Hint`) }}</span>
          </span>
        </label>
      </fieldset>
    </section>

    <section
      class="card prefs__card"
      aria-labelledby="prefs-motion"
    >
      <h2 id="prefs-motion">
        {{ $t('prefs.motion.title') }}
      </h2>
      <label class="checkbox prefs__check">
        <input
          type="checkbox"
          name="reduceMotion"
          :checked="prefs.reduceMotion"
          @change="update({ reduceMotion: ($event.target as HTMLInputElement).checked })"
        >
        <span>
          <strong>{{ $t('prefs.motion.reduce') }}</strong>
          <span class="hint">{{ $t('prefs.motion.reduceHint') }}</span>
        </span>
      </label>
      <p class="hint">
        {{ $t('prefs.motion.noAutoplay') }}
      </p>
    </section>

    <section
      class="card prefs__card"
      aria-labelledby="prefs-text"
    >
      <h2 id="prefs-text">
        {{ $t('prefs.text.title') }}
      </h2>
      <div class="field prefs__size">
        <label for="prefs-size">{{ $t('prefs.text.size') }}</label>
        <select
          id="prefs-size"
          class="input"
          name="textSize"
          :value="prefs.textSize"
          @change="update({ textSize: ($event.target as HTMLSelectElement).value as TextSize })"
        >
          <option
            v-for="option in sizeOptions"
            :key="option"
            :value="option"
          >
            {{ $t(`prefs.text.${option}`) }}
          </option>
        </select>
      </div>
      <label class="checkbox prefs__check">
        <input
          type="checkbox"
          name="highContrast"
          :checked="prefs.highContrast"
          @change="update({ highContrast: ($event.target as HTMLInputElement).checked })"
        >
        <span>
          <strong>{{ $t('prefs.text.contrast') }}</strong>
          <span class="hint">{{ $t('prefs.text.contrastHint') }}</span>
        </span>
      </label>
    </section>

    <div class="prefs__actions">
      <button
        type="button"
        class="btn btn--outline"
        @click="onReset"
      >
        {{ $t('prefs.reset') }}
      </button>
      <p
        class="hint"
        role="status"
      >
        {{ $t('prefs.saved') }}
      </p>
    </div>
  </div>
</template>

<style lang="scss" scoped>
.prefs {
  display: flex;
  max-width: 800px;
  flex-direction: column;
  gap: var(--space-5);
  margin-inline: auto;

  &__head {
    display: flex;
    flex-direction: column;
    gap: var(--space-2);
  }

  &__card {
    display: flex;
    flex-direction: column;
    gap: var(--space-4);
    padding: var(--space-5);
  }

  &__options {
    display: flex;
    flex-direction: column;
    gap: var(--space-2);
    margin: 0;
    padding: 0;
    border: 0;
  }

  &__option,
  &__check {
    display: flex;
    align-items: flex-start;
    gap: var(--space-3);
    min-height: var(--tap-target);
    cursor: pointer;

    input {
      width: 20px;
      height: 20px;
      margin: 2px 0 0;
      accent-color: var(--accent);
    }

    > span {
      display: flex;
      flex-direction: column;
      gap: var(--space-1);
    }
  }

  &__option {
    padding: var(--space-3) var(--space-4);
    border: 1px solid var(--line);
    border-radius: var(--radius-m);

    &:has(input:checked) {
      border-color: var(--accent-text);
      background: var(--chip-selected);
    }

    &:has(input:focus-visible) {
      outline: 2px solid var(--accent-text);
      outline-offset: 2px;
    }
  }

  &__size {
    max-width: 320px;
  }

  &__actions {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    gap: var(--space-4);
  }
}
</style>
