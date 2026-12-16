<script setup lang="ts">
import { operator } from '~/utils/operator'

const { t, tm, rt } = useI18n()
useHead({ title: () => `${t('legal.privacy')} – ${t('app.name')}` })

// Sections that only consist of a title, paragraphs and an optional list.
const before = ['overview', 'hosting', 'account', 'content', 'interaction']
const after = ['email', 'retention']
const cookieNames = ['athena_at', 'athena_rt', 'athena_csrf', 'athena-theme', 'athena-prefs', 'athena-session-hint']

function list(key: string): string[] {
  const messages = tm(key)
  return Array.isArray(messages) ? messages.map(message => rt(message as never)) : []
}
</script>

<template>
  <article class="legal">
    <h1>{{ $t('legal.privacy') }}</h1>
    <p class="muted">
      {{ $t('privacyPage.updated') }}
    </p>
    <p>{{ $t('privacyPage.intro') }}</p>

    <section>
      <h2>{{ $t('privacyPage.controllerTitle') }}</h2>
      <p>{{ $t('privacyPage.controllerText') }}</p>
      <address class="legal__address">
        {{ operator.name }}<br>
        {{ operator.street }}<br>
        {{ operator.postalCode }} {{ operator.city }}, {{ operator.country }}<br>
        <a :href="`mailto:${operator.email}`">{{ operator.email }}</a>
      </address>
      <p>{{ $t('privacyPage.controllerContact') }}</p>
    </section>

    <section
      v-for="id in before"
      :key="id"
    >
      <h2>{{ $t(`privacyPage.sections.${id}.title`) }}</h2>
      <p
        v-for="text in list(`privacyPage.sections.${id}.paragraphs`)"
        :key="text"
      >
        {{ text }}
      </p>
      <ul v-if="list(`privacyPage.sections.${id}.items`).length">
        <li
          v-for="item in list(`privacyPage.sections.${id}.items`)"
          :key="item"
        >
          {{ item }}
        </li>
      </ul>
    </section>

    <section>
      <h2>{{ $t('privacyPage.cookiesTitle') }}</h2>
      <p>{{ $t('privacyPage.cookiesText') }}</p>
      <div
        class="legal__table"
        tabindex="0"
        role="region"
        :aria-label="$t('privacyPage.cookiesTitle')"
      >
        <table>
          <thead>
            <tr>
              <th scope="col">
                {{ $t('privacyPage.cookieName') }}
              </th>
              <th scope="col">
                {{ $t('privacyPage.cookieKind') }}
              </th>
              <th scope="col">
                {{ $t('privacyPage.cookiePurpose') }}
              </th>
              <th scope="col">
                {{ $t('privacyPage.cookieLifetime') }}
              </th>
            </tr>
          </thead>
          <tbody>
            <tr
              v-for="name in cookieNames"
              :key="name"
            >
              <th scope="row">
                <code>{{ name }}</code>
              </th>
              <td>{{ $t(`privacyPage.cookies.${name}.kind`) }}</td>
              <td>{{ $t(`privacyPage.cookies.${name}.purpose`) }}</td>
              <td>{{ $t(`privacyPage.cookies.${name}.lifetime`) }}</td>
            </tr>
          </tbody>
        </table>
      </div>
    </section>

    <section
      v-for="id in after"
      :key="id"
    >
      <h2>{{ $t(`privacyPage.sections.${id}.title`) }}</h2>
      <p
        v-for="text in list(`privacyPage.sections.${id}.paragraphs`)"
        :key="text"
      >
        {{ text }}
      </p>
      <ul v-if="list(`privacyPage.sections.${id}.items`).length">
        <li
          v-for="item in list(`privacyPage.sections.${id}.items`)"
          :key="item"
        >
          {{ item }}
        </li>
      </ul>
    </section>

    <section>
      <h2>{{ $t('privacyPage.rightsTitle') }}</h2>
      <p>{{ $t('privacyPage.rightsText') }}</p>
      <ul>
        <li
          v-for="item in list('privacyPage.sections.rights.items')"
          :key="item"
        >
          {{ item }}
        </li>
      </ul>
    </section>

    <section>
      <h2>{{ $t('privacyPage.complaintTitle') }}</h2>
      <p>{{ $t('privacyPage.complaintText') }}</p>
      <address class="legal__address">
        {{ operator.authority.name }}<br>
        {{ operator.authority.street }}, {{ operator.authority.city }}<br>
        <a
          :href="operator.authority.url"
          rel="noopener noreferrer"
          target="_blank"
        >{{ operator.authority.url }}<span class="visually-hidden"> {{ $t('common.opensInNewTab') }}</span></a>
      </address>
    </section>

    <section>
      <h2>{{ $t('privacyPage.sections.changes.title') }}</h2>
      <p
        v-for="text in list('privacyPage.sections.changes.paragraphs')"
        :key="text"
      >
        {{ text }}
      </p>
    </section>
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
    gap: var(--space-3);
  }

  ul {
    margin: 0;
    padding-left: var(--space-5);
  }

  li + li {
    margin-top: var(--space-2);
  }

  &__address {
    font-style: normal;
    line-height: 1.6;
  }

  &__table {
    overflow-x: auto;
    border: 1px solid var(--line);
    border-radius: var(--radius-m);

    table {
      width: 100%;
      min-width: 36rem;
      border-collapse: collapse;
      font-size: 0.9375rem;
    }

    th,
    td {
      padding: var(--space-3);
      border-bottom: 1px solid var(--line);
      text-align: left;
      vertical-align: top;
    }

    tr:last-child > * {
      border-bottom: 0;
    }
  }
}
</style>
