<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import type { MinaSignatureVariant } from './minaSignatureImpact';

const props = defineProps<{
  point: BattleAnchors[string];
  variant: MinaSignatureVariant;
  animated: boolean;
  duration: number;
}>();
const echo = computed(() => props.variant === 'echo-armed');
const style = computed(() => {
  const depth = props.point.fxScale ?? 1;
  // The echo crouches beside its subject; all three gold accents share the subject's floor anchor.
  const x = props.point.groundX + (echo.value ? 3.2 * depth : 0);
  return {
    '--mina-x': `${Math.min(96, Math.max(4, x))}%`,
    '--mina-feet': `${props.point.feet}%`,
    '--mina-depth': depth,
    '--mina-span': `${props.duration}ms`,
  };
});
// Hand-placed seeds, never a new emit loop. Fewer embers on the smaller echo.
const seeds = [
  { x: -27, y: -14, dx: -25, dy: -45 }, { x: 19, y: -30, dx: 21, dy: -46 },
  { x: -38, y: -41, dx: -19, dy: -28 }, { x: 37, y: -42, dx: 20, dy: -39 },
  { x: 3, y: -74, dx: 6, dy: -30 }, { x: -11, y: -45, dx: -15, dy: -52 },
];
</script>

<template>
  <div class="mina-signature" :class="{ animated }" :style="style" :data-mina-impact="variant" aria-hidden="true">
    <svg viewBox="-86 -136 172 154" class="mina-art">
      <g class="floor-mark">
        <ellipse rx="67" ry="13" class="floor-shadow" />
        <path class="floor-back" d="M-63 0C-56-20 54-19 63 0M-50 0C-33-10 33-10 50 0" />
      </g>
      <g v-if="echo" class="echo-witness">
        <g class="echo-pulse">
          <ellipse rx="47" ry="10" />
          <path d="M-28-44Q-32-66-14-78m28 0q18 12 14 34" />
        </g>
        <path class="echo-shell" d="M-10-19-19-12-34-4-40-7-33-19-23-23-20-42-10-48-15-57-10-71 2-75 14-67 17-57 11-49 23-45 30-28 43-25 46-17 33-14 19-17 13-27 21-14 36-8 39-2H18L10-6 2-15-4-5-21-1-24-5-16-13Z" />
        <path class="echo-plate" d="M-11-46 5-48 18-42 23-32 10-28 1-37-15-33-21-28-17-40ZM-8-64 2-73 12-64 13-56 4-50-8-54Z" />
        <path class="echo-eye" d="M-8-60 1-59 12-62 10-56 1-54-7-56Z" />
        <path class="echo-seam" d="M-12-30 3-25l11-3m-7 3 2 6m-36 6 8 1m42-10 7 3" />
      </g>
      <g v-else-if="variant === 'gold-heal'" class="gold-form heal-form">
        <path class="life-trail" d="M0 5C-42-3-63-31-42-53-30-63-17-67-11-82M-2 2C46-9 67-36 46-51 32-64 23-61 18-83M0 3C10-10 6-37 0-51S-2-75 1-106" />
        <path class="gold-petal" d="M-5-41Q-34-39-36-63-17-65-5-41ZM5-57Q22-84 34-82 31-63 5-57ZM-3-82Q-19-92-15-109-3-106-3-82ZM1-101Q-5-116 5-122 17-114 1-101Z" />
        <path class="life-bright" d="M-30-57q11 6 19 14m32-28-11 13m-13-37 4 9m2-27-1 6" />
      </g>
      <g v-else-if="variant === 'gold-damage'" class="gold-form damage-form">
        <path class="life-trail" d="M-56-8C-59-28-39-47-10-50S35-64 26-91M54-6C57-22 46-34 25-42S-19-60-20-83" />
        <path class="gold-thorn" d="M-25 2-13-17-24-18-14-27-16-40-5-30 1-46 9-31 16-34 16-24 34-19 24-16 29 1 11-10-1 1-5-10Z" />
        <path class="gold-petal" d="M-43-25-49-46-34-39-32-34ZM39-49 56-55 49-41 43-39ZM-18-71-32-76-24-61Z" />
        <path class="life-bright" d="M-36 4Q-4-23 27-66L33-81M-21-39 4-15l23 15" />
      </g>
      <g v-else class="gold-form guard-form">
        <path class="ward-back" d="M-61-4Q-73-48-41-81 0-102 40-81 74-48 61-4" />
        <path class="ward-front" d="M-56 0C-71-38-56-69-30-85Q0-95 30-85C56-69 71-38 56 0Z" />
        <path class="life-trail" d="M-45 3C-53-40-24-57-20-75M45 3C53-40 24-57 20-75M-14 5C-9-18-28-38-33-55M14 5C9-18 28-38 33-55" />
        <path class="gold-petal" d="M0-101 4-94 13-90 4-86 0-79-4-86-13-90-4-94ZM-31-53l-8-6 1-10 11 8ZM31-53l8-6-1-10-11 8Z" />
      </g>
      <path class="floor-front" d="M-65 0C-54 18 54 18 65 0M-47 4C-25 14 25 14 47 4" />
      <g class="signature-seeds">
        <path v-for="(seed, i) in seeds.slice(0, echo ? 3 : seeds.length)" :key="i"
          class="signature-seed" :style="{ '--seed-x': `${seed.x}px`, '--seed-y': `${seed.y}px`,
            '--seed-dx': `${seed.dx}px`, '--seed-dy': `${seed.dy}px`, '--seed-delay': `${40 + i * 58}ms` }"
          d="M0-4 2-1 5 0 2 1 0 4-2 1-5 0-2-1Z" />
      </g>
    </svg>
  </div>
