<script setup lang="ts">
import { formatDuration, spokenDuration } from '~/utils/works'

/**
 * Mini-Player: bleibt unten stehen, solange ein Titel geladen ist und man nicht auf dessen Seite ist,
 * damit man weiter stoebern kann. Er erscheint erst nach einer Nutzeraktion (Play).
 */
const player = usePlayer()
const route = useRoute()

const visible = computed(() => Boolean(player.track.value) && route.path !== player.track.value?.path)
const duration = computed(() => Math.max(1, Math.round(player.duration.value || player.track.value?.durationSeconds || 1)))

function onSeek(event: Event) {
  player.seek(Number((event.target as HTMLInputElement).value))
}
</script>

<template>
  <ClientOnly>
    <section
      v-if="visible && player.track.value"
      class="mini"
      :aria-label="$t('player.mini')"
    >
      <div class="mini__row">
        <span
          class="mini__cover"
          aria-hidden="true"
        >
          <img
            v-if="player.track.value.coverUrl"
            :src="player.track.value.coverUrl"
            alt=""
            width="48"
            height="48"
          >
        </span>
        <div class="mini__title">
          <NuxtLink :to="player.track.value.path">
            {{ player.track.value.title }}
          </NuxtLink>
          <span class="muted">{{ player.track.value.artist }}</span>
        </div>
        <button
          type="button"
          class="mini__play"
          :aria-label="player.playing.value ? $t('player.pause') : $t('player.play')"
          @click="player.toggle()"
        >
          <svg
            v-if="player.playing.value"
            width="20"
            height="20"
            viewBox="0 0 24 24"
            fill="currentColor"
            aria-hidden="true"
          ><path d="M6 5h4v14H6zM14 5h4v14h-4z" /></svg>
          <svg
            v-else
            width="20"
            height="20"
            viewBox="0 0 24 24"
            fill="currentColor"
            aria-hidden="true"
          ><path d="M8 5v14l11-7z" /></svg>
        </button>
        <button
          type="button"
          class="btn btn--outline mini__close"
          :aria-label="$t('player.close')"
          @click="player.stop()"
        >
          <svg
            width="18"
            height="18"
            viewBox="0 0 24 24"
            fill="none"
            stroke="currentColor"
            stroke-width="2"
            stroke-linecap="round"
            aria-hidden="true"
          ><path d="M6 6l12 12M18 6L6 18" /></svg>
        </button>
      </div>
      <div class="mini__seek">
        <span class="mini__time">{{ formatDuration(player.time.value) }}</span>
        <label
          class="visually-hidden"
          for="mini-seek"
        >{{ $t('player.seek') }}</label>
        <input
          id="mini-seek"
          type="range"
          min="0"
          :max="duration"
          step="1"
          :value="Math.min(Math.round(player.time.value), duration)"
          :aria-valuetext="$t('player.position', { position: spokenDuration(player.time.value), total: spokenDuration(duration) })"
          @input="onSeek"
        >
        <span class="mini__time">{{ formatDuration(duration) }}</span>
      </div>
      <p
        v-if="player.failed.value"
        class="mini__error"
        role="alert"
      >
        {{ $t('player.failed') }}
      </p>
    </section>
  </ClientOnly>
</template>

<style lang="scss" scoped>
.mini {
  position: fixed;
  z-index: 20;
  right: var(--space-3);
  bottom: var(--space-3);
  left: var(--space-3);
  display: flex;
  max-width: 560px;
  flex-direction: column;
  gap: var(--space-1);
  margin-inline: auto;
  padding: var(--space-2) var(--space-3) var(--space-1);
  border: 1px solid var(--accent-line);
  border-radius: var(--radius-l);
  background: var(--surface2);
  box-shadow: 0 8px 24px var(--overlay);

  &__row,
  &__seek {
    display: flex;
    align-items: center;
    gap: var(--space-3);
  }

  &__cover {
    display: block;
    flex: none;
    width: 48px;
    height: 48px;
    overflow: hidden;
    border-radius: var(--radius-s);
    background: linear-gradient(135deg, var(--surface), var(--accent-line));

    img {
      display: block;
      width: 100%;
      height: 100%;
      object-fit: cover;
    }
  }

  &__title {
    display: flex;
    min-width: 0;
    flex: 1;
    flex-direction: column;
    line-height: 1.3;

    a {
      overflow: hidden;
      color: var(--text);
      font-weight: 600;
      text-decoration: none;
      text-overflow: ellipsis;
      white-space: nowrap;
    }

    span {
      overflow: hidden;
      font-size: 0.8125rem;
      text-overflow: ellipsis;
      white-space: nowrap;
    }
  }

  &__play {
    display: inline-flex;
    flex: none;
    align-items: center;
    justify-content: center;
    width: var(--tap-target);
    height: var(--tap-target);
    border: 0;
    border-radius: 50%;
    background: var(--accent);
    color: var(--on-accent);
    cursor: pointer;
  }

  &__close {
    flex: none;
    min-width: var(--tap-target);
    padding-inline: 0;
    border-radius: 50%;
  }

  &__seek input {
    flex: 1;
    min-width: 0;
    height: var(--tap-target);
    accent-color: var(--accent);
  }

  &__time {
    min-width: 38px;
    font-size: 0.8125rem;
    font-variant-numeric: tabular-nums;
  }

  &__error {
    margin: 0;
    color: var(--danger-text);
    font-size: 0.875rem;
  }
}
</style>
