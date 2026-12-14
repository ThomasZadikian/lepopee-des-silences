<script setup lang="ts">
import { computed } from 'vue';
import type { BattleSpellFootprint } from './formation';
import { spellFootprintStyle, type SpellFootprintTone } from './spellFootprint';

const props = defineProps<{
  projection: BattleSpellFootprint; tone: SpellFootprintTone; phase: 'cast' | 'contact'; animated: boolean; duration: number;
}>();
const style = computed(() => ({
  '--seal-light': spellFootprintStyle[props.tone].light,
  '--seal-color': spellFootprintStyle[props.tone].color,
  '--seal-time': `${props.duration}ms`,
}));
</script>

<template>
  <svg class="spell-footprint" :class="{ 'spell-footprint--animated': animated }" :style="style"
    :data-spell-footprint="phase" :data-spell-tone="tone"
    viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g class="spell-mark">
      <path :d="projection.border" class="spell-glow" />
      <path :d="projection.border" class="spell-rim" pathLength="1" />
      <path :d="projection.secondary" class="spell-inlay" />
      <path v-for="(at, index) in projection.flecks" :key="index" :d="`M${at}m0 -3 2 3 -2 3 -2 -3Z`"
        class="spell-dust" :style="{ '--dust-delay': `${index * 19}ms` }" />
    </g>
  </svg>
</template>

<style scoped>
.spell-footprint { position:absolute; inset:0; width:100%; height:100%; z-index:4; pointer-events:none; }
.spell-footprint path { vector-effect:non-scaling-stroke; stroke-linejoin:round; }
.spell-glow { fill:color-mix(in srgb,var(--seal-color) 20%,transparent); stroke:var(--seal-color); stroke-width:5; opacity:.34; }
.spell-rim,.spell-inlay { fill:none; stroke:var(--seal-light); stroke-width:1.55; }
.spell-inlay { stroke-width:1.1; opacity:.52; }
.spell-dust { fill:var(--seal-light); opacity:.65; }
[data-spell-tone='sweep'] .spell-inlay,[data-spell-tone='ember'] .spell-inlay { stroke-dasharray:3 7; }
[data-spell-tone='scan'] .spell-rim { stroke-dasharray:5 3; }
[data-spell-footprint='cast'] { opacity:.76; }
@media(prefers-reduced-motion:no-preference) {
  .spell-footprint--animated .spell-mark { animation:spell-mark var(--seal-time) ease-out both; }
  .spell-footprint--animated .spell-rim { animation:spell-rim var(--seal-time) ease-out both; }
  .spell-footprint--animated .spell-dust { animation:spell-dust calc(var(--seal-time) * .85) ease-out var(--dust-delay) both; }
}
@keyframes spell-mark { 0% { opacity:0; } 27%,63% { opacity:1; } 100% { opacity:0; } }
@keyframes spell-rim { 0% { stroke-dasharray:.18 .82; stroke-dashoffset:.48; } 58%,100% { stroke-dasharray:1 0; stroke-dashoffset:0; } }
@keyframes spell-dust { 0% { opacity:0; translate:0 6px; } 37% { opacity:1; } 100% { opacity:0; translate:0 -16px; } }
</style>
