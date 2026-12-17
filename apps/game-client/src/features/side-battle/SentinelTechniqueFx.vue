<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import type { SentinelSignature } from './hallEnemyEffects';

const props = defineProps<{
  variant: SentinelSignature;
  target: BattleAnchors[string];
  source?: BattleAnchors[string];
  duration: number;
  animated: boolean;
}>();
const plan = computed(() => {
  const who = props.target;
  const x = who.groundX * 10, y = who.feet * 6;
  const depth = Math.max(.74, Math.min(1.32, who.fxScale ?? 1));
  const direction = props.source && props.source.groundX > who.groundX ? -1 : 1;
  return { floor: `translate(${x} ${y}) scale(${depth})`,
    chest: `translate(${who.x * 10} ${(who.y * .42 + who.feet * .58) * 6}) scale(${depth})`,
    direction: `scale(${direction} 1)` };
});
const slabs = [
  { x: -55, y: -3, shape: 'M-19-4-18-32-3-45 19-33 20-7 12 4-9 5Z', face: 'M-18-32 1-27 19-33M1-27 0 3M5-39l5 8-7 4' },
  { x: 54, y: -1, shape: 'M-20-9-17-33 6-43 21-26 19-6 7 6-8 3Z', face: 'M-17-33 0-23 21-26M0-23-1 4M2-27l9-10' },
  { x: -35, y: 13, shape: 'M-15-6-16-18-4-27 16-23 18-9 9 2-7 2Z', face: 'M-16-18 3-13 16-23M3-13 3 2' },
  { x: 37, y: 13, shape: 'M-16-7-17-23 6-30 18-19 17-5 8 3-7 2Z', face: 'M-17-23-2-16 18-19M-2-16-2 2' },
];
const fragments = [
  { x: -31, y: -4, dx: -37, dy: -19 }, { x: -18, y: -2, dx: -32, dy: -35 },
  { x: -4, y: -5, dx: -9, dy: -44 }, { x: 12, y: -4, dx: 18, dy: -31 },
  { x: 26, y: -6, dx: 34, dy: -27 }, { x: 37, y: 4, dx: 40, dy: -12 },
];
</script>

<template>
  <svg class="sentinel-technique" :class="{ 'sentinel-technique--animated': animated }"
    :data-sentinel-technique="variant" :style="{ '--sentinel-beat': `${duration}ms` }"
    viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g class="sentinel-fade">
      <g v-if="variant === 'sentinel-assise'" :transform="plan.floor">
        <ellipse class="sentinel-dais" rx="74" ry="17" />
        <path class="sentinel-floor-line" d="M-65 3-37-12 26-14 65-1 40 14-30 16ZM-32 10-12 1M32 9 14 0" />
        <g v-for="(slab, i) of slabs" :key="i" :transform="`translate(${slab.x} ${slab.y})`">
          <g class="sentinel-rising" :style="{ '--lift-delay': `${i * 43}ms` }">
            <path class="sentinel-stone" :d="slab.shape" />
            <path class="sentinel-vein" :d="slab.face" />
          </g>
        </g>
      </g>
      <template v-else-if="variant === 'sentinel-wave'">
        <g :transform="plan.floor">
          <g :transform="plan.direction">
            <path class="sentinel-wave-tail" d="M-112 6Q-75-18-36-14Q-19-13-3-8-35-9-67 0-92 10-112 6Z" />
            <path class="sentinel-wave-tail" d="M-91 18Q-58 4-24 5Q-4 5 13 10-9 10-33 15-63 25-91 18Z" />
          </g>
          <ellipse class="sentinel-dais sentinel-stopped" rx="67" ry="13" />
        </g>
        <g :transform="plan.chest">
          <g :transform="plan.direction">
            <g class="sentinel-wave-front">
              <path class="sentinel-wave-sheet" d="M-27 41C18 27 16-21-26-45C29-39 64-12 57 16Q12 43-27 41Z" />
              <path class="sentinel-wave-seam" d="M-4 36C36 19 31-20-8-39M13 34C51 19 47-11 20-26M-51-20Q-66-13-60 12" />
              <path class="sentinel-wave-seam sentinel-wave-foot" d="M-58 40Q-10 53 53 38" />
            </g>
          </g>
        </g>
      </template>
      <g v-else :transform="plan.floor">
        <path class="sentinel-floor-line sentinel-broken" d="M-82 6-53-4-38 4-16-9-2 1 11-2 33 7 49 2 76 9M-2 2-17 19-36 22M15-2l14-11 24-2" />
        <g class="sentinel-struck" :transform="plan.direction">
          <path class="sentinel-lintel-streak" d="M-62-78-7-16 30 1 21-25-48-87-26-50Z" />
          <path class="sentinel-stone" d="M-28-18 18-30 47-15 33 2-16 7-35-5Z" />
          <path class="sentinel-vein" d="M-35-5 7-13 47-15M7-13 16 4M5-13l9-8 13-1M-21-16l10 4-3 5" />
        </g>
        <g v-for="(fragment, i) of fragments" :key="i" :transform="`translate(${fragment.x} ${fragment.y})`">
          <path class="sentinel-fragment" d="M-2-4 5-2 3 3-4 2Z"
            :style="{ '--shard-x': `${fragment.dx}px`, '--shard-y': `${fragment.dy}px` }" />
        </g>
      </g>
    </g>
  </svg>
