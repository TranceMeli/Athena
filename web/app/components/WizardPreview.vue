<script setup lang="ts">
import type { Work } from '~/utils/works'
import type { CheckItem, WizardForm } from '~/utils/wizard'
import { canPublish } from '~/utils/wizard'

/** Vorschau, wie das Werk in Listen erscheint, plus Checkliste. Das Titelbild wird nie beschnitten. */
const props = defineProps<{
  work: Work
  title: string
  ratio: number
  form: WizardForm
  checks: CheckItem[]
}>()

const { user } = useAuth()
const artist = computed(() => user.value?.profile?.displayName ?? '')
const ready = computed(() => canPublish(props.checks))
</script>

<template>
  <div class="preview">
    <section
      class="preview__block"
      aria-labelledby="pv-title"
    >
      <h2 id="pv-title">
        {{ $t('studio.works.wizard.preview') }}
      </h2>
      <article class="card preview__card">
        <div
          class="preview__media"
          :style="{ aspectRatio: String(ratio) }"
        >
          <ProfileImage
            v-if="work.images[0]"
            :image="work.images[0].image"
            sizes="300px"
            :prefer="['m', 's']"
          />
        </div>
        <div class="preview__body">
          <h3>{{ title }}</h3>
          <p class="muted">
            {{ artist }}<template v-if="form.medium"> · {{ form.medium }}</template><template v-if="form.year"> · {{ form.year }}</template>
          </p>
        </div>
      </article>
      <p class="hint">
        {{ $t('studio.works.wizard.previewHint') }}
      </p>
    </section>

    <section
      class="card preview__check"
      aria-labelledby="pv-check"
    >
      <h2 id="pv-check">
        {{ $t('studio.works.wizard.checkTitle') }}
      </h2>
      <WizardChecklist :checks="checks" />
      <p
        class="hint"
        role="status"
      >
        {{ ready ? $t('studio.works.wizard.ready') : $t('studio.works.wizard.notReady') }}
      </p>
    </section>
  </div>
</template>

<style lang="scss" scoped>
.preview {
  display: flex;
  flex-direction: column;
  gap: var(--space-5);

  &__block {
    display: flex;
    flex-direction: column;
    gap: var(--space-3);

    h2 {
      font-size: 1.125rem;
    }
  }

  &__card {
    overflow: hidden;
  }

  &__media {
    background: linear-gradient(135deg, var(--surface2), var(--accent-line));

    img {
      display: block;
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
  }

  &__body {
    display: flex;
    flex-direction: column;
    gap: var(--space-1);
    padding: var(--space-4);

    h3 {
      font-size: 1.0625rem;
      overflow-wrap: anywhere;
    }
  }

  &__check {
    display: flex;
    flex-direction: column;
    gap: var(--space-3);
    padding: var(--space-5);

    h2 {
      font-size: 1.125rem;
    }
  }
}

.hint {
  margin: 0;
  color: var(--muted);
  font-size: 0.875rem;
}
</style>
