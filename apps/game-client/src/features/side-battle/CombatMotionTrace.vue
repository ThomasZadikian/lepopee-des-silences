<script setup lang="ts">
import { computed } from 'vue';
import { motionDuration } from './poses';
import type { CombatMotion } from './battle';

type Point = { x: number; y: number };
const props = defineProps<{
  motion: CombatMotion;
  durationMs?: number;
  source: Point;
  target: Point;
  animated: boolean;
  side: 'ally' | 'enemy';
}>();

// Small procedural glyphs carry the weapon shape in both WebGL and fallback.
const tracery = {
  fist: { color: '#ffe6ad', paths: ['M-19 0h8M11 0h8M0-19v8M0 11v8M-13-13l5 5m16 16l5 5m0-26l-5 5M-8 8l-5 5', 'M-8-3 0-8l8 5-2 8-7 4-6-4Z'] },
  claw: { color: '#ffb2a1', paths: ['M-19-2Q-8-14 3-16T19-13M-18 7Q-5-7 6-7l13 3M-14 16Q-2 3 12 3l8 4'] },
  sword: { color: '#ffe6ba', paths: ['M-20 14Q-2 8 19-17Q10 10-20 14Z', 'M-19 17Q4 17 20-10'] },
  flurry: { color: '#bff4da', paths: ['M-19 14Q-2 8 19-17Q10 10-19 14Z', 'M-16 17Q4 17 20-10M-19 7q8-1 16-9'] },
  dagger: { color: '#ffdbb4', paths: ['M-17 10Q-3 7 11-11Q4 8-17 10Z', 'M-11-8Q3-2 17 13Q-1 6-11-8Z'] },
  spear: { color: '#bdf4e6', paths: ['M-22 0h41m-9-5 10 5-10 5', 'M-15-6h17M-17 6h16'] },
  greatsword: { color: '#fff2c7', paths: ['M-22 12Q-15-17 21-15Q3-10-10 4Z', 'M-22 17Q-5 13 13-9', 'M-14 19Q4 18 19-2'] },
  bow: { color: '#eaf2b2', paths: ['M-18 0h35m-7-5 8 5-8 5', 'M-18 0l-5-4m5 4l-5 4'] },
  crossbow: { color: '#dbedff', paths: ['M-10 0h21m-5-4 9 4-9 4Z', 'M-20-5h7m-9 5h8m-6 5h7'] },
  staff: { color: '#acdbe3', paths: ['M-21 7Q-16-16 5-17Q17-17 18-5Q17 5 7 5', 'M-9 13Q6 21 18 7', 'M1-9 5-13l4 4-4 4Z'] },
  sceptre: { color: '#ffe2a3', paths: ['M-19 18 2-2M-2-9 4-17 12-10 5-1Z', 'M-15-6Q-9-14-2-13M13-1q6 4 6 10'] },
  hammer: { color: '#ffba9a', paths: ['M0-21v12m-5 7 5 5 5-5M-8-1H8v7H-8Z', 'M-20 15h13l5-6 4 6h18', 'm-16 11 5-5m21 0 5 5'] },
  grimoire: { color: '#e5c4ff', paths: ['M0-7q-8-5-17-2V5Q-8 3 0 9Q8 3 17 5V-9Q8-12 0-7v16', 'M-12 15q12 4 24 0M-5-17l5-4 5 4-5 4Z'] },
  magic: { color: '#d8b8ff', paths: ['M0-20 4-5l14 5L4 5 0 20-4 5-14 0l14-5Z', 'M-21-9l3 3m39 12l-3 3'] },
  guard: { color: '#c4f6df', paths: ['M0-18 16-12v11q0 11-16 20-16-9-16-20v-11Z', 'M0-11v20m-7-12h14', 'M-21-12q-4 14 2 23m40-23q4 14-2 23'] },
  leap: { color: '#ffd796', paths: ['M-23 13Q-10-12 21-10M-19 17Q-5-7 11-5M13-15l8 5-7 7', 'M10 10h14m-7-7v14'] },
  riposte: { color: '#ccf5d9', paths: ['M-18 10-6 2l-5-5 24-11-8 10 7 4-14 8 3 5Z', 'M-21 16Q-4 20 24-13', 'M-10 20Q7 17 21 4'] },
  spin: { color: '#f1bbff', paths: ['M-20 1c2-13 34-18 40-3S1 14-13 10l-7-9 10 0'] },
  'spin-hit': { color: '#db8dfb', paths: ['M-23 2C-16-13 19-17 22-4S-6 15-16 9l-7-7'] },
  'spin-last': { color: '#ffe2ff', paths: ['M-24 2C-16-18 21-16 23-5S-11 17-17 9l-7-7', 'M-17 19Q2 20 18 7'] },
  quake: { color: '#d89bff', paths: [] },
  'back-jump': { color: '#d89bff', paths: [] },
  'butler-bow': { color: '#e9bea2', paths: ['M-20 1Q0-13 20 1M-15 9Q0 16 15 9', 'M-14-10l2 5m26-5-2 5'] },
  'butler-tea': { color: '#f5cb92', paths: ['M-13 1h20l-3 10H-9Z M7 2q10-2 7 3q-1 3-8 3 M-17 14h30', 'M-7-3q4-3 1-7m7 7q4-3 1-9'] },
  summon: { color: '#e5afff', paths: ['M-21 7 0-19 21 7 0 17Z', 'M-12 5 0-10 12 5 0 12Z'] },
  generic: { color: '#ffe6bd', paths: ['M0-16v8m0 16v8m-16-16h8m16 0h8', 'M0-7 6 0 0 7l-6-7Z'] },
} satisfies Record<CombatMotion, { color: string; paths: string[] }>;

