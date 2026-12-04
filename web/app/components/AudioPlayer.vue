<script setup lang="ts">
import { PLAYBACK_RATES, type PlayerTrack } from '~/utils/player'
import { formatDuration, spokenDuration } from '~/utils/works'

/**
 * Barrierefreier Audio-Player: alles per Tastatur und Screenreader bedienbar, nichts startet von selbst.
 * Er steuert den globalen Player (usePlayer), damit die Musik beim Navigieren im Mini-Player weiterlaeuft.
 */
const props = defineProps<{
  track: PlayerTrack
}>()

const player = usePlayer()

const current = computed(() => player.isCurrent(props.track.id))
const playing = computed(() => current.value && player.playing.value)
const time = computed(() => (current.value ? player.time.value : 0))
const duration = computed(() => Math.max(1, Math.round(current.value ? (player.duration.value || props.track.durationSeconds) : props.track.durationSeconds)))
const failed = computed(() => current.value && player.failed.value)

async function ensureLoaded() {
  if (!current.value) {
    player.load(props.track)
  }
}

async function toggle() {
  await player.toggle(props.track)
}

async function onSeek(event: Event) {
  await ensureLoaded()
  player.seek(Number((event.target as HTMLInputElement).value))
}

async function skip(delta: number) {
  await ensureLoaded()
  player.skip(delta)
}

function onKeydown(event: KeyboardEvent) {
  // Leertaste schaltet ab, wenn der Fokus nicht auf einem Bedienelement liegt, das sie selbst braucht.
  const target = event.target as HTMLElement
  if (event.key === ' ' && !['BUTTON', 'SELECT', 'INPUT'].includes(target.tagName)) {
    event.preventDefault()
    void toggle()
  }
}

function onVolume(event: Event) {
  player.setVolume(Number((event.target as HTMLInputElement).value) / 100)
}

function onRate(event: Event) {
  player.setRate(Number((event.target as HTMLSelectElement).value))
}
</script>

<template>
  <section
    class="player card"
    tabindex="-1"
    :aria-label="$t('player.label', { title: track.title })"
    @keydown="onKeydown"
  >
    <div class="player__seek">
      <span class="player__time">{{ formatDuration(time) }}</span>
      <label
        class="visually-hidden"
        :for="`seek-${track.id}`"
      >{{ $t('player.seek') }}</label>
      <input
        :id="`seek-${track.id}`"
        class="player__range"
        type="range"
        min="0"
        :max="duration"
        step="1"
        :value="Math.min(Math.round(time), duration)"
        :aria-valuetext="$t('player.position', { position: spokenDuration(time), total: spokenDuration(duration) })"
        @input="onSeek"
      >
      <span class="player__time player__time--end">{{ formatDuration(duration) }}</span>
    </div>

    <div class="player__controls">
      <div
        class="player__transport"
        role="group"
        :aria-label="$t('player.playback')"
      >
        <button
          type="button"
          class="btn btn--outline player__skip"
          :aria-label="$t('player.back')"
          @click="skip(-10)"
        >
          −10 s
        </button>
        <button
          type="button"
          class="player__play"
          :aria-label="playing ? $t('player.pause') : $t('player.play')"
          @click="toggle"
        >
          <svg
            v-if="playing"
            width="24"
            height="24"
            viewBox="0 0 24 24"
            fill="currentColor"
            aria-hidden="true"
          ><path d="M6 5h4v14H6zM14 5h4v14h-4z" /></svg>
          <svg
            v-else
            width="24"
            height="24"
            viewBox="0 0 24 24"
            fill="currentColor"
            aria-hidden="true"
          ><path d="M8 5v14l11-7z" /></svg>
        </button>
        <button
          type="button"
          class="btn btn--outline player__skip"
          :aria-label="$t('player.forward')"
          @click="skip(10)"
        >
          +10 s
        </button>
      </div>

      <div class="player__options">
        <div class="player__volume">
          <button
            type="button"
            class="btn btn--outline player__icon"
            :aria-pressed="player.muted.value"
            :aria-label="$t('player.mute')"
            @click="player.setMuted(!player.muted.value)"
          >
            <svg
              width="20"
              height="20"
              viewBox="0 0 24 24"
              fill="currentColor"
              aria-hidden="true"
            >
              <path d="M3 10v4h4l5 4V6L7 10z" />
              <path
                v-if="!player.muted.value"
                d="M16 8.5a5 5 0 010 7l-1.4-1.4a3 3 0 000-4.2z"
              />
            </svg>
          </button>
          <label
            class="visually-hidden"
            :for="`volume-${track.id}`"
          >{{ $t('player.volume') }}</label>
          <input
            :id="`volume-${track.id}`"
            class="player__range player__range--volume"
            type="range"
            min="0"
            max="100"
            step="5"
            :value="Math.round(player.volume.value * 100)"
            @input="onVolume"
          >
        </div>
        <div class="player__rate">
          <label :for="`rate-${track.id}`">{{ $t('player.speed') }}</label>
          <select
            :id="`rate-${track.id}`"
            class="input"
            :value="player.rate.value"
            @change="onRate"
          >
            <option
              v-for="rate in PLAYBACK_RATES"
              :key="rate"
              :value="rate"
            >
              {{ rate }}×
            </option>
          </select>
        </div>
      </div>
    </div>

    <p
      v-if="failed"
      class="player__error"
      role="alert"
    >
      {{ $t('player.failed') }}
    </p>
    <p class="hint">
      {{ $t('player.hint') }}
    </p>
  </section>
</template>

<style lang="scss" scoped>
.player {
  display: flex;
  flex-direction: column;
  gap: var(--space-4);
  padding: var(--space-5);

  &__seek {
    display: flex;
    align-items: center;
    gap: var(--space-4);
  }

  &__time {
    min-width: 44px;
    font-size: 0.875rem;
    font-variant-numeric: tabular-nums;

    &--end {
      text-align: right;
    }
  }

  &__range {
    flex: 1;
    min-width: 0;
    height: var(--tap-target);
    accent-color: var(--accent);

    &--volume {
      flex: none;
      width: 120px;
    }
  }

  &__controls {
    display: flex;
    flex-wrap: wrap;
    align-items: center;
    justify-content: space-between;
    gap: var(--space-4);
  }

  &__transport,
  &__options,
  &__volume,
  &__rate {
    display: flex;
    align-items: center;
    gap: var(--space-2);
  }

  &__options {
    flex-wrap: wrap;
    gap: var(--space-4);
  }

  &__rate label {
    font-size: 0.875rem;
    font-weight: 600;
  }

  &__skip {
    border-radius: 22px;
    padding-inline: var(--space-3);
  }

  &__icon {
    min-width: var(--tap-target);
    padding-inline: 0;
  }

  &__play {
    display: inline-flex;
    align-items: center;
    justify-content: center;
    width: 56px;
    height: 56px;
    border: 0;
    border-radius: 50%;
    background: var(--accent);
    color: var(--on-accent);
    cursor: pointer;

    &:hover {
      filter: brightness(1.1);
    }

    &:focus-visible {
      outline: 2px solid var(--accent-text);
      outline-offset: 3px;
    }
  }

  &__error {
    margin: 0;
    color: var(--danger-text);
    font-weight: 600;
  }

  .hint {
    margin: 0;
    color: var(--muted);
    font-size: 0.8125rem;
  }
}
</style>
