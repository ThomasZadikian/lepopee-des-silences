<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import type { GuardSignature } from './guardSignature';

const props = defineProps<{
  variant: GuardSignature;
  target: BattleAnchors[string];
  source?: BattleAnchors[string];
  duration: number;
  animated: boolean;
}>();
const preparation = computed(() => props.variant === 'raise' || props.variant === 'brace' || props.variant === 'oath-raise');
const oath = computed(() => props.variant === 'oath-raise' || props.variant === 'oath-cancel');
const cancelled = computed(() => props.variant === 'cancel' || props.variant === 'oath-cancel');
const placement = computed(() => {
  const { target, source } = props;
  const direction = source && source.x < target.x ? -1 : 1;
  const depth = Math.max(.74, Math.min(1.32, target.fxScale ?? 1));
  const x = target.x * 10 + direction * (preparation.value ? 0 : 13 * depth);
  const y = (target.y * .44 + target.feet * .56) * 6;
  return { body: `translate(${x} ${y}) scale(${depth})`,
    ground: `translate(${target.groundX * 10} ${target.feet * 6}) scale(${depth})`,
    face: `scale(${direction} 1)` };
});
const pieces = [
  { x: 23, y: -16, dx: 19, dy: -26 }, { x: 30, y: -6, dx: 25, dy: -6 },
  { x: 31, y: 7, dx: 29, dy: 8 }, { x: 22, y: 17, dx: 15, dy: 18 },
];
</script>

<template>
  <svg class="guard-signature" :class="{ 'guard-signature--animated': animated }" :data-guard-signature="variant"
    :style="{ '--guard-beat': `${duration}ms` }" viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g class="guard-envelope">
      <g v-if="preparation" :transform="placement.ground">
        <ellipse class="guard-ground" rx="39" ry="9" />
        <path class="guard-ground-edge" d="M-39 4Q0 16 39 4M-23 11l-9 4m55-4 9 4" />
      </g>
      <g :transform="placement.body">
        <g :transform="placement.face">
          <g v-if="preparation" class="guard-lift">
            <path class="guard-face" d="M0-33 27-22v17Q25 12 0 23-25 12-27-5v-17Z" />
            <path class="guard-metal" d="M0-25 19-17v13Q16 9 0 17-16 9-19-4v-13ZM0-28v46" />
            <path v-if="variant === 'brace'" class="guard-brace" d="M-30-13l9-10m42 0 9 10M-36 5l14 10m44 0 14-10M-8-4 0-12 8-4 0 4Z" />
            <g v-if="oath" class="oath-crest">
              <path class="oath-leaf" d="M-25 9Q-41-6-35-27Q-22-21-26-12M25 9Q41-6 35-27Q22-21 26-12M-19 18-11 24 0 29 11 24 19 18" />
              <path class="oath-star" d="M0-24 4-11 15-6 4-2 0 12-4-2-15-6-4-11Z" />
            </g>
          </g>
          <g v-else class="guard-contact">
            <path class="guard-catch" d="M8-29Q33-20 34-1T9 24Q22 10 21-1 20-16 8-29Z" />
            <path class="guard-metal" d="M14-24Q32-11 30 1Q29 15 13 22M35-20l8-6m-2 24h13m-13 18 7 7" />
            <path v-if="variant !== 'catch'" class="guard-brace guard-cover" d="M4-32-12-26-16-12v13l7 16 13 8M38-15 44-1 38 12" />
            <path v-if="cancelled" class="guard-seal" d="M23-10 33-1 23 8 13-1Z" />
            <g v-if="oath" class="oath-lock">
              <path class="oath-leaf" d="M6-39Q37-32 44-12M44 11Q36 31 7 37M17-26l7-7 16 15 7-1M17 25l7 7 16-15 7 1" />
              <path class="oath-star" d="M23-15 27-6 36-1 27 3 23 13 19 3 10-1 19-6Z" />
              <path class="oath-leaf" d="M48-22l9-5M55-8l13-3M55 8l13 3M48 22l9 5" />
            </g>
          </g>
          <g v-if="!preparation && !cancelled">
            <g v-for="(piece,i) in pieces" :key="i" :transform="`translate(${piece.x} ${piece.y})`">
              <path class="guard-chip" d="M-3-1 2-3 4 0 0 2Z" :style="{ '--chip-x': `${piece.dx}px`, '--chip-y': `${piece.dy}px` }" />
            </g>
          </g>
        </g>
      </g>
    </g>
  </svg>
</template>

<style scoped>
.guard-signature { position:absolute; inset:0; width:100%; height:100%; overflow:hidden; pointer-events:none; --guard-light:#ffebbe; --guard-rim:#d8aa71; }
[data-guard-signature='brace'],[data-guard-signature='interpose'] { --guard-light:#ffddaa; --guard-rim:#e7a26e; }
[data-guard-signature='cancel'] { --guard-light:#fff9de; --guard-rim:#ffe09a; }
[data-guard-signature^='oath-'] { --guard-light:#fff0c7; --guard-rim:#ffc385; }
.oath-leaf { fill:none; stroke:#ffc385; stroke-width:1.75; }
.oath-star { fill:#fff4d2; stroke:#ffc385; stroke-width:1; }
.guard-signature path,.guard-signature ellipse { vector-effect:non-scaling-stroke; stroke-linecap:round; stroke-linejoin:round; }
.guard-ground { fill:#ffcea222; stroke:var(--guard-rim); stroke-width:1.35; }
.guard-ground-edge,.guard-metal,.guard-brace { fill:none; stroke:var(--guard-light); stroke-width:1.5; }
.guard-face,.guard-catch { fill:#885b493a; stroke:var(--guard-rim); stroke-width:1.9; }
.guard-cover { stroke-width:2; }
.guard-chip,.guard-seal { fill:var(--guard-light); stroke:none; }
@media(prefers-reduced-motion:no-preference) {
  .guard-signature--animated .guard-envelope { animation:guard-fade var(--guard-beat) ease-out both; }
  .guard-signature--animated .guard-lift { animation:guard-lift calc(var(--guard-beat) * .70) ease-out both; }
  .guard-signature--animated .guard-contact { animation:guard-catch calc(var(--guard-beat) * .62) ease-out both; }
  .guard-signature--animated .oath-crest { animation:oath-draw calc(var(--guard-beat) * .82) ease-out both; }
  .guard-signature--animated .oath-lock { animation:oath-lock var(--guard-beat) ease-out both; }
  .guard-signature--animated .guard-chip { animation:guard-chip calc(var(--guard-beat) * .80) ease-out both; }
}
@keyframes guard-fade { 0% { opacity:.65; } 20%,52% { opacity:1; } 100% { opacity:0; } }
@keyframes guard-lift { from { translate:0 12px; scale:.8 .62; } to { translate:0 0; scale:1; } }
@keyframes guard-catch { 0% { scale:.68 1.08; } 38% { scale:1.06 .98; } 75%,100% { scale:1; } }
@keyframes guard-chip { 0% { opacity:.7; } 28% { opacity:1; } 100% { translate:var(--chip-x) var(--chip-y); opacity:0; } }
@keyframes oath-draw { 0% { opacity:0; translate:0 10px; } 35%,100% { opacity:1; translate:0 0; } }
@keyframes oath-lock { 0% { opacity:.9; translate:7px 0; } 28% { opacity:1; translate:0 0; } 100% { opacity:0; translate:0 0; } }
</style>
