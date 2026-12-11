<script setup lang="ts">
import { trackFromSummary } from '~/utils/player'
import { formatDuration, type DiscoverWork, type WorkSummary } from '~/utils/works'

/** Preview button for audio works in lists. Sits next to the link of the tile (never inside it) and starts only after a click. */
const props = defineProps<{
  work: WorkSummary | DiscoverWork
  artist: string
  path: string
}>()

const player = usePlayer()
const track = computed(() => trackFromSummary(props.work, props.artist, props.path))
const playing = computed(() => player.isCurrent(props.work.id) && player.playing.value)

function onClick() {
  if (track.value) {
    void player.toggle(track.value)
  }
}
</script>

<template>
  <button
    v-if="track"
    type="button"
    class="play-button"
    :aria-label="playing ? $t('player.pauseWork', { title: work.title }) : $t('player.playWork', { title: work.title })"
    @click="onClick"
  >
    <svg
      v-if="playing"
      width="18"
      height="18"
      viewBox="0 0 24 24"
      fill="currentColor"
      aria-hidden="true"
    ><path d="M6 5h4v14H6zM14 5h4v14h-4z" /></svg>
    <svg
      v-else
      width="18"
      height="18"
      viewBox="0 0 24 24"
      fill="currentColor"
      aria-hidden="true"
    ><path d="M8 5v14l11-7z" /></svg>
    <span class="play-button__time">{{ formatDuration(work.audio?.durationSeconds ?? 0) }}</span>
  </button>
</template>

<style lang="scss" scoped>
.play-button {
  display: inline-flex;
  align-items: center;
  gap: var(--space-2);
  min-height: var(--tap-target);
  padding-inline: var(--space-4);
  border: 0;
  border-radius: 999px;
  background: var(--accent);
  color: var(--on-accent);
  font: inherit;
  font-size: 0.875rem;
  font-weight: 600;
  cursor: pointer;

  &:hover {
    filter: brightness(1.1);
  }

  &:focus-visible {
    outline: 2px solid var(--accent-text);
    outline-offset: 2px;
  }

  &__time {
    font-variant-numeric: tabular-nums;
  }
}
</style>
