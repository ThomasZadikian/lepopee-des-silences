<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';

const props = defineProps<{
  variant: 'HeroicLastBreath' | 'HeroicSecondWind';
  target: BattleAnchors[string];
  duration: number;
  animated: boolean;
}>();

const art = computed(() => {
  const x = props.target.groundX * 10;
  const foot = props.target.feet * 6;
  const core = (props.target.y * .37 + props.target.feet * .63) * 6;
  const scale = Math.max(.69, Math.min(1.34, props.target.fxScale ?? 1));
  return { floor: `translate(${x} ${foot}) scale(${scale})`, chest: `translate(${x} ${core}) scale(${scale})` };
});
const coals = [[-53, 2, -15], [-43, -5, -24], [-25, -13, -35], [0, -17, -31], [22, -13, -23], [42, -5, -26], [53, 2, -19]];
const fragments = [[-29, -7, -13], [-13, -23, -8], [12, -25, 8], [27, -7, 13]];
</script>

<template>
  <svg class="heroic-survival" :class="{ 'heroic-survival--animated': animated }" :data-heroic-survival="variant"
    :style="{ '--heroic-survival-time': `${duration}ms` }" viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g class="survival-envelope">
      <g v-if="variant === 'HeroicLastBreath'">
        <g :transform="art.floor">
          <ellipse class="last-breath-reflection" rx="43" ry="7" />
          <path class="last-breath-floor" d="M-50 2Q-22 11-7 9m14 0Q27 11 50 2M-19 15H19" />
        </g>
        <g :transform="art.chest">
          <path class="last-breath-shard last-breath-shard--left"
            d="M-3-39-29-28v20Q-28 16-2 29l5-12-10-10 6-7-8-9 10-10Z" />
          <path class="last-breath-shard last-breath-shard--right"
            d="M4-39 29-28v20Q28 16 4 29l5-14-10-10 8-7-7-8 9-10Z" />
          <path class="last-breath-etch" d="M-23-23v14Q-23 6-15 13M23-23v14Q23 6 15 13" />
          <g v-for="([x,y,drift], index) in fragments" :key="index" :transform="`translate(${x} ${y})`">
            <path class="last-breath-fragment" d="M0-3.5 2 0 0 3-2 1Z" :style="{ '--shard-drift': `${drift}px` }" />
          </g>
          <path class="last-breath-spark" d="M0-16Q2-6 10-3 2-1 0 9-2-1-10-3-2-6 0-16Z" />
        </g>
      </g>
      <g v-else :transform="art.floor">
        <ellipse class="second-wind-reflection" rx="56" ry="11" />
        <path class="second-wind-ring" pathLength="1" d="M-56 4Q-62-3-43-13-25-23 0-23 23-22 42-13 65-2 56 5 41 16 13 16" />
        <path class="second-wind-ring second-wind-ring--echo" pathLength="1" d="M-45 5Q-33 10-11 11M20 3Q40 0 43-6" />
        <path class="second-wind-inner" d="M-35-5Q-27-24-36-36-21-35-23-24-11-40-18-54-4-48-4-36M35-6Q44-18 37-30 30-25 27-16 20-30 30-44 12-36 13-27" />
        <g v-for="([x,y,lift], index) in coals" :key="x" :transform="`translate(${x} ${y})`">
          <path class="second-wind-coal" d="M0-7Q.5-2 3 0L1 3-2 2-3-1Z"
            :style="{ '--coal-lift': `${lift}px`, '--coal-delay': `calc(var(--heroic-survival-time) * ${index * .035})` }" />
        </g>
      </g>
    </g>
  </svg>
</template>

<style scoped>
.heroic-survival { position:absolute; inset:0; width:100%; height:100%; overflow:hidden; pointer-events:none; }
.heroic-survival :is(path,ellipse) {
  vector-effect:non-scaling-stroke; stroke-width:1.55; stroke-linecap:round; stroke-linejoin:round;
}
.last-breath-reflection { fill:#ffbd8b; fill-opacity:.13; stroke:#e3a06f; opacity:.72; }
.last-breath-floor,.last-breath-etch { fill:none; stroke:#ffceaf; opacity:.65; }
.last-breath-shard {
  fill:#9c4a44; fill-opacity:.39; stroke:#f5bb98; filter:drop-shadow(0 0 5px #f4a16d);
  stroke-width:2.1; transform-box:fill-box; transform-origin:center;
}
.last-breath-shard--left { --shard-x:-6px; --shard-turn:-11deg; }
.last-breath-shard--right { --shard-x:6px; --shard-turn:11deg; }
.last-breath-fragment,.last-breath-spark { fill:#ffe4a8; stroke:none; filter:drop-shadow(0 0 5px #ffaa65); }
.last-breath-spark { fill:#fff3c9; transform-box:fill-box; transform-origin:center; }
.last-breath-fragment { opacity:.62; }
.second-wind-reflection { fill:#e39858; fill-opacity:.14; stroke:#fcad67; opacity:.58; }
.second-wind-ring,.second-wind-inner { fill:none; stroke:#fbb474; filter:drop-shadow(0 0 4px #f8784c); }
.second-wind-ring { stroke:#ffe4a6; stroke-width:2.15; }
.second-wind-ring--echo,.second-wind-inner { opacity:.71; }
.second-wind-coal { fill:#ffd69c; stroke:none; }
@media(prefers-reduced-motion:no-preference) {
  .heroic-survival--animated .survival-envelope { animation:survival-fade var(--heroic-survival-time) ease-out both; }
  .heroic-survival--animated .last-breath-shard { animation:shield-fracture var(--heroic-survival-time) ease-out both; }
  .heroic-survival--animated .last-breath-fragment { animation:shield-flake var(--heroic-survival-time) ease-out both; }
  .heroic-survival--animated .last-breath-spark { animation:spark-survives var(--heroic-survival-time) ease-out both; }
  .heroic-survival--animated .second-wind-ring { stroke-dasharray:1; animation:wind-circle var(--heroic-survival-time) ease-out both; }
  .heroic-survival--animated .second-wind-coal {
    animation:coal-rises calc(var(--heroic-survival-time) * .76) ease-out var(--coal-delay) both;
  }
}
@keyframes survival-fade { 0% { opacity:0; } 14%,72% { opacity:1; } 100% { opacity:0; } }
@keyframes shield-fracture {
  0%,14% { translate:0 0; rotate:0deg; }
  46%,100% { translate:var(--shard-x) 1px; rotate:var(--shard-turn); }
}
@keyframes shield-flake { 0%,16% { opacity:0; } 37% { opacity:1; } 100% { opacity:0; translate:var(--shard-drift) -12px; } }
@keyframes spark-survives { 0%,14% { scale:.32; opacity:0; } 46% { scale:1; opacity:1; } 80%,100% { scale:.75; } }
@keyframes wind-circle { from { stroke-dashoffset:1; } 57%,100% { stroke-dashoffset:0; } }
@keyframes coal-rises { 0% { opacity:0; } 35% { opacity:1; } 100% { translate:0 var(--coal-lift); opacity:0; } }
</style>
