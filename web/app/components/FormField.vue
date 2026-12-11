<script setup lang="ts">
const props = defineProps<{
  id: string
  label: string
  error?: string
  hint?: string
}>()

const hintId = computed(() => `${props.id}-hint`)
const errorId = computed(() => `${props.id}-error`)

/** Points the input field to the hint and error text (for screen readers). */
const describedBy = computed(() =>
  [props.hint ? hintId.value : null, props.error ? errorId.value : null].filter(Boolean).join(' ') || undefined
)
</script>

<template>
  <div class="field">
    <label :for="id">{{ label }}</label>
    <slot
      :described-by="describedBy"
      :invalid="Boolean(error)"
    />
    <p
      v-if="hint"
      :id="hintId"
      class="hint"
    >
      {{ hint }}
    </p>
    <p
      v-if="error"
      :id="errorId"
      class="field-error"
    >
      {{ error }}
    </p>
  </div>
</template>
