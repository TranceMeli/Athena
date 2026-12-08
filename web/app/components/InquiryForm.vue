<script setup lang="ts">
import { inquiryKinds } from '~/utils/conversations'

/**
 * Anfrage an einen Kuenstler (Kauf, Auftrag, Zusammenarbeit). Die Antwort geht per E-Mail an die angegebene Adresse,
 * die Adresse sieht nur der Kuenstler. Das versteckte Feld "website" ist ein Spam-Fallstrick fuer Bots.
 */
const props = defineProps<{
  username: string
  displayName: string
  /** Slug des Werks, auf das sich die Anfrage bezieht. */
  workSlug?: string
  workTitle?: string
}>()

const nuxtApp = useNuxtApp()
const submit = useFormSubmit()
const open = ref(false)
const sent = ref(false)
const form = reactive({ kind: props.workSlug ? 'Purchase' : 'Collaboration', name: '', email: '', message: '', website: '' })
const uid = useId()

async function send() {
  await submit.run(() => nuxtApp.$api.post(`/api/profiles/${props.username}/inquiries`, {
    ...form,
    workSlug: props.workSlug
  }))
  if (!submit.error.value) {
    sent.value = true
    open.value = false
    form.message = ''
  }
}
</script>

<template>
  <section
    class="inquiry"
    :aria-labelledby="`${uid}-title`"
  >
    <h2 :id="`${uid}-title`">
      {{ $t('inquiry.title', { name: displayName }) }}
    </h2>

    <AlertMessage
      v-if="sent"
      variant="success"
    >
      {{ $t('inquiry.sent') }}
    </AlertMessage>

    <button
      v-if="!open"
      class="btn btn--outline"
      type="button"
      :aria-expanded="false"
      :aria-controls="`${uid}-form`"
      @click="open = true; sent = false"
    >
      {{ $t('inquiry.open') }}
    </button>

    <form
      v-show="open"
      :id="`${uid}-form`"
      class="inquiry__form"
      method="post"
      novalidate
      @submit.prevent="send"
    >
      <p
        v-if="workTitle"
        class="muted"
      >
        {{ $t('inquiry.about', { title: workTitle }) }}
      </p>
      <AlertMessage
        v-if="submit.message.value"
        variant="error"
      >
        {{ submit.message.value }}
      </AlertMessage>

      <FormField
        :id="`${uid}-kind`"
        :label="$t('inquiry.kind')"
        :error="submit.fieldError('kind')"
      >
        <template #default="{ describedBy, invalid }">
          <select
            :id="`${uid}-kind`"
            v-model="form.kind"
            :aria-describedby="describedBy"
            :aria-invalid="invalid"
          >
            <option
              v-for="k in inquiryKinds"
              :key="k"
              :value="k"
            >
              {{ $t(`inquiry.kinds.${k}`) }}
            </option>
          </select>
        </template>
      </FormField>
      <FormField
        :id="`${uid}-name`"
        :label="$t('inquiry.name')"
        :error="submit.fieldError('name')"
      >
        <template #default="{ describedBy, invalid }">
          <input
            :id="`${uid}-name`"
            v-model="form.name"
            type="text"
            maxlength="100"
            autocomplete="name"
            :aria-describedby="describedBy"
            :aria-invalid="invalid"
          >
        </template>
      </FormField>
      <FormField
        :id="`${uid}-email`"
        :label="$t('inquiry.email')"
        :hint="$t('inquiry.emailHint', { name: displayName })"
        :error="submit.fieldError('email')"
      >
        <template #default="{ describedBy, invalid }">
          <input
            :id="`${uid}-email`"
            v-model="form.email"
            type="email"
            maxlength="254"
            autocomplete="email"
            :aria-describedby="describedBy"
            :aria-invalid="invalid"
          >
        </template>
      </FormField>
      <FormField
        :id="`${uid}-message`"
        :label="$t('inquiry.message')"
        :error="submit.fieldError('message')"
      >
        <template #default="{ describedBy, invalid }">
          <textarea
            :id="`${uid}-message`"
            v-model="form.message"
            rows="5"
            maxlength="3000"
            :aria-describedby="describedBy"
            :aria-invalid="invalid"
          />
        </template>
      </FormField>

      <!-- Spam-Fallstrick: fuer Menschen unsichtbar und nicht erreichbar -->
      <div
        class="inquiry__trap"
        aria-hidden="true"
      >
        <label>Website<input
          v-model="form.website"
          type="text"
          tabindex="-1"
          autocomplete="off"
        ></label>
      </div>

      <div class="inquiry__actions">
        <button
          class="btn btn--primary"
          type="submit"
          :disabled="submit.disabled.value"
        >
          {{ $t('inquiry.send') }}
        </button>
        <button
          class="btn btn--outline"
          type="button"
          @click="open = false"
        >
          {{ $t('common.cancel') }}
        </button>
      </div>
    </form>
  </section>
</template>

<style lang="scss" scoped>
.inquiry {
  display: grid;
  gap: var(--space-3);
  justify-items: start;
  margin-top: var(--space-6);

  &__form {
    display: grid;
    gap: var(--space-3);
    width: min(100%, 36rem);
  }

  &__actions {
    display: flex;
    flex-wrap: wrap;
    gap: var(--space-2);
  }

  &__trap {
    position: absolute;
    inset-inline-start: -10000px;
    width: 1px;
    height: 1px;
    overflow: hidden;
  }
}
</style>
