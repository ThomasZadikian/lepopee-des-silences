<script setup lang="ts">
import { computed } from 'vue';
import type { ReflectionCueDto } from '../combat/types/combatContracts';
import type { BattleAnchors } from './formation';

const props = defineProps<{
  variant: ReflectionCueDto['kind']; phase: ReflectionCueDto['phase'];
  target: BattleAnchors[string]; source?: BattleAnchors[string]; duration: number; animated: boolean;
}>();
const center = (a: BattleAnchors[string]) => ({ x: a.x * 10, y: (a.y * .38 + a.feet * .62) * 6 });
const scene = computed(() => {
  const target = center(props.target), origin = props.source ? center(props.source) : undefined;
  const facing = origin && origin.x > target.x ? -1 : 1;
  const size = Math.max(.68, Math.min(1.34, props.target.fxScale ?? 1));
  const transform = `translate(${target.x} ${target.y}) scale(${size}) scale(${facing} 1)`;
  const reflection = `translate(${props.target.groundX * 10} ${props.target.feet * 6}) scale(${size})`;
  const dx = origin ? target.x - origin.x : 0;
  const lift = Math.min(63, Math.max(19, Math.abs(dx) * .12));
  const trace = origin && Math.abs(dx) > 10
    ? `M${origin.x} ${origin.y} Q${(origin.x + target.x) / 2} ${(origin.y + target.y) / 2 - lift} ${target.x} ${target.y}`
    : undefined;
  return { transform, reflection, trace };
});
const motes = [[-24,-18,-12],[-12,-31,-7],[6,-36,3],[21,-21,14],[27,-5,18]];
</script>

<template>
  <svg class="reflective-reaction" :class="{ 'reflective-reaction--animated': animated }"
    :data-reflection-variant="variant" :data-reflection-phase="phase"
    :style="{ '--reaction-duration': `${duration}ms` }" viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g class="reaction-envelope">
      <g :transform="scene.reflection">
        <ellipse rx="39" ry="7" class="reaction-ground" />
      </g>
      <path v-if="phase === 'return' && scene.trace" :d="scene.trace" pathLength="1" class="reaction-return-trace" />
      <g :transform="scene.transform">
        <g v-if="phase === 'shield'" class="reaction-ward">
          <g v-if="variant === 'gold'">
            <path class="reaction-shield" d="M22-43Q48-18 25 14Q16 24-1 27Q17 16 24-1Q33-19 22-43Z" />
            <path class="reaction-sigils" d="M26-24 34-10 26 3 19-10ZM17 14l-6 7m24-45 3 8M38-2l-1 6" />
          </g>
          <g v-else>
            <path class="reaction-shield" d="M24-39 40-28 40-4 19 24 11 2 14-21Z" />
            <path class="reaction-sigils" d="M24-39 26-9 40-4M14-21l12 12-7 33M13-27l9-15M38-1l6-9" />
          </g>
        </g>
        <g v-else class="reaction-counter">
          <path v-if="variant === 'gold'" class="reaction-contact" d="M-11 0Q24-37 47-16 20-20 1 4 22 17 42 13 10 34-11 0Z" />
          <path v-else class="reaction-contact" d="M-9 0 19-11 43-34 34-8 51-11 21 5 35 17 10 16Z" />
          <path class="reaction-sigils" d="M-4-10h-8m-4 20 7-3m18-27 4-5m10 43 7 3" />
        </g>
        <g v-for="([x,y,drift], index) in motes" :key="index" :transform="`translate(${x} ${y})`">
          <path class="reaction-mote" d="M0-3.5 2 0 0 3-2 0Z" :style="{ '--reaction-drift': `${drift}px` }" />
        </g>
      </g>
    </g>
  </svg>
</template>

<style scoped>
.reflective-reaction {
  position:absolute; inset:0; width:100%; height:100%; overflow:hidden; pointer-events:none;
  --reaction-light:#d9fcff; --reaction-hue:#76bce1;
}
.reflective-reaction[data-reflection-variant='gold'] { --reaction-light:#fff5cb; --reaction-hue:#ebbc66; }
.reflective-reaction :is(path,ellipse) {
  vector-effect:non-scaling-stroke; stroke-width:1.55; stroke-linecap:round;
  stroke-linejoin:round; stroke:var(--reaction-light); fill:none;
}
.reflective-reaction .reaction-ground { stroke:var(--reaction-hue); fill:var(--reaction-hue); fill-opacity:.12; opacity:.72; }
.reflective-reaction :is(.reaction-shield,.reaction-contact) {
  fill:var(--reaction-hue); fill-opacity:.23; stroke-width:2.1; filter:drop-shadow(0 0 5px var(--reaction-hue));
}
.reaction-ward,.reaction-counter { transform-box:fill-box; transform-origin:center; }
.reflective-reaction .reaction-sigils { stroke:var(--reaction-hue); }
.reflective-reaction .reaction-return-trace { opacity:.63; stroke-width:2.1; stroke:var(--reaction-hue); }
.reflective-reaction .reaction-mote { stroke:none; fill:var(--reaction-light); opacity:.62; }
@media(prefers-reduced-motion:no-preference) {
  .reflective-reaction--animated .reaction-envelope { animation:reaction-fade var(--reaction-duration) ease-out both; }
  .reflective-reaction--animated .reaction-ward { animation:reaction-raise var(--reaction-duration) ease-out both; }
  .reflective-reaction--animated .reaction-return-trace { stroke-dasharray:1; animation:reaction-trail var(--reaction-duration) ease-out both; }
  .reflective-reaction--animated .reaction-counter { animation:reaction-splash var(--reaction-duration) ease-out both; }
  .reflective-reaction--animated .reaction-mote { animation:reaction-dust var(--reaction-duration) ease-out both; }
}
@keyframes reaction-fade { 0% { opacity:0; } 16%,72% { opacity:1; } 100% { opacity:0; } }
@keyframes reaction-raise { from { scale:.65; } 29%,100% { scale:1; } }
@keyframes reaction-trail { 0% { stroke-dashoffset:1; } 28%,100% { stroke-dashoffset:0; } }
@keyframes reaction-splash { 0%,8% { opacity:0; scale:.76; } 32%,100% { opacity:1; scale:1; } }
@keyframes reaction-dust { 0% { opacity:0; } 38% { opacity:1; } 100% { opacity:0; translate:var(--reaction-drift) -11px; } }
</style>
