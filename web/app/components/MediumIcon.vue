<script setup lang="ts">
// Symbol (Strichzeichnung, 24x24) fuer ein Medium. Rein dekorativ: der Name steht immer daneben.
defineProps<{ slug: string }>()

const icons: Record<string, string> = {
  all: 'M4 4h6v6H4zM14 4h6v6h-6zM4 14h6v6H4zM14 14h6v6h-6z',
  'music-audio': 'M9 18V5l11-2v13M9 18a3 3 0 11-6 0 3 3 0 016 0zM20 16a3 3 0 11-6 0 3 3 0 016 0z',
  'traditional-art': 'M18 3l3 3-9 9-4 1 1-4zM7 17c0 2-1 3-4 4 3 0 6 0 7-3',
  'digital-art': 'M3 5h18v11H3zM8 20h8M12 16v4',
  photography: 'M4 8h3l2-3h6l2 3h3v11H4zM12 17a4 4 0 100-8 4 4 0 000 8z',
  'cgi-3d': 'M12 3l8 4.5v9L12 21l-8-4.5v-9zM12 12l8-4.5M12 12v9M12 12L4 7.5',
  'motion-video': 'M3 5h18v14H3zM10 9l5 3-5 3z',
  'graphic-design': 'M3 11l4-7 4 7zM15 13h6v6h-6z',
  architecture: 'M4 21V8l8-5 8 5v13M9 21v-6h6v6M4 21h16',
  writing: 'M5 3h10l4 4v14H5zM8 12h8M8 16h6'
}
</script>

<template>
  <svg
    viewBox="0 0 24 24"
    fill="none"
    stroke="currentColor"
    stroke-width="1.8"
    stroke-linecap="round"
    stroke-linejoin="round"
    aria-hidden="true"
  >
    <path :d="icons[slug] ?? icons.all" />
  </svg>
</template>
