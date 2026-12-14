<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import type { SupportSignature } from './supportSignatures';

const props = defineProps<{
  variant: SupportSignature;
  target: BattleAnchors[string];
  source?: BattleAnchors[string];
  duration: number;
  animated: boolean;
}>();

const art = computed(() => {
  const { target, source } = props;
  const x = target.groundX * 10, y = target.feet * 6;
  const depth = Math.max(.74, Math.min(1.32, target.fxScale ?? 1));
  const direction = source && source.groundX > target.groundX ? -1 : 1;
  let thread: string | undefined;
  if (source && Math.abs(source.groundX - target.groundX) > 4) {
    const sx = source.groundX * 10, sy = source.feet * 6;
    thread = `M${sx} ${sy}Q${(sx + x) / 2} ${(sy + y) / 2 + 11} ${x} ${y}`;
  }
  return { floor: `translate(${x} ${y}) scale(${depth})`,
    impact: `translate(${target.x * 10} ${(target.y * .32 + target.feet * .68) * 6}) scale(${depth})`,
    direction: `scale(${direction} 1)`, thread };
});
const motes = [
  { x: -40, y: -11, dy: -16 }, { x: -29, y: -24, dy: -30 }, { x: -12, y: -36, dy: -38 },
  { x: 13, y: -31, dy: -32 }, { x: 35, y: -13, dy: -26 }, { x: 47, y: 1, dy: -12 },
];
</script>

<template>
  <svg class="support-fx" :class="{ 'support-fx--animated': animated }" :data-support-fx="variant"
    :style="{ '--support-time': `${duration}ms` }" viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g class="support-envelope">
      <path v-if="art.thread" :d="art.thread" pathLength="1" class="support-thread" />
      <g v-if="variant === 'arrival'" :transform="art.floor">
        <ellipse rx="64" ry="15" class="support-floor" />
        <path class="support-arches" d="M-53 1v-37q0-30 30-42l23-9 23 9q30 12 30 42V1M-42-3v-33q0-27 28-37l14-5 14 5q28 10 28 37v33" />
        <g class="support-threshold">
          <path d="M-49 2-25-10h50L49 2 25 15h-50Z" />
          <path d="M-34 2h68M0-9v24M-47-10v12M47-10v12" />
        </g>
      </g>
      <g v-else-if="variant === 'alert-guard' || variant === 'alert-weakened'" :transform="art.floor">
        <ellipse class="support-floor" rx="56" ry="13" />
        <g class="support-notation">
          <path class="support-shield" d="M-53 3v-16l19-13h12M53 3v-16L34-26H22M-34 12h68M-21-26h42" />
          <path v-if="variant === 'alert-guard'" d="M0-48 18-40l-4 18L0-10-14-22-18-40ZM-7-31l5 6 9-11" />
          <path v-else class="support-warning" d="M0-46 17-17h-34ZM0-36v9m0 4v1M-25-37l7 8m43-8-7 8" />
        </g>
      </g>
      <g v-else :transform="art.impact">
        <g class="support-rip" :transform="art.direction">
          <path class="support-hit" d="M-65 14Q-19 18 2-3 27-23 45-40 45-17 23 4 0 28-65 14Z" />
          <path d="M-63 7Q-29 12-6-4M-40 23Q-6 28 22 5M37-26l9-10" />
        </g>
      </g>
      <g :transform="art.floor">
        <g v-for="(mote, i) of motes" :key="i" :transform="`translate(${mote.x} ${mote.y})`">
          <path class="support-mote" d="M0-3 2 0 0 3-2 0Z" :style="{ '--mote-lift': `${mote.dy}px`, '--mote-delay': `${i * 19}ms` }" />
        </g>
      </g>
    </g>
  </svg>
</template>

<style scoped>
.support-fx { position:absolute; inset:0; width:100%; height:100%; pointer-events:none; overflow:hidden; --support-hue:#9adcce; --support-light:#dcfff2; }
[data-support-fx='arrival'] { --support-hue:#e5ad66; --support-light:#fff0c1; }
[data-support-fx='alert-weakened'] { --support-hue:#be88ba; --support-light:#ffdef2; }
.support-fx path,.support-fx ellipse { vector-effect:non-scaling-stroke; stroke:var(--support-light); fill:none; stroke-width:1.55; stroke-linecap:round; stroke-linejoin:round; }
.support-fx .support-floor { fill:color-mix(in srgb,var(--support-hue) 16%,transparent); stroke:var(--support-hue); }
.support-fx .support-thread { stroke:var(--support-hue); stroke-width:1.25; opacity:.72; }
.support-fx .support-arches { stroke-width:2.6; filter:drop-shadow(0 0 2px var(--support-hue)); }
.support-fx :is(.support-shield,.support-warning) { stroke-width:2; }
.support-fx .support-hit { fill:color-mix(in srgb,var(--support-hue) 46%,transparent); }
.support-fx .support-mote { fill:var(--support-light); stroke:none; }
@media(prefers-reduced-motion:no-preference) {
  .support-fx--animated .support-envelope { animation:support-envelope var(--support-time) ease-out both; }
  .support-fx--animated .support-arches { animation:support-open calc(var(--support-time) * .64) cubic-bezier(.15,.55,.31,1) both; }
  .support-fx--animated .support-thread { stroke-dasharray:1; animation:support-trace calc(var(--support-time) * .64) ease-out both; }
  .support-fx--animated .support-notation { animation:support-raise calc(var(--support-time) * .61) ease-out both; }
  .support-fx--animated .support-rip { animation:support-cut calc(var(--support-time) * .52) ease-out both; }
  .support-fx--animated .support-mote { animation:support-mote calc(var(--support-time) * .83) ease-out var(--mote-delay) both; }
}
@keyframes support-envelope { 0% { opacity:.62; } 22%,64% { opacity:1; } 100% { opacity:0; } }
@keyframes support-open { from { opacity:.3; scale:.76 .63; translate:0 10px; } to { opacity:1; scale:1; translate:0 0; } }
@keyframes support-trace { from { stroke-dashoffset:1; } to { stroke-dashoffset:0; } }
@keyframes support-raise { from { opacity:.36; translate:0 7px; scale:.9; } to { opacity:1; translate:0 0; scale:1; } }
@keyframes support-cut { 0% { opacity:.6; scale:.71 .9; } 52%,100% { opacity:1; scale:1; } }
@keyframes support-mote { 0% { opacity:0; } 30% { opacity:1; } 100% { opacity:0; translate:0 var(--mote-lift); } }
</style>