const shape = computed(() => Object.hasOwn(tracery, props.motion) ? tracery[props.motion] : tracery.generic);
const projectile = computed(() => props.motion === 'bow' || props.motion === 'crossbow');
const targetStyle = computed(() => ({
  left: `${props.target.x}%`, top: `${props.target.y}%`,
  '--start-x': `${props.source.x - props.target.x}vw`,
  '--start-y': `${props.source.y - props.target.y}vh`,
  '--angle': `${Math.atan2(props.target.y - props.source.y, props.target.x - props.source.x)}rad`,
  '--motion-colour': shape.value.color,
  '--motion-duration': `${props.durationMs ?? motionDuration(props.motion)}ms`,
}));
</script>

<template>
  <div class="motion-trace" :class="{ animated, projectile, 'is-guard': motion === 'guard' }"
    :data-motion="motion" :data-side="side" :style="targetStyle" aria-hidden="true">
    <svg viewBox="-28 -26 56 52">
      <g>
        <path v-for="path in shape.paths" :key="path" :d="path" />
      </g>
    </svg>
  </div>
</template>

<style scoped>
.motion-trace {
  position: absolute; z-index: 8; width: clamp(44px, 6vw, 104px); transform: translate(-50%, -50%);
  color: var(--motion-colour); pointer-events: none; opacity: .8;
}
svg { display: block; width: 100%; overflow: visible; filter: drop-shadow(0 1px 5px #061826); }
path { fill: none; stroke: currentColor; stroke-width: 1.65; stroke-linecap: round; stroke-linejoin: round; }
.motion-trace:not(.projectile)[data-side="enemy"] g { scale: -1 1; }
.animated { animation: motion-mark var(--motion-duration) ease-out both; }
.is-guard.animated { animation: motion-ward var(--motion-duration) ease-out both; }
.projectile svg { rotate: var(--angle); }
.projectile.animated { animation: motion-shot var(--motion-duration) linear both; }
@keyframes motion-mark {
  0%, 30% { opacity: 0; scale: .58; }
  54% { opacity: 1; scale: 1; }
  73% { opacity: .72; scale: 1.08; }
  100% { opacity: 0; scale: 1.14; }
}
@keyframes motion-ward {
  0% { opacity: 0; scale: .68; } 36% { opacity: 1; scale: 1; } 65% { opacity: .85; } 100% { opacity: 0; }
}
@keyframes motion-shot {
  0%, 22% { translate: var(--start-x) var(--start-y); opacity: 0; }
  30% { opacity: .85; } 54% { opacity: 1; translate: 0 0; } 100% { opacity: 0; translate: 0 0; }
}
@media (prefers-reduced-motion: reduce) { .motion-trace { animation: none; } }
</style>
