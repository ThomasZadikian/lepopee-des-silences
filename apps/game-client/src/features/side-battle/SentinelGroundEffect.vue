<script setup lang="ts">
import { computed } from 'vue';
import { sentinelFractureMs } from './poses';

type Point = { x: number; y: number };
const props = defineProps<{
  lane: { far: Point; near: Point };
  phase: 'pending' | 'fracture';
  pendingPath?: string;
  motion: boolean;
}>();

// The SVG's longitudinal axis follows the existing floor lane (0 far, 100 near).
// Stretch only that axis so the glyph and fracture stay grounded in either renderer.
const laneTransform = computed(() => {
  const { far, near } = props.lane;
  const dx = (near.x - far.x) / 100;
  const dy = (near.y - far.y) / 100;
  return `matrix(1 0 ${dx} ${dy} ${far.x} ${far.y})`;
});
const fissure = 'M0 5 -.8 15 .5 26 -.35 34 1.15 44 -.95 56 .2 64 -1.05 75 1.08 88 .2 96'
  + ' M-.35 34 -2.25 31 -3.2 22 M1.15 44 2.85 40 4.1 46 M-.95 56 -2 65 -3.85 68'
  + ' M.2 64 1.74 71 3.4 72 M-1.05 75 -2.6 81 -3.15 91';
</script>

<template>
  <g :transform="phase === 'fracture' ? laneTransform : undefined" :data-phase="phase" :data-motion="motion" aria-hidden="true" class="seal-ground">
    <g v-if="phase === 'pending'" class="seal-pending">
      <path v-if="motion" :d="pendingPath" class="seal-pending-halo" vector-effect="non-scaling-stroke" />
      <path :d="pendingPath" class="seal-pending-edge" vector-effect="non-scaling-stroke" />
      <path :d="pendingPath" class="seal-pending-line" vector-effect="non-scaling-stroke" />
    </g>
    <g v-else class="seal-fracture" :style="{ '--fracture-duration': `${sentinelFractureMs}ms` }">
      <path :d="fissure" class="seal-crack-shadow" pathLength="1" vector-effect="non-scaling-stroke" />
      <path :d="fissure" class="seal-crack" pathLength="1" vector-effect="non-scaling-stroke" />
      <path class="seal-embers" d="M-1.6 19l.3 -2 .32 2-.32 2ZM1.25 31l.38 -2.35 .4 2.35-.4 2.35ZM-2.25 49l.48 -2.2 .45 2.2-.45 2.2ZM1.5 68l.55 -2.1 .54 2.1-.54 2.1ZM-2 79l.65 -1.9 .67 1.9-.67 1.9ZM1.35 90l.72 -1.75 .7 1.75-.7 1.75Z" />
    </g>
  </g>
</template>

<style scoped>
.seal-ground { pointer-events:none; }
.seal-pending path { fill:none; stroke-linecap:round; stroke-linejoin:round; }
.seal-pending-halo { stroke:#c788ff; stroke-width:5.5; opacity:.18; filter:blur(.8px); }
.seal-pending-edge { stroke:#2a172e; stroke-width:2.9; opacity:.86; }
.seal-pending-line { stroke:#ffd6aa; stroke-width:1.35; opacity:.74; }
.seal-ground[data-motion='true'] :is(.seal-pending-halo,.seal-pending-line) { animation:seal-fissure-pulse 2.55s ease-in-out infinite; }
@keyframes seal-fissure-pulse { 0%,100% { opacity:.52; } 50% { opacity:.90; } }
.seal-ground[data-motion='true'] .seal-pending-halo { animation-name:seal-fissure-halo; }
@keyframes seal-fissure-halo { 0%,100% { opacity:.1; } 50% { opacity:.28; } }
.seal-crack-shadow,.seal-crack { fill:none; stroke-linecap:round; stroke-linejoin:round; }
.seal-crack-shadow { stroke:#200d1d; stroke-width:5.5; }
.seal-crack { stroke:#ffce91; stroke-width:2.4; filter:drop-shadow(0 0 4px #ff8c56); }

.seal-embers { fill:#ffe4a7; opacity:.72; }
.seal-ground[data-motion='true'] .seal-fracture :is(.seal-crack,.seal-crack-shadow) {
  stroke-dasharray:1; animation:seal-break var(--fracture-duration) cubic-bezier(.15,.55,.3,1) both;
}
.seal-ground[data-motion='true'] .seal-embers { animation:seal-embers var(--fracture-duration) ease-out both; }
@keyframes seal-embers { 0% { opacity:0; } 32%,63% { opacity:.9; } 100% { opacity:0; } }
@keyframes seal-break {
  0% { stroke-dashoffset:.85; opacity:.72; }
  35% { stroke-dashoffset:0; opacity:1; }
  72% { stroke-dashoffset:0; opacity:.9; }
  100% { stroke-dashoffset:0; opacity:.58; }
}
@media (prefers-reduced-motion: reduce) {
  .seal-ground :is(.seal-pending-halo,.seal-pending-line), .seal-ground .seal-fracture > path { animation:none !important; }
}
</style>
