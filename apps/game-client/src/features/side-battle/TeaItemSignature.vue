<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';

const props = defineProps<{
  phase: 'cast' | 'mend';
  point: BattleAnchors[string];
  duration: number;
  animated: boolean;
}>();
const style = computed(() => ({
  '--tea-x': `${props.point.groundX}%`,
  '--tea-feet': `${props.point.feet}%`,
  '--tea-chest': `${props.point.y + (props.point.feet - props.point.y) * .48}%`,
  '--tea-depth': props.point.fxScale ?? 1,
  '--tea-time': `${props.duration}ms`,
}));
const leaves = [
  { x: -35, y: -7, turn: -34, delay: 0 }, { x: 26, y: -19, turn: 28, delay: 50 },
  { x: -17, y: -38, turn: -45, delay: 110 }, { x: 40, y: -42, turn: 18, delay: 160 },
  { x: 10, y: -60, turn: -14, delay: 205 }, { x: -40, y: -53, turn: 50, delay: 128 },
];
</script>

<template>
  <div class="tea-item" :class="{ 'tea-moving': animated }" :style="style" :data-tea-item="phase" aria-hidden="true">
    <svg v-if="phase === 'cast'" class="tea-cup-art" viewBox="-58 -75 116 118">
      <g class="tea-cup">
        <ellipse class="tea-saucer-shadow" cy="24" rx="43" ry="9" />
        <path class="tea-saucer" d="M-42 19Q-38 33 0 33 36 33 42 19Z" />
        <ellipse class="tea-saucer" cy="19" rx="42" ry="8" />
        <path class="tea-handle" d="M24-7Q51-16 43 2 38 12 23 10" />
        <path class="tea-porcelain" d="M-29-8Q-28 14-14 21 0 27 15 21 29 15 29-8Z" />
        <path class="tea-gilt" d="M-22 8Q0 17 22 8 M-13 18Q0 22 13 18" />
        <ellipse class="tea-liquid" cy="-8" rx="28" ry="7" />
        <path class="tea-liquid-glint" d="M-15-9Q-6-12 5-10" />
      </g>
      <g class="tea-steam">
        <path d="M-13-14C-29-32 6-37-4-55 M3-15C26-28-3-39 17-64 M16-18Q9-35 33-43" />
        <circle cx="-24" cy="-47" r="1.7" /><circle cx="22" cy="-55" r="2" /><circle cx="3" cy="-66" r="1.55" />
      </g>
    </svg>
    <template v-else>
      <svg class="tea-ripples" viewBox="-58 -15 116 30">
        <ellipse rx="47" ry="9.5" /><ellipse rx="34" ry="6" /><ellipse class="tea-wash" rx="29" ry="4.3" />
      </svg>
      <svg class="tea-sprigs" viewBox="-55 -76 110 101">
        <path class="tea-vapour" d="M-31 13C-56-9-3-22-21-46M25 14C51-4 3-34 25-63" />
        <g v-for="leaf in leaves" :key="leaf.delay"
          :transform="`translate(${leaf.x} ${leaf.y}) rotate(${leaf.turn})`"
          :style="{ '--leaf-delay': `${leaf.delay}ms` }">
          <path d="M0 5C-8-4-3-11 5-14 10-6 7 3 0 5ZM0 5 4-9" />
        </g>
      </svg>
    </template>
  </div>
</template>

<style scoped>
.tea-item { position:absolute; inset:0; pointer-events:none; }
.tea-cup-art,.tea-ripples,.tea-sprigs { position:absolute; overflow:visible; left:var(--tea-x); transform:translate(-50%,-50%); }
.tea-cup-art { top:var(--tea-chest); width:calc(clamp(66px,8.5%,122px) * var(--tea-depth)); }
.tea-cup { filter:drop-shadow(0 4px 6px #3718089c); }
.tea-saucer-shadow { fill:#0d0e25; opacity:.44; }
.tea-saucer { fill:#b69462; stroke:#fff0c1; stroke-width:1.3; }
.tea-handle { fill:none; stroke:#f5d894; stroke-width:4; stroke-linecap:round; }
.tea-porcelain { fill:#eadbb5; stroke:#fef2cc; stroke-width:1.3; }
.tea-gilt { fill:none; stroke:#ac7b49; stroke-width:1; }
.tea-liquid { fill:#b36b36; stroke:#fff2c4; stroke-width:1.8; }
.tea-liquid-glint { fill:none; stroke:#ffce85; stroke-width:1.5; stroke-linecap:round; }
.tea-steam { fill:#fff3cb; filter:drop-shadow(0 0 5px #ffd78b); }
.tea-steam path,.tea-vapour { fill:none; stroke:#fff1c8; stroke-width:2; stroke-linecap:round; }
.tea-ripples { top:var(--tea-feet); width:calc(clamp(65px,10.5%,152px) * var(--tea-depth)); }
.tea-ripples ellipse { fill:none; stroke:#c0e0a1; stroke-width:1.5; opacity:.75; }
.tea-ripples .tea-wash { fill:#b6df8e3b; stroke:none; }
.tea-sprigs { top:var(--tea-chest); width:calc(clamp(62px,8.2%,120px) * var(--tea-depth)); }
.tea-sprigs g path { fill:#abd579; stroke:#f5efb9; stroke-width:1; filter:drop-shadow(0 0 3px #87d46f); }
.tea-vapour { opacity:.74; stroke:#deeeb7; }
.tea-moving .tea-cup-art { animation:cup-lift var(--tea-time) ease-out both; }
.tea-moving .tea-steam { animation:steam-rise var(--tea-time) ease-out both; }
.tea-moving .tea-ripples { animation:tea-pour var(--tea-time) ease-out both; }
.tea-moving .tea-sprigs { animation:brew-rise var(--tea-time) ease-out both; }
.tea-moving .tea-sprigs g path { animation:leaf-turn calc(var(--tea-time) * .75) var(--leaf-delay) ease-out both; }
@keyframes cup-lift {
  0% { opacity:0; transform:translate(-50%,-35%) scale(.82); }
  22%,59% { opacity:1; transform:translate(-50%,-54%) scale(1); }
  100% { opacity:0; transform:translate(-50%,-58%) scale(1.04); }
}
@keyframes steam-rise { 0%,14% { opacity:0; } 38%,62% { opacity:.9; } 100% { transform:translateY(-13px); opacity:0; } }
@keyframes tea-pour {
  0% { opacity:0; transform:translate(-50%,-50%) scale(.55); }
  29% { opacity:.94; } 100% { opacity:0; transform:translate(-50%,-50%) scale(1.4); }
}
@keyframes brew-rise {
  0% { opacity:0; transform:translate(-50%,-33%) scale(.8); }
  24%,60% { opacity:.95; } 100% { opacity:0; transform:translate(-50%,-69%) scale(1.1); }
}
@keyframes leaf-turn { 0% { opacity:0; } 42%,66% { opacity:1; } 100% { transform:translateY(-12px) rotate(12deg); opacity:0; } }
@media (prefers-reduced-motion: reduce) { .tea-moving * { animation:none !important; } }
</style>
