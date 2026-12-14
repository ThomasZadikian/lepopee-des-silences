<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import { isSentinelSignature, type HallEnemySignature } from './hallEnemyEffects';
import SentinelTechniqueFx from './SentinelTechniqueFx.vue';

const props = defineProps<{
  variant: HallEnemySignature;
  target: BattleAnchors[string];
  source?: BattleAnchors[string];
  duration: number;
  animated: boolean;
}>();

const isBow = computed(() => props.variant === 'bow-inspire' || props.variant === 'bow-fear');
const scene = computed(() => {
  const { target, source } = props;
  const x = target.groundX * 10;
  const feet = target.feet * 6;
  const chest = (target.y * .48 + target.feet * .52) * 6;
  const depth = Math.max(.74, Math.min(1.32, target.fxScale ?? 1));
  const direction = source && source.groundX > target.groundX ? -1 : 1;
  let ribbon: string | undefined;
  if (source) {
    const tx = source.groundX * 10, ty = source.feet * 6;
    if (Math.hypot(tx - x, ty - feet) > 9) {
      // Render as a ground-following echo, not a second hit flying in after the result.
      const bend = Math.max(9, Math.min(29, Math.abs(tx - x) * .065));
      ribbon = `M${tx} ${ty}Q${(tx + x) / 2} ${(ty + feet) / 2 - bend} ${x} ${feet}`;
    }
  }
  return { floor: `translate(${x} ${feet}) scale(${depth})`,
    chest: `translate(${x} ${chest}) scale(${depth})`, direction, ribbon };
});

const flecks = [
  { x: -47, y: -16, dx: -25, dy: -22 },
  { x: -29, y: -31, dx: -17, dy: -29 },
  { x: -9, y: -49, dx: -5, dy: -27 },
  { x: 21, y: -42, dx: 9, dy: -31 },
  { x: 42, y: -19, dx: 24, dy: -18 },
];
</script>

