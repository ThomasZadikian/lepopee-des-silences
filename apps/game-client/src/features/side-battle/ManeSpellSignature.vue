<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';

const props = defineProps<{
  variant: 'vengeance-armed' | 'vengeance-retaliation' | 'pity' | 'brotherly-love';
  point: BattleAnchors[string];
  animated: boolean;
  duration: number;
}>();

const contact = computed(() => {
  const { groundX, y, feet, fxScale = 1 } = props.point;
  const depth = Math.max(.72, Math.min(1.3, fxScale));
  return `translate(${groundX * 10} ${(y * .4 + feet * .6) * 6}) scale(${depth})`;
});
const style = computed(() => ({ '--mane-time': `${props.duration}ms` }));

// Light stays localized to the recipient. Each direction is authored and stable across replays.
const dust = [
  { x: -49, y: 6, dx: -25, dy: -19, angle: -31 },
  { x: -30, y: -16, dx: -18, dy: -26, angle: 12 },
  { x: -13, y: -38, dx: -9, dy: -23, angle: -11 },
  { x: 16, y: -28, dx: 13, dy: -25, angle: 21 },
  { x: 34, y: -15, dx: 18, dy: -29, angle: -21 },
  { x: 43, y: 7, dx: 23, dy: -21, angle: 35 },
];
</script>

<template>
  <svg class="mane-signature" :class="{ 'mane-signature--animated': animated }" :style="style"
    :data-mane-signature="variant" viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g class="signature-contact" :transform="contact">
      <g v-if="variant === 'vengeance-armed'" class="signature-ward">
        <path class="signature-ward__halo" d="M-46 33Q-86 11-68-25Q-57-52-28-67L0-56L28-67Q57-52 68-25Q86 11 46 33Q25 47 0 51Q-25 47-46 33Z" />
        <path class="signature-ward__line" pathLength="1"
          d="M-53 24Q-76 8-65-22Q-54-47-28-60L0-48L28-60Q54-47 65-22Q76 8 53 24M-40 36Q-24 47 0 50Q24 47 40 36" />
        <path class="signature-inlay" d="M-48-20Q-38-37-27-43L0-32L27-43Q38-37 48-20M-32 31Q-18 40 0 41Q18 40 32 31" />
        <path class="signature-gem" d="M-8-47 0-58 8-47 0-39Z M-62 7-68 1-62-6-56 1Z M62 7 68 1 62-6 56 1Z" />
      </g>

      <g v-else-if="variant === 'vengeance-retaliation'" class="signature-strike">
        <path class="signature-strike__flare" d="M-68 27Q-42 2 1-7L-12-17Q26-18 67-47L48-18Q24 0 7 0L13 10Q-39 13-68 27Z" />
        <path class="signature-strike__edge" pathLength="1" d="M-69 27Q-42 2 1-7L-12-17Q30-19 68-47" />
        <path class="signature-inlay" d="M-50 37Q-27 21-1 20M24 7Q48-2 64-18M-19-24-11-28" />
        <path class="signature-gem" d="M-2-2 2-10 6-2 2 3Z M65-41 68-50 72-44 68-38Z" />
      </g>

      <g v-else-if="variant === 'pity'" class="signature-pin">
        <path class="signature-pin__bracket" d="M-47-30-56-20-56-3M47-30 56-20 56-3M-55 13-55 22-45 33M55 13 55 22 45 33" />
        <g class="signature-needle">
          <path class="signature-pin__light" d="M0-82Q18-50 7-33L0-12-7-33Q-18-50 0-82Z" />
          <path class="signature-pin__edge" d="M0-71Q11-49 4-36L0-22Q-11-45 0-71ZM0-64V-29" />
        </g>
        <path class="signature-pin__seal" d="M-24 7-13-5 0 7 13-5 24 7M-10 12 0 23 10 12M-30-1-38 8-30 18M30-1 38 8 30 18" />
      </g>

      <g v-else class="signature-embrace">
        <path class="signature-embrace__veil" d="M0 39Q-76 19-64-35Q-41-58-15-57L0-45L15-57Q41-58 64-35Q76 19 0 39Z" />
        <path class="signature-embrace__rim" pathLength="1"
          d="M0 39Q-76 19-64-35Q-41-58-15-57L0-45L15-57Q41-58 64-35Q76 19 0 39Z" />
        <path class="signature-renewal" d="M0 16Q-22 1-18-8Q-12-20 0-10Q12-20 18-8Q22 1 0 16ZM0-3V8M-5 3H5" />
        <path class="signature-strength" d="M-45 3-34-10-23 3M-41 13-34 5-27 13M23 3 34-10 45 3M27 13 34 5 41 13" />
      </g>

      <g v-for="(speck, index) in dust" :key="index" class="signature-dust"
        :transform="`translate(${speck.x} ${speck.y}) rotate(${speck.angle})`">
        <path d="M0-4 2.5 0 0 4-2.5 0Z" :style="{ '--dx': `${speck.dx}px`,
          '--dy': `${speck.dy}px`, '--delay': `${index * 24}ms` }" />
      </g>
    </g>
  </svg>
