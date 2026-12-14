<script setup lang="ts">
import { computed } from 'vue';
import { sentinelFractureMs } from './poses';

type Point = { x: number; y: number };
const props = defineProps<{
  lane: { far: Point; near: Point };
  phase: 'pending' | 'fracture';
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
  <g :transform="laneTransform" :data-phase="phase" :data-motion="motion" aria-hidden="true" class="seal-ground">
    <g v-if="phase === 'pending'" class="seal-glyph">
      <path class="seal-field" d="M0 8 2.72 22 3.95 70 0 94 -3.95 70 -2.72 22Z" vector-effect="non-scaling-stroke" />
      <path class="seal-detail" d="M0 20 1.96 33 2.67 63 0 82 -2.67 63 -1.96 33Z M0 39 1.2 51 0 66 -1.2 51Z M-1.77 20 -2.72 22 -2.98 33 M1.77 20 2.72 22 2.98 33 M-3.54 59 -3.95 70 -2.92 77 M3.54 59 3.95 70 2.92 77" vector-effect="non-scaling-stroke" />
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
.seal-field { fill:#58231e63; stroke:#e9a96f; stroke-width:1.55; }
.seal-detail { fill:none; stroke:#ffd798; stroke-width:1.3; stroke-linecap:round; opacity:.87; }
.seal-glyph { filter:drop-shadow(0 0 3px #a74727b5); }
.seal-crack-shadow,.seal-crack { fill:none; stroke-linecap:round; stroke-linejoin:round; }
.seal-crack-shadow { stroke:#200d1d; stroke-width:5.5; }
.seal-crack { stroke:#ffce91; stroke-width:2.4; filter:drop-shadow(0 0 4px #ff8c56); }

.seal-embers { fill:#ffe4a7; opacity:.72; }
.seal-ground[data-motion='true'] .seal-glyph { animation:seal-tremor 1.75s ease-in-out infinite; }
.seal-ground[data-motion='true'] .seal-fracture :is(.seal-crack,.seal-crack-shadow) {
  stroke-dasharray:1; animation:seal-break var(--fracture-duration) cubic-bezier(.15,.55,.3,1) both;
}
@keyframes seal-tremor {
  0%, 74%, 100% { transform:translateX(0); opacity:.91; }
  79% { transform:translateX(-.13px); opacity:1; }
  85% { transform:translateX(.11px); opacity:.96; }
  90% { transform:translateX(-.07px); }
  96% { transform:translateX(.035px); }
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
  .seal-ground .seal-glyph, .seal-ground .seal-fracture > path { animation:none !important; }
}
</style>