<template>
  <SentinelTechniqueFx v-if="isSentinelSignature(variant)" :variant="variant" :target="target"
    :source="source" :duration="duration" :animated="animated" />
  <svg v-else class="hall-enemy-signature" :class="{ 'hall-enemy-signature--animated': animated }"
    :data-hall-signature="variant" :style="{ '--hall-fx-duration': `${duration}ms` }"
    viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g class="hall-envelope">
      <g v-if="isBow" class="hall-reverence">
        <path v-if="scene.ribbon" class="hall-ribbon" :d="scene.ribbon" pathLength="1" />
        <g :transform="scene.floor">
          <g class="hall-rings">
            <path d="M-73 1Q-66-11 0-13Q66-11 73 1Q72 12 0 15Q-72 12-73 1Z" />
            <path d="M-58 1Q-47-5 0-6Q47-5 58 1Q52 8 0 9Q-52 8-58 1Z" />
          </g>
          <path class="hall-afterlight" d="M-76 6Q-39 11 0 12Q39 11 76 6M-49 14Q0 21 49 14" />
        </g>
        <g :transform="scene.chest">
          <g v-if="variant === 'bow-inspire'" class="hall-gilding">
            <path d="M-54 21Q-63-14-29-24Q-32-3-18 6Q-24-25-3-40Q12-24 8-6Q21-24 44-25Q53 2 32 19Q-7 32-54 21Z" />
            <path d="M-60 25Q-12 42 46 22M-57 18Q-31 31 16 24M-24-1Q-20-17-3-17M12 9Q22-6 35-6" />
          </g>
          <g v-else class="hall-fear" :transform="`scale(${scene.direction} 1)`">
            <path d="M-86 2Q-53-20-33-19Q-51-45-17-54Q-20-24 9-27Q37-36 56-23Q26-9 55 6Q31 26-11 21Q-45 16-86 2Z" />
            <path d="M-88 5Q-54 8-32 19Q-6 35 33 23M-73-7Q-44-13-19-3Q20 9 46-13M-4-29Q7-36 20-30" />
            <path class="hall-feartail" d="M-89 13Q-56 20-44 27M-68-15Q-52-19-42-17" />
          </g>
        </g>
      </g>

      <g v-else class="hall-tea" :transform="scene.chest">
        <g class="hall-porcelain">
          <path class="hall-saucer" d="M-44 25Q-15 33 33 25Q44 23 43 29Q22 40-28 33Q-44 31-44 25Z" />
          <path class="hall-handle" d="M24-3Q44-10 42 6Q40 15 27 16" />
          <path class="hall-cup" d="M-28-4Q-25 16-13 25H15Q29 19 29-4Z" />
          <ellipse class="hall-rim" cx=".5" cy="-4" rx="29" ry="6.5" />
          <path class="hall-filigree" d="M-17 10H17M-9 11Q-6 21 0 13Q6 21 9 11" />
        </g>
        <g v-if="variant === 'tea-restore'" class="hall-steam">
          <path d="M-16-13Q-34-37-15-41Q1-44-7-60M1-13Q14-29 1-39Q-8-50 10-63M16-12Q37-26 21-40" />
          <path class="hall-steam__leaf" d="M-12-47Q-30-55-27-67Q-11-62-12-47ZM16-37Q18-51 34-56Q33-42 16-37Z" />
        </g>
        <g v-else class="hall-splash" :transform="`scale(${scene.direction} 1)`">
          <path d="M-16-7Q-22-23-33-37Q-15-38-11-24Q-13-50-3-57Q4-47 4-28Q30-54 53-51Q39-40 23-26Q38-25 51-32Q46-14 16-7Z" />
          <path d="M3-6Q12-23 23-31M-17-20-22-28M64-41l-13 7" />
          <path class="hall-droplets" d="M19-50q9-22 13-17t-13 17M55-53q13-14 17-11t-17 11M-21-46q-9-13-4-16t4 16" />
        </g>
      </g>
      <g :transform="scene.chest">
        <g v-for="(fleck, index) in flecks" :key="index" class="hall-fleck" :transform="`translate(${fleck.x} ${fleck.y})`">
          <path d="M0-3.5 2.4 0 0 3.5-2.4 0Z" :style="{
            '--fleck-x': `${fleck.dx}px`, '--fleck-y': `${fleck.dy}px`, '--delay': `${index * 27}ms`,
          }" />
        </g>
      </g>
    </g>
  </svg>
</template>

