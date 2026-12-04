<script setup lang="ts">
import { parseApiError } from '~/utils/api'

/** Einem Kuenstler folgen. Privat: der Kuenstler sieht nicht, wer ihm folgt. Fuer das eigene Profil gibt es keinen Knopf. */
const props = defineProps<{
  username: string
  displayName: string
}>()

const { t } = useI18n()
const route = useRoute()
const auth = useAuth()
const social = useSocial()

const busy = ref(false)
const error = ref<string | null>(null)
const following = computed(() => social.isFollowing(props.username))
const isOwn = computed(() => auth.user.value?.profile?.username.toLowerCase() === props.username.toLowerCase())

if (import.meta.client) {
  watch(() => [auth.ready.value, auth.user.value], () => {
    void social.load()
  }, { immediate: true })
}

async function onClick() {
  busy.value = true
  error.value = null
  try {
    await social.toggleFollow(props.username, props.displayName)
  } catch (e) {
    error.value = parseApiError(e).title ?? t('errors.generic')
  } finally {
    busy.value = false
  }
}
</script>

<template>
  <ClientOnly>
    <div
      v-if="!isOwn"
      class="follow"
    >
      <button
        v-if="auth.user.value"
        type="button"
        class="btn btn--outline"
        :aria-pressed="following"
        :disabled="busy"
        @click="onClick"
      >
        {{ following ? $t('social.following') : $t('social.follow') }}<span class="visually-hidden"> {{ displayName }}</span>
      </button>
      <NuxtLink
        v-else-if="auth.ready.value"
        class="btn btn--outline"
        :to="{ path: '/login', query: { redirect: route.fullPath } }"
      >
        {{ $t('social.signInToFollow') }}
      </NuxtLink>
      <p
        v-if="error"
        class="follow__error"
        role="alert"
      >
        {{ error }}
      </p>
    </div>
  </ClientOnly>
</template>

<style lang="scss" scoped>
.follow {
  display: inline-flex;
  flex-direction: column;
  gap: var(--space-1);

  &__error {
    margin: 0;
    color: var(--danger-text);
    font-size: 0.875rem;
  }
}
</style>