</template>

<style scoped>
.mina-signature {
  position: absolute;
  left: var(--mina-x);
  top: var(--mina-feet);
  width: calc(clamp(94px, 13%, 208px) * var(--mina-depth));
  transform: translate(-50%, -88.31%);
  pointer-events: none;
  --tone: #ffd879;
  --highlight: #fff3bd;
  --shade: #d78a3b;
}
.mina-art { width: 100%; display: block; overflow: visible; }
[data-mina-impact='echo-armed'] { --tone: #e6acfd; --highlight: #fff2ff; --shade: #a174cd; width: calc(clamp(72px, 9.5%, 146px) * var(--mina-depth)); }
[data-mina-impact='gold-heal'] { --tone: #f9db83; --highlight: #fcffcf; --shade: #bae396; }
[data-mina-impact='gold-damage'] { --tone: #ffba68; --shade: #e66c65; }
.floor-shadow { fill: var(--shade); fill-opacity: .18; }
.floor-back, .floor-front, .echo-pulse, .life-trail, .life-bright, .ward-back { fill: none; stroke: var(--tone); stroke-linecap: round; }
.floor-back { opacity: .43; stroke-width: 1.35; }
.floor-front { opacity: .85; stroke-width: 1.75; }
.echo-witness { transform-box: view-box; transform-origin: 50% 88.31%; }
.echo-shell { fill: #302241; stroke: #b886d9; stroke-width: 1.8; stroke-linejoin: round; }
.echo-plate { fill: #815799; stroke: #d6a5e8; stroke-width: .8; }
.echo-eye { fill: var(--highlight); }
.echo-seam { fill: none; stroke: #d8a4ed; stroke-width: 1.35; }
.echo-pulse { stroke-width: 1.5; opacity: .72; }
.gold-form { transform-box: view-box; transform-origin: 50% 88.31%; }
.life-trail { stroke-width: 2.4; opacity: .89; }
.life-bright { stroke: var(--highlight); stroke-width: 1.2; }
.gold-petal { fill: var(--shade); stroke: var(--highlight); stroke-width: 1.1; stroke-linejoin: round; }
.gold-thorn { fill: #a84641; fill-opacity: .53; stroke: var(--tone); stroke-width: 1.6; stroke-linejoin: round; }
.ward-back { opacity: .52; stroke-width: 1.5; stroke-dasharray: 4 3; }
.ward-front { fill: #ffda7c; fill-opacity: .087; stroke: var(--highlight); stroke-width: 1.6; }
.signature-seed { fill: var(--highlight); opacity: .68; transform: translate(var(--seed-x), var(--seed-y)); }
.animated .floor-mark, .animated .floor-front { animation: floor-glow var(--mina-span) ease-out both; }
.animated .echo-witness { animation: echo-place var(--mina-span) linear both; }
.animated .echo-pulse { animation: echo-light var(--mina-span) ease-out both; }
.animated .heal-form { animation: heal-grow var(--mina-span) ease-out both; }
.animated .damage-form { animation: damage-curl var(--mina-span) ease-out both; }
.animated .guard-form { animation: guard-bloom var(--mina-span) ease-out both; }
.animated .signature-seed { animation: alive-seed calc(var(--mina-span) * .68) var(--seed-delay) ease-out both; }
@keyframes floor-glow { 0% { opacity: .1; } 20%, 72% { opacity: 1; } 100% { opacity: 0; } }
@keyframes echo-place { 0% { opacity: 0; transform: scale(.68, .15); } 22% { opacity: 1; transform: scale(1.05); } 35%, 81% { opacity: 1; transform: scale(1); } 100% { opacity: 0; transform: scale(1); } }
@keyframes echo-light { 0%, 28%, 55%, 86%, 100% { opacity: .19; } 44%, 74% { opacity: 1; } }
@keyframes heal-grow { 0% { opacity: 0; transform: scale(.62, .2); } 40%, 76% { opacity: 1; transform: scale(1); } 100% { opacity: 0; transform: scale(1.04, 1.08); } }
@keyframes damage-curl { 0% { opacity: 0; transform: scale(1.2, .4) rotate(-8deg); } 32% { opacity: 1; transform: scale(1.03, 1.07) rotate(3deg); } 68% { opacity: .84; transform: scale(.92, 1) rotate(0deg); } 100% { opacity: 0; transform: scale(.58, .7) rotate(0deg); } }
@keyframes guard-bloom { 0% { opacity: 0; transform: scale(.34, .6); } 28% { opacity: 1; transform: scale(1.07, 1); } 46%, 85% { opacity: .92; transform: scale(1); } 100% { opacity: 0; transform: scale(1); } }
@keyframes alive-seed {
  0% { opacity: 0; transform: translate(var(--seed-x), var(--seed-y)) scale(.55); }
  25% { opacity: 1; }
  100% { opacity: 0; transform: translate(calc(var(--seed-x) + var(--seed-dx)), calc(var(--seed-y) + var(--seed-dy))) scale(.8); }
}
@media (prefers-reduced-motion: reduce) { .mina-signature.animated * { animation: none; } }
</style>