<style scoped>
.hall-enemy-signature {
  position:absolute; inset:0; width:100%; height:100%; overflow:hidden; pointer-events:none;
  --hall-light:#fff1b7; --hall-hue:#e5ad61; --hall-shade:#93603c;
}
[data-hall-signature='bow-fear'] { --hall-light:#f5dcff; --hall-hue:#bb82e7; --hall-shade:#5b326d; }
[data-hall-signature='tea-restore'] { --hall-light:#dcffdc; --hall-hue:#8cdcb0; --hall-shade:#466e50; }
[data-hall-signature='tea-scald'] { --hall-light:#fff0bd; --hall-hue:#ff9e61; --hall-shade:#af4936; }
.hall-enemy-signature path,.hall-rim {
  vector-effect:non-scaling-stroke; stroke-linecap:round; stroke-linejoin:round;
}
.hall-ribbon,.hall-rings,.hall-afterlight {
  fill:none; stroke:var(--hall-hue); stroke-width:1.55; opacity:.65;
}
.hall-ribbon { stroke-dasharray:1 0; stroke-width:2; opacity:.42; }
.hall-rings path:first-child { stroke:var(--hall-light); }
.hall-rings,.hall-gilding,.hall-splash { transform-box:fill-box; transform-origin:center; }
.hall-afterlight,.hall-feartail { stroke-width:1; opacity:.50; }
.hall-gilding path:first-child,.hall-fear path:first-child,.hall-splash path:first-child {
  stroke:var(--hall-hue); stroke-width:1.25; fill:color-mix(in srgb,var(--hall-hue) 22%,transparent);
}
.hall-gilding path:nth-child(2),.hall-fear path:nth-child(2),.hall-splash path:nth-child(2),
.hall-feartail,.hall-steam {
  fill:none; stroke:var(--hall-light); stroke-width:1.7; filter:drop-shadow(0 0 4px var(--hall-hue));
}
.hall-cup { fill:#decfb3; stroke:#fff4d5; stroke-width:1.35; }
.hall-porcelain { filter:drop-shadow(0 0 4px var(--hall-hue)); transform-box:fill-box; transform-origin:center bottom; }
.hall-handle,.hall-saucer,.hall-filigree { fill:none; stroke:#e9ba74; stroke-width:1.25; }
.hall-rim { fill:var(--hall-shade); stroke:#ffdc95; stroke-width:1.85; }
.hall-steam { opacity:.9; }
.hall-steam__leaf,.hall-droplets,.hall-fleck path { fill:var(--hall-light); stroke:none; }
.hall-fleck path { opacity:.63; }

@media (prefers-reduced-motion:no-preference) {
  .hall-enemy-signature--animated .hall-envelope { animation:hall-fade var(--hall-fx-duration) ease-out both; }
  .hall-enemy-signature--animated .hall-ribbon { animation:hall-draw var(--hall-fx-duration) ease-out both; }
  .hall-enemy-signature--animated .hall-rings { animation:hall-open var(--hall-fx-duration) ease-out both; }
  .hall-enemy-signature--animated .hall-gilding { animation:hall-gild var(--hall-fx-duration) ease-out both; }
  .hall-enemy-signature--animated .hall-fear path { animation:hall-dread var(--hall-fx-duration) ease-out both; }
  .hall-enemy-signature--animated .hall-porcelain { animation:hall-serve var(--hall-fx-duration) ease-out both; }
  .hall-enemy-signature--animated[data-hall-signature='tea-scald'] .hall-porcelain { animation-name:hall-spill; }
  .hall-enemy-signature--animated .hall-steam { animation:hall-steep var(--hall-fx-duration) ease-out both; }
  .hall-enemy-signature--animated .hall-splash path { animation:hall-splash var(--hall-fx-duration) ease-out both; }
  .hall-enemy-signature--animated .hall-fleck path {
    animation:hall-dust calc(var(--hall-fx-duration) * .8) ease-out var(--delay) both;
  }
}
@keyframes hall-fade { 0% { opacity:0; } 19%,64% { opacity:1; } 100% { opacity:0; } }
@keyframes hall-open { 0% { scale:.42 .5; opacity:0; } 45%,65% { opacity:1; } 100% { scale:1.12 1; opacity:0; } }
@keyframes hall-draw { 0% { stroke-dasharray:.18 .82; stroke-dashoffset:.15; } 43%,100% { stroke-dashoffset:0; } }
@keyframes hall-gild { 0% { scale:.88 .57; translate:0 12px; } 57%,100% { scale:1; translate:0 -4px; } }
@keyframes hall-dread { 0% { translate:-12px 4px; } 31%,100% { translate:0 0; } }
@keyframes hall-serve { 0% { translate:0 15px; scale:.76; } 42%,100% { translate:0 0; scale:1; } }
@keyframes hall-spill { 0% { rotate:0deg; scale:.76; } 32%,63% { rotate:-18deg; scale:1; } 100% { rotate:-28deg; scale:1; } }
@keyframes hall-steep { 0%,13% { opacity:0; translate:0 15px; } 48%,62% { opacity:1; } 100% { translate:0 -7px; opacity:0; } }
@keyframes hall-splash { 0%,11% { opacity:0; translate:-8px 9px; } 25%,57% { opacity:1; translate:0 0; } 100% { translate:6px -9px; opacity:0; } }
@keyframes hall-dust { 0% { opacity:0; } 41% { opacity:.87; } 100% { translate:var(--fleck-x) var(--fleck-y); opacity:0; } }
</style>
