<script setup lang="ts">
import { computed, useId } from 'vue';
import type { BattleAnchors } from './formation';
import { skillImpactArt, type SkillImpactVariant } from './skillImpactArt';

const props = defineProps<{
  variant: SkillImpactVariant;
  point: BattleAnchors[string];
  trailFrom?: BattleAnchors[string];
  duration: number;
  animated: boolean;
}>();
const art = computed(() => skillImpactArt[props.variant]);
const id = useId();
const particles = computed(() => Array.from({ length: 10 }, (_, i) => {
  const angle = i * Math.PI * .2 + (i % 3) * .1;
  const radius = 54 + (i * 13) % 31;
  return { x: Math.cos(angle) * radius, y: Math.sin(angle) * radius * .78 - (art.value.rise ? 26 : 0),
    size: i % 4 === 0 ? 2.6 : 1.65, delay: Math.round(props.duration * (i % 5) * .036) };
}));
const style = computed(() => ({
  '--art-x': `${props.point.groundX}%`, '--art-y': `${(props.point.y + props.point.feet) / 2}%`,
'--art-light': art.value.light, '--art-hue': art.value.hue,
  '--art-depth': props.point.fxScale ?? 1,
  '--art-duration': `${props.duration}ms`,
}));
const thread = computed(() => {
  const start = props.trailFrom;
  if (!start) return;
  const end = props.point;
  const x = start.groundX * 10, y = (start.y + start.feet) * 3;
  const u = end.groundX * 10, v = (end.y + end.feet) * 3;
  return `M${x} ${y}Q${(x + u) / 2} ${Math.min(y, v) - 48} ${u} ${v}`;
});
</script>

<template>
  <div class="skill-art" :class="{ 'skill-art--animated': animated }" :style="style">
    <svg v-if="thread" class="art-link" viewBox="0 0 1000 600" preserveAspectRatio="none">
      <path :d="thread" pathLength="100" />
    </svg>
    <svg class="art-sigil" viewBox="-105 -100 210 200">
      <defs>
        <radialGradient :id="id">
          <stop offset="2%" :stop-color="art.light" stop-opacity=".85" />
          <stop offset="38%" :stop-color="art.hue" stop-opacity=".38" />
          <stop offset="100%" :stop-color="art.hue" stop-opacity="0" />
        </radialGradient>
      </defs>
      <ellipse class="art-bloom" rx="92" ry="79" :fill="`url(#${id})`" />
      <path class="art-gesture" :d="art.sweep" pathLength="100" />
      <g v-if="variant === 'prism'" class="art-prism-shards">
        <path d="M0-57 14-30 0-19-14-30Z" style="--shard-x:0px;--shard-y:-20px;--shard-spin:-28deg" />
        <path d="M-49 14-25-3-18 17-28 33Z" style="--shard-x:-30px;--shard-y:12px;--shard-spin:40deg" />
        <path d="M49 14 25-3 18 17 28 33Z" style="--shard-x:24px;--shard-y:12px;--shard-spin:-40deg" />
        <path d="M0 49 14 24 0 17-14 24Z" style="--shard-x:0px;--shard-y:26px;--shard-spin:29deg" />
      </g>
      <path v-if="variant === 'scan'" class="art-scan" d="M-56-24H56V-15H-56Z" />
      <path v-if="variant === 'lantern'" class="art-heat" d="M0-29Q-17-48 5-65 1-51 9-44T0-29Z" />
      <g v-for="(ember, index) in particles" :key="index" class="art-particle"
        :transform="`translate(${ember.x * .64},${ember.y * .64})`"
        :style="{ '--dx': `${ember.x}px`, '--dy': `${ember.y}px`, '--art-delay': `${ember.delay}ms` }">
        <path v-if="index % 4 === 0" d="M-5 0H5M0-5V5" />
        <circle v-else :r="ember.size" />
      </g>
    </svg>
  </div>
</template>

<style scoped>
.skill-art { position:absolute; inset:0; pointer-events:none; }
.art-sigil { position:absolute; left:var(--art-x); transform:translate(-50%,-50%); overflow:visible; }
.art-sigil { width:calc(clamp(112px,17%,230px) * var(--art-depth)); top:var(--art-y); }
.art-link { position:absolute; inset:0; width:100%; height:100%; }
.art-gesture, .art-link path {
  fill:none; stroke:var(--art-light); stroke-linecap:round; stroke-linejoin:round;
}
.art-bloom { opacity:.64; }
.art-gesture,.art-link path { stroke-width:2.4; filter:drop-shadow(0 0 3px var(--art-hue)); }
.art-particle { fill:var(--art-light); color:var(--art-light); }
.art-particle path { stroke:currentColor; stroke-width:1.4; }
.art-scan,.art-heat { fill:var(--art-light); opacity:.52; }
.art-prism-shards path { fill:color-mix(in srgb,var(--art-hue) 58%,transparent); stroke:var(--art-light); stroke-width:1.25; transform-box:fill-box; transform-origin:center; }
@media (prefers-reduced-motion:no-preference) {
  .skill-art--animated .art-bloom { animation:art-bloom var(--art-duration) ease-out both; transform-origin:center; }
  .skill-art--animated :is(.art-gesture,.art-link path) { stroke-dasharray:100; animation:art-inscribe var(--art-duration) ease-out both; }
  .skill-art--animated .art-particle { animation:art-particle calc(var(--art-duration) * .84) ease-out var(--art-delay) both; }
  .skill-art--animated .art-scan { animation:art-scan var(--art-duration) ease-in-out both; }
  .skill-art--animated .art-prism-shards path { animation:art-prism var(--art-duration) ease-in-out both; }
  .skill-art--animated .art-heat { animation:art-heat var(--art-duration) ease-out both; }
}
@keyframes art-bloom { 0% { opacity:0; scale:.28; } 24%,52% { opacity:.84; } 100% { opacity:0; scale:1.16; } }
@keyframes art-inscribe { 0% { opacity:0; stroke-dashoffset:100; } 28%,70% { opacity:1; stroke-dashoffset:0; } 100% { opacity:0; stroke-dashoffset:0; } }
@keyframes art-particle { 0% { opacity:0; transform:translate(0,0) scale(.5); } 33%,52% { opacity:1; } 100% { opacity:0; transform:translate(var(--dx),var(--dy)) scale(.7); } }
@keyframes art-scan { 0%,100% { opacity:0; } 25% { opacity:.62; transform:translateY(-13px); } 76% { opacity:.45; transform:translateY(60px); } }
@keyframes art-prism { 0% { opacity:0; transform:translate(var(--shard-x),var(--shard-y)) rotate(var(--shard-spin)); } 23% { opacity:.82; } 57%,76% { opacity:1; transform:none; } 100% { opacity:0; } }
@keyframes art-heat { 0% { opacity:0; } 27% { opacity:.72; } 100% { opacity:0; transform:translateY(-22px); } }
</style>
