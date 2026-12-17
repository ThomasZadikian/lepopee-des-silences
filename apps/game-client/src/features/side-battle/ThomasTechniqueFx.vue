<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import type { ThomasTechniqueEffect } from './thomasTechniqueEffects';

const props = defineProps<{
  variant: ThomasTechniqueEffect['variant'];
  target: BattleAnchors[string];
  source?: BattleAnchors[string];
  duration: number;
  animated: boolean;
}>();

function subject(point: BattleAnchors[string]) {
  const x = point.groundX * 10, floor = point.feet * 6;
  const depth = Math.max(.69, Math.min(1.34, point.fxScale ?? 1));
  const y = (point.y * .38 + point.feet * .62) * 6;
  return { x, floor, y, depth, chest: `translate(${x} ${y}) scale(${depth})`,
    ground: `translate(${x} ${floor}) scale(${depth})` };
}
const art = computed(() => {
  const target = subject(props.target), source = props.source ? subject(props.source) : undefined;
  const dx = source ? target.x - source.x : 0;
  const dy = source ? target.y - source.y : 0;
  const spread = Math.max(12, Math.min(28, Math.hypot(dx, dy) * .19));
  const midX = target.x - dx / 2, midY = target.y - dy / 2;
  const norm = Math.hypot(dx, dy) || 1;
  const px = dy / norm * spread, py = -dx / norm * spread;
  const bond = source && norm > 16 ? [1, -1].map(side => `M${source.x} ${source.y} C${source.x + dx * .28 + px * side} ${source.y + dy * .28 + py * side} ${source.x + dx * .72 - px * side} ${source.y + dy * .72 - py * side} ${target.x} ${target.y}`) : [];
  return { target, source, bond, clasp: `translate(${midX} ${midY}) scale(${Math.min(target.depth, source?.depth ?? 1)})` };
});
const facets = [
  { path: 'M0-57 29-34 0-23-29-34Z', dx: -4, dy: -14, color: '#b792d5' },
  { path: 'M-29-34 0-23 0 33-38 8Z', dx: -18, dy: 8, color: '#77b9ab' },
  { path: 'M29-34 38 8 0 33 0-23Z', dx: 19, dy: 3, color: '#cf9f6b' },
];
const flecks = [[-50,-12],[-37,-31],[-21,-42],[19,-48],[37,-29],[51,-11]];
</script>

<template>
  <svg class="thomas-technique" :class="{ 'thomas-technique--animated': animated }" :data-thomas-fx="variant"
    :style="{ '--technique-time': `${duration}ms` }" viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g class="technique-envelope">
      <g v-if="variant === 'alteration'">
        <g :transform="art.target.ground">
          <ellipse rx="53" ry="9" class="transmute-reflection" />
          <path class="transmute-floor" d="M-59 3Q0 21 59 3M-34 14Q0 21 34 14" />
        </g>
        <g :transform="art.target.chest">
          <path class="transmute-frame" d="M-48-16v-28l16-10M48-16v-28L32-54M-49-2v23l16 11M49-2v23L33 32" />
          <g v-for="(facet, index) in facets" :key="facet.path">
            <path class="transmute-facet" :d="facet.path" :style="{
              '--facet-ink': facet.color, '--angle': `${(index - 1) * 16}deg`, '--drift-x': `${facet.dx}px`, '--drift-y': `${facet.dy}px`,
            }" />
          </g>
          <path class="transmute-sign" d="M-14-10H14M-9-3H9M-4 4H4" />
          <path class="transmute-shadow" d="M-44 39 0 50l44-11" />
          <path v-for="([x, y], i) in flecks" :key="x" class="technique-mote"
            :transform="`translate(${x} ${y})`" :style="{ '--mote-delay': `calc(var(--technique-time) * ${i * .035})` }"
            d="M0-2.8 1.8 0 0 2.8-1.8 0Z" />
        </g>
      </g>
      <g v-else>
        <g v-if="art.bond.length" class="bond-current">
          <path v-for="strand in art.bond" :key="strand" class="bond-strand" :d="strand" pathLength="1" />
          <g :transform="art.clasp">
            <path class="bond-clasp" d="M-15 0q4-8 9-7 6 0 12 7t9 7q5 0 9-7-4-7-9-7-6 0-12 7t-9 7q-5 0-9-7Z" transform="translate(-4.5 0)" />
          </g>
        </g>
        <g v-for="(endpoint, index) in art.source ? [art.source, art.target] : [art.target]" :key="index">
          <g :transform="endpoint.ground"><ellipse rx="43" ry="8" class="bond-reflection" /></g>
          <g :transform="endpoint.chest">
            <g class="bond-seal">
              <ellipse rx="24" ry="17" />
              <path d="M-5-17 0-22 5-17M-5 17 0 22 5 17M-23 0-18-4-14 0-18 4ZM23 0 18-4 14 0 18 4ZM-9 0H9" />
            </g>
          </g>
        </g>
      </g>
    </g>
  </svg>
