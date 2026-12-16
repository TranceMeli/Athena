<script setup lang="ts">
import { operator } from '~/utils/operator'

const { t } = useI18n()
useHead({ title: () => `${t('legal.imprint')} – ${t('app.name')}` })
</script>

<template>
  <article class="legal">
    <h1>{{ $t('legal.imprint') }}</h1>

    <section>
      <h2>{{ $t('imprintPage.provider') }}</h2>
      <address class="legal__address">
        {{ operator.name }}<br>
        {{ operator.street }}<br>
        {{ operator.postalCode }} {{ operator.city }}<br>
        {{ operator.country }}
      </address>
      <p>{{ $t('imprintPage.represented') }}: {{ operator.managingDirector }}</p>
    </section>

    <section>
      <h2>{{ $t('imprintPage.contact') }}</h2>
      <p>
        {{ $t('imprintPage.email') }}: <a :href="`mailto:${operator.email}`">{{ operator.email }}</a><br>
        {{ $t('imprintPage.phone') }}: <a :href="`tel:${operator.phone.replace(/\s/g, '')}`">{{ operator.phone }}</a>
      </p>
    </section>

    <section>
      <h2>{{ $t('imprintPage.register') }}</h2>
      <p>{{ $t('imprintPage.registerEntry', { court: operator.registerCourt, number: operator.registerNumber }) }}</p>
    </section>

    <section>
      <h2>{{ $t('imprintPage.vat') }}</h2>
      <p>{{ operator.vatId }}</p>
    </section>

    <section>
      <h2>{{ $t('imprintPage.responsible') }}</h2>
      <p>{{ operator.managingDirector }}, {{ operator.name }}, {{ operator.street }}, {{ operator.postalCode }} {{ operator.city }}</p>
    </section>

    <section>
      <h2>{{ $t('imprintPage.dispute') }}</h2>
      <p>{{ $t('imprintPage.disputeText') }}</p>
    </section>

    <section>
      <h2>{{ $t('imprintPage.dsa') }}</h2>
      <p>{{ $t('imprintPage.dsaText') }}</p>
    </section>

    <p class="muted">
      {{ $t('imprintPage.fictional') }}
    </p>
  </article>
</template>

<style lang="scss" scoped>
.legal {
  display: flex;
  max-width: 72ch;
  flex-direction: column;
  gap: var(--space-5);

  section {
    display: flex;
    flex-direction: column;
    gap: var(--space-2);
  }

  &__address {
    font-style: normal;
    line-height: 1.6;
  }
}
</style>