</template>

<style scoped>
.mane-signature {
  position:absolute; inset:0; width:100%; height:100%; overflow:hidden; pointer-events:none;
  --mane-light:#ffebb9; --mane-color:#f1ab6b;
}
.mane-signature[data-mane-signature='pity'] { --mane-light:#fbecff; --mane-color:#d6a5ed; }
.mane-signature[data-mane-signature='brotherly-love'] { --mane-light:#e4ffea; --mane-color:#9eeac6; }
.signature-contact path { vector-effect:non-scaling-stroke; stroke-linejoin:round; stroke-linecap:round; }
.signature-ward__halo,.signature-pin__light,.signature-embrace__veil {
  fill:color-mix(in srgb,var(--mane-color) 12%,transparent);
}
.signature-ward__line,.signature-strike__edge,.signature-pin__edge,
.signature-embrace__rim,.signature-renewal {
  fill:none; stroke:var(--mane-light); stroke-width:1.75;
  filter:drop-shadow(0 0 4px var(--mane-color));
}
.signature-inlay,.signature-pin__bracket,.signature-pin__seal {
  fill:none; stroke:var(--mane-color); stroke-width:1.15; opacity:.72;
}
.signature-ward__line,.signature-strike__edge,.signature-embrace__rim { stroke-dasharray:1 0; }
.signature-strike__flare { fill:color-mix(in srgb,var(--mane-color) 53%,transparent); }
.signature-pin__seal { stroke-width:2; }
.signature-renewal { fill:#3263545c; }
.signature-strength { fill:none; stroke:#ffe4a8; stroke-width:2; filter:drop-shadow(0 0 3px #ffd289); }
.signature-gem,.signature-dust path { fill:var(--mane-light); }
.signature-dust path { opacity:.62; }
[data-mane-signature='vengeance-armed'] .signature-dust { opacity:.66; }

@media (prefers-reduced-motion:no-preference) {
  .mane-signature--animated .signature-ward,
  .mane-signature--animated .signature-embrace {
    animation:mane-outline var(--mane-time) ease-out both;
  }
  .mane-signature--animated :is(.signature-ward__line,.signature-embrace__rim) {
    animation:mane-draw var(--mane-time) ease-out both;
  }
  .mane-signature--animated .signature-strike {
    animation:mane-return var(--mane-time) ease-out both;
  }
  .mane-signature--animated .signature-strike__edge {
    animation:mane-draw var(--mane-time) cubic-bezier(.15,.64,.26,1) both;
  }
  .mane-signature--animated .signature-pin { animation:mane-focus var(--mane-time) ease both; }
  .mane-signature--animated .signature-needle { animation:mane-needle var(--mane-time) ease both; }
  .mane-signature--animated .signature-renewal { animation:mane-renew var(--mane-time) ease-out both; }
  .mane-signature--animated .signature-strength { animation:mane-strength var(--mane-time) ease-out both; }
  .mane-signature--animated .signature-dust path {
    animation:mane-speck calc(var(--mane-time) * .8) ease-out var(--delay) both;
  }
  .mane-signature--animated[data-mane-signature='pity'] .signature-dust {
    animation:mane-pity-specks var(--mane-time) ease-out both;
  }
}
@keyframes mane-outline { 0% { opacity:0; } 24%,66% { opacity:1; } 100% { opacity:0; } }
@keyframes mane-draw {
  0% { stroke-dasharray:0 1; }
  41%,100% { stroke-dasharray:1 0; }
}
@keyframes mane-return {
  0% { opacity:0; translate:-12px 9px; }
  18%,47% { opacity:1; translate:0 0; }
  100% { opacity:0; translate:9px -5px; }
}
@keyframes mane-focus { 0% { opacity:0; } 20%,63% { opacity:1; } 100% { opacity:0; } }
@keyframes mane-needle {
  0% { opacity:0; translate:0 -16px; }
  24% { opacity:1; translate:0 -15px; }
  48%,64% { opacity:1; translate:0 3px; }
  100% { opacity:0; translate:0 6px; }
}
@keyframes mane-renew {
  0%,13% { opacity:0; translate:0 10px; }
  37%,69% { opacity:1; translate:0 0; }
  100% { opacity:0; translate:0 -3px; }
}
@keyframes mane-strength {
  0%,39% { opacity:0; translate:0 6px; }
  56%,73% { opacity:1; translate:0 -3px; }
  100% { opacity:0; translate:0 -9px; }
}
@keyframes mane-speck {
  0% { opacity:0; translate:0 7px; }
  38% { opacity:.86; }
  100% { opacity:0; translate:var(--dx) var(--dy); }
}
@keyframes mane-pity-specks { 0%,35% { opacity:0; } 53%,72% { opacity:1; } 100% { opacity:0; } }
</style>