</template>

<style scoped>
.thomas-technique {
  position:absolute; inset:0; width:100%; height:100%; overflow:hidden; pointer-events:none;
  --technique-light:#f6ead2; --technique-hue:#a18cae;
}
.thomas-technique[data-thomas-fx='link'] { --technique-light:#e4ffea; --technique-hue:#87cabe; }
.thomas-technique :is(path,ellipse) {
  vector-effect:non-scaling-stroke; stroke-width:1.55; stroke-linecap:round;
  stroke-linejoin:round; stroke:var(--technique-light); fill:none;
}
.thomas-technique :is(.transmute-reflection,.bond-reflection) {
  stroke:var(--technique-hue); fill:color-mix(in srgb,var(--technique-hue) 16%,transparent); opacity:.58;
}
.thomas-technique :is(.transmute-floor,.transmute-shadow,.transmute-frame) { opacity:.62; }
.thomas-technique .transmute-facet {
  fill:var(--facet-ink); fill-opacity:.45; stroke:var(--technique-light);
  filter:saturate(1) drop-shadow(0 0 5px var(--facet-ink)); transform-box:fill-box; transform-origin:center;
}
.thomas-technique .transmute-sign { stroke-width:2; filter:drop-shadow(0 0 5px var(--technique-light)); }
.thomas-technique .technique-mote { stroke:none; fill:var(--technique-light); opacity:.74; }
.bond-seal { filter:drop-shadow(0 0 5px var(--technique-hue)); transform-box:fill-box; transform-origin:center; }
.thomas-technique .bond-strand { stroke:var(--technique-hue); opacity:.64; }
.thomas-technique .bond-strand:nth-of-type(2) { stroke:var(--technique-light); }
.thomas-technique .bond-clasp { stroke:#f5d894; opacity:.87; }
@media (prefers-reduced-motion:no-preference) {
  .thomas-technique--animated .technique-envelope { animation:technique-envelope var(--technique-time) ease-out both; }
  .thomas-technique--animated .transmute-facet { animation:facet-shift var(--technique-time) ease-out both; }
  .thomas-technique--animated .transmute-sign { animation:sign-set var(--technique-time) ease-out both; }
  .thomas-technique--animated .bond-strand { stroke-dasharray:1; animation:bond-trace calc(var(--technique-time) * .63) ease-out both; }
  .thomas-technique--animated .bond-seal { animation:bond-seal var(--technique-time) ease-out both; }
  .thomas-technique--animated .bond-clasp { animation:sign-set var(--technique-time) ease-out both; }
  .thomas-technique--animated .technique-mote {
    animation:mote-lift calc(var(--technique-time) * .77) ease-out var(--mote-delay) both;
  }
}
@keyframes technique-envelope { 0% { opacity:0; } 19%,70% { opacity:1; } 100% { opacity:0; } }
@keyframes facet-shift {
  0%,12% { translate:var(--drift-x) var(--drift-y); rotate:var(--angle); scale:.83; }
  52% { translate:0 0; rotate:0deg; scale:1; }
  68%,100% { translate:0 0; rotate:0deg; scale:1; filter:saturate(0) drop-shadow(0 0 4px #f6ead2); }
}
@keyframes sign-set { 0%,48% { opacity:0; } 65%,100% { opacity:1; } }
@keyframes bond-trace { from { stroke-dashoffset:1; } to { stroke-dashoffset:0; } }
@keyframes bond-seal { 0% { scale:.65; } 55%,100% { scale:1; } }
@keyframes mote-lift { 0% { opacity:0; } 41% { opacity:.86; } 100% { opacity:0; translate:0 -16px; } }
</style>
