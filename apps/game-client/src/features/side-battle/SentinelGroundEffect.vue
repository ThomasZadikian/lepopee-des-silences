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
// Small cuts, not another moving decal: the light travels inside the engraving.
const runes = [17, 29, 42, 56, 70, 83].map((y, index) => ({
  y, width: .43 + index * .15, delay: `${index * 135}ms`,
}));
const fissure = 'M0 5 -.8 15 .5 26 -.35 34 1.15 44 -.95 56 .2 64 -1.05 75 1.08 88 .2 96'
  + ' M-.35 34 -2.25 31 -3.2 22 M1.15 44 2.85 40 4.1 46 M-.95 56 -2 65 -3.85 68'
  + ' M.2 64 1.74 71 3.4 72 M-1.05 75 -2.6 81 -3.15 91';
</script>

<template>
  <g :transform="laneTransform" :data-phase="phase" :data-motion="motion" aria-hidden="true" class="seal-ground">
    <g v-if="phase === 'pending'" class="seal-glyph">
      <path class="seal-field" d="M0 8 2.72 22 3.95 70 0 94 -3.95 70 -2.72 22Z" vector-effect="non-scaling-stroke" />
      <path class="seal-detail" d="M0 14 2.12 25 3.15 69 0 87 -3.15 69 -2.12 25Z M0 20V81" vector-effect="non-scaling-stroke" />
      <path v-for="rune in runes" :key="rune.y" class="seal-rune"
        :d="`M${-rune.width} ${rune.y} 0 ${rune.y - 2} ${rune.width} ${rune.y} 0 ${rune.y + 2}Z`"
        :style="{ '--rune-delay': rune.delay }" vector-effect="non-scaling-stroke" />
      <path v-if="motion" class="seal-charge" d="M0 14 2.12 25 3.15 69 0 87 -3.15 69 -2.12 25Z"
        pathLength="1" vector-effect="non-scaling-stroke" />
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
.seal-field { fill:#2f314f78; stroke:#bca2e2; stroke-width:1.25; }
.seal-detail { fill:none; stroke:#e4c4ef; stroke-width:.8; stroke-linecap:round; opacity:.72; }
.seal-rune { fill:#efc9d1; stroke:#ffd6b9; stroke-width:.65; opacity:.64; }
.seal-glyph { filter:drop-shadow(0 0 3px #a56dca9e); }
.seal-charge { fill:none; stroke:#ffe9ca; stroke-width:1.75; stroke-linecap:round;
  stroke-dasharray:.19 1; opacity:0; filter:drop-shadow(0 0 4px #ffc891); }
.seal-ground[data-motion='true'] .seal-charge { animation:seal-charge 2.7s linear infinite; }
.seal-ground[data-motion='true'] .seal-rune { animation:seal-rune 2.7s var(--rune-delay) ease-out infinite; }
@keyframes seal-charge {
  0% { stroke-dashoffset:.02; opacity:0; }
  13%,62% { opacity:1; }
  84%,100% { stroke-dashoffset:-1; opacity:0; }
}
@keyframes seal-rune {
  0%,7%,45%,100% { opacity:.58; }
  20%,26% { opacity:1; }
}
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
  .seal-ground :is(.seal-charge,.seal-rune), .seal-ground .seal-fracture > path { animation:none !important; }
}
</style>