</template>

<style scoped>
.sentinel-technique { position:absolute; inset:0; width:100%; height:100%; overflow:hidden; pointer-events:none; --stone-light:#ffdf9b; --stone-mid:#ae8a66; }
.sentinel-technique[data-sentinel-technique='sentinel-wave'] { --stone-light:#e4d1ff; --stone-mid:#a88bde; }
.sentinel-technique[data-sentinel-technique='sentinel-lintel'] { --stone-light:#ffe2bd; --stone-mid:#d8895c; }
.sentinel-technique path,.sentinel-technique ellipse { vector-effect:non-scaling-stroke; stroke-linecap:round; stroke-linejoin:round; }
.sentinel-dais { fill:color-mix(in srgb,var(--stone-mid) 15%,transparent); stroke:var(--stone-mid); stroke-width:1.55; }
.sentinel-floor-line { fill:none; stroke:var(--stone-light); stroke-width:1.45; }
.sentinel-stone { fill:#574c48; stroke:var(--stone-light); stroke-width:1.8; }
.sentinel-vein { fill:none; stroke:var(--stone-mid); stroke-width:1.5; }
.sentinel-wave-tail,.sentinel-wave-sheet { fill:color-mix(in srgb,var(--stone-mid) 45%,transparent); stroke:var(--stone-mid); stroke-width:1.2; }
.sentinel-wave-seam { fill:none; stroke:var(--stone-light); stroke-width:2.1; }
.sentinel-wave-foot { stroke-dasharray:6 4; }
.sentinel-lintel-streak { fill:#ffab5755; stroke:#ffce90; stroke-width:1.3; }
.sentinel-fragment { fill:var(--stone-light); stroke:var(--stone-mid); stroke-width:.9; }
@media(prefers-reduced-motion:no-preference) {
  .sentinel-technique--animated .sentinel-fade { animation:sentinel-fade var(--sentinel-beat) ease-out both; }
  .sentinel-technique--animated .sentinel-rising { animation:sentinel-rise calc(var(--sentinel-beat) * .54) cubic-bezier(.14,.66,.28,1) var(--lift-delay) both; }
  .sentinel-technique--animated .sentinel-wave-front { animation:sentinel-pressure calc(var(--sentinel-beat) * .72) ease-out both; }
  .sentinel-technique--animated .sentinel-stopped { animation:sentinel-pressure calc(var(--sentinel-beat) * .88) ease-out both; }
  .sentinel-technique--animated .sentinel-struck { animation:sentinel-land calc(var(--sentinel-beat) * .55) ease-out both; }
  .sentinel-technique--animated .sentinel-fragment { animation:sentinel-shard calc(var(--sentinel-beat) * .72) ease-out both; }
}
@keyframes sentinel-fade { 0% { opacity:.62; } 20%,57% { opacity:1; } 100% { opacity:0; } }
@keyframes sentinel-rise { 0% { opacity:0; translate:0 12px; scale:.9 .42; } 80%,100% { opacity:1; translate:0 0; scale:1; } }
@keyframes sentinel-pressure { 0% { opacity:.68; scale:.73 .92; } 36% { opacity:1; scale:1.08 1.02; } 82%,100% { scale:1; } }
@keyframes sentinel-land { 0% { opacity:.7; translate:-9px -16px; } 24% { translate:0 1px; } 52%,100% { opacity:1; translate:0 0; } }
@keyframes sentinel-shard { 0% { opacity:.5; } 20% { opacity:1; } 100% { opacity:0; translate:var(--shard-x) var(--shard-y); } }
</style>
