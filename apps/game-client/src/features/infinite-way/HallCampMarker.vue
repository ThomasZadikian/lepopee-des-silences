<script setup lang="ts">
defineProps<{ motion: boolean }>();
</script>

<template>
    <svg class="hall-camp-marker" :class="{ 'camp-marker--alive': motion }" viewBox="0 0 106 76" aria-hidden="true">
      <ellipse cx="53" cy="64" rx="49" ry="9" fill="#1b121d" opacity=".8" />
      <ellipse class="camp-marker__glow" cx="52" cy="53" rx="37" ry="18" fill="#ed9849" opacity=".21" />
      <g fill="#855b49" stroke="#d3a379" stroke-width="1.2">
        <path d="m18 60 5-9 12-1 7 9-7 6-12-1Z M34 64l6-8 12 1 4 8-7 5-12-1Z
          M53 66l6-8 13-1 4 6-5 7-14 1Z M72 61l7-9 10 2 3 6-7 6-9 0Z" />
      </g>
      <path d="m35 53 4-5 30 9-4 5Z m4 5-2-5 29-8 4 5Z" fill="#754434" stroke="#dd9c65" stroke-width="1.2"/>
      <g class="camp-marker__flame">
        <path d="M37 48c-4-10 5-19 9-25-1 8 4 10 6 13 4-9 7-15 4-26 10 8 17 20 15 31-1 9-9 14-18 15-8 0-13-2-16-8Z"
          fill="#ef9749" stroke="#ffcb80" stroke-width="1.3"/>
        <path d="M49 49c-2-5 3-10 5-13 0 5 4 6 5 7 2-3 3-6 3-9 6 11 0 18-6 18-4 0-6-1-7-3Z" fill="#fff1bc"/>
      </g>
      <path d="M35 21l2-4m34 7 2-3m-7-10 1-3" stroke="#ffd99b" stroke-width="2" stroke-linecap="round"/>
    </svg>
</template>

<style scoped>
.camp-marker--alive .camp-marker__flame { transform-origin: 50% 70%; animation: camp-flame 1.65s ease-in-out infinite alternate; }
.camp-marker--alive .camp-marker__glow { animation: camp-glow 1.65s ease-in-out infinite alternate; }
@keyframes camp-flame { from { transform: scale(.94,.9) rotate(-4deg); } to { transform: scale(1.04,1.05) rotate(3deg); } }
@keyframes camp-glow { from { opacity: .16; } to { opacity: .34; } }
@media (prefers-reduced-motion: reduce) { .hall-camp-marker * { animation: none; } }
</style>
