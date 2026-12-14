<script setup lang="ts">
import { computed } from 'vue';
import type { BattleGroundWave } from './formation';

const props = defineProps<{ geometry: BattleGroundWave; duration: number; animated: boolean }>();
const reduced = typeof window !== 'undefined' && window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
const moving = computed(() => props.animated && !reduced);
const paths = [
  { part: 'rear', css: 'wave-rear' }, { part: 'reflection', css: 'wave-reflection' }, { part: 'curl', css: 'wave-crest' }, { part: 'motes', css: 'wave-motes' },
] as const;
const tracks = computed(() => paths.map(path => ({
  ...path,
  values: props.geometry.frames.map(frame => frame[path.part]).join(';'),
})));
</script>

<template>
  <svg class="ground-wave" :class="{ 'ground-wave--moving': moving }" data-spell-ground-wave
    viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true"
    :style="{ '--wave-duration': `${duration}ms` }">
    <path :d="geometry.origin" class="wave-origin" />
    <g class="wave-still">
      <path v-for="path in paths" :key="path.part" :class="path.css" :d="geometry.still[path.part]" />
    </g>
    <g v-if="moving" class="wave-travel">
      <path v-for="path in tracks" :key="path.part" :class="path.css" :d="geometry.frames[0]?.[path.part]">
        <animate attributeName="d" :dur="`${duration}ms`" :values="path.values" begin="0s" fill="freeze" />
      </path>
    </g>
  </svg>
</template>

<style scoped>
.ground-wave { position:absolute; inset:0; width:100%; height:100%; overflow:hidden; pointer-events:none; }
.ground-wave path { vector-effect:non-scaling-stroke; stroke-linejoin:round; }
.wave-origin { fill:#68dca332; stroke:#b6ffd1; stroke-width:1.55; }
.wave-rear { fill:none; stroke:#7ddba1; stroke-width:1.25; opacity:.5; }
.wave-reflection { fill:none; stroke:#7df6ac; stroke-width:3.75; opacity:.36; }
.wave-crest { fill:#7df2ac42; stroke:#b9ffcf; stroke-width:1.85; filter:drop-shadow(0 1px 5px #3dcf8b); }
.wave-motes { fill:#d3ffe1; opacity:.7; }
.wave-still { opacity:.62; }
@media (prefers-reduced-motion:no-preference) {
  .ground-wave--moving .wave-still { display:none; }
  .wave-travel { animation:wave-travel var(--wave-duration) linear both; }
  .ground-wave--moving .wave-origin { animation:wave-origin var(--wave-duration) ease-out both; }
}
@media (prefers-reduced-motion:reduce) { .wave-travel { display:none; } }
@keyframes wave-travel { 0% { opacity:0; } 14%,66% { opacity:.95; } 100% { opacity:0; } }
@keyframes wave-origin { 0% { opacity:.22; } 22% { opacity:1; } 100% { opacity:0; } }
</style>
