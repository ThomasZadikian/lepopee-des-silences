<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import type { PeriodicSignature } from './periodicSignatureFx';
const props = defineProps<{
  variant: PeriodicSignature['variant'];
  offset: number;
  point: BattleAnchors[string];
  duration: number;
  animated: boolean;
}>();
const projection = computed(() => {
  const scale = Math.max(.74, Math.min(1.3, props.point.fxScale ?? 1));
  return `translate(${props.point.groundX * 10 + props.offset * 32 * scale} ${props.point.feet * 6}) scale(${scale})`;
});
const healing = computed(() => props.variant.endsWith('-heal'));
</script>

<template>
  <svg class="periodic-fx" :class="{ 'periodic-fx--animated': animated }" :data-periodic-fx="variant"
    :style="{ '--periodic-ms': `${duration}ms` }" viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g :transform="projection">
      <g class="tick-halo">
        <ellipse rx="17" ry="5" />
      </g>
      <g class="tick-sign">
        <path v-if="variant === 'blue-fire'" class="tick-shape" d="M-9-5Q-16-16-5-25Q-7-17-1-15Q3-24 0-34Q14-23 13-13Q11-4 3-3Z" />
        <path v-else-if="healing" class="tick-shape" d="M0-3Q-3-15-16-18Q-16-7-3-6M0-4Q2-18 15-24Q17-13 3-7M0-4Q1-22-5-29" />
        <path v-else class="tick-shape" d="M-14-14-5-17-3-27 4-18 14-21 7-11 13-5 3-8-4 0-5-8-15-5Z" />
        <path class="tick-specks" d="M-17-23l-3-4m39 11 3-3M5-37l1-4" />
      </g>
    </g>
  </svg>
</template>

<style scoped>
.periodic-fx { position:absolute; inset:0; width:100%; height:100%; pointer-events:none; --tick-tint:#d7ad65; --tick-light:#ffebbe; }
.periodic-fx[data-periodic-fx=blue-fire] { --tick-tint:#598ee8; --tick-light:#c2eeff; }
.periodic-fx[data-periodic-fx=compassion-heal] { --tick-tint:#66bd9b; --tick-light:#d9ffdc; }
.periodic-fx[data-periodic-fx=compassion-burn] { --tick-tint:#ac6088; --tick-light:#ffc9df; }
.periodic-fx :is(path,ellipse) { stroke-linecap:round; stroke-linejoin:round; vector-effect:non-scaling-stroke; }
.tick-halo ellipse { fill:color-mix(in srgb,var(--tick-tint) 25%,transparent); stroke:var(--tick-tint); stroke-width:1.2; }
.tick-shape { fill:color-mix(in srgb,var(--tick-tint) 68%,transparent); stroke:var(--tick-light); stroke-width:1.5; }
.tick-specks { fill:none; stroke:var(--tick-light); stroke-width:1; }
@media(prefers-reduced-motion:no-preference) {
  .periodic-fx--animated .tick-sign { animation:tick-rise var(--periodic-ms) ease-out both; }
  .periodic-fx--animated .tick-halo { animation:tick-open var(--periodic-ms) ease-out both; }
}
@keyframes tick-rise { 0% { opacity:0; translate:0 6px; scale:.76; } 23%,46% { opacity:1; } 100% { opacity:0; translate:0 -17px; scale:1; } }
@keyframes tick-open { 0% { opacity:0; scale:.65; } 25% { opacity:.9; } 100% { opacity:0; scale:1.22; } }
</style>
