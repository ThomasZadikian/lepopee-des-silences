<script setup lang="ts">
import { computed } from 'vue';
import type { StandProudVariant } from './battle';

type FloorAnchor = { groundX: number; feet: number };
const props = defineProps<{
  source: FloorAnchor;
  target: FloorAnchor;
  variant: StandProudVariant;
  duration: number;
  animated: boolean;
}>();

const direction = computed(() => props.target.groundX < props.source.groundX ? -1 : 1);
const stationary = computed(() => props.variant === 'gold-guard');
const groundedStyle = computed(() => {
  const approach = direction.value;
  const beside = (x: number) => `${Math.min(96, Math.max(4, x))}%`;
  return {
    '--direction': approach,
    '--origin-x': beside(props.source.groundX + approach * 2.8),
    '--origin-y': `${props.source.feet}%`,
    '--contact-x': stationary.value ? beside(props.source.groundX + approach * 3.6)
      : beside(props.target.groundX - approach * 3.6),
    '--contact-y': `${props.target.feet}%`,
    '--duration': `${props.duration}ms`,
  };
});
</script>

<template>
  <div class="stand-proud" :class="{ animated: animated && !stationary }" :style="groundedStyle" :data-stand-proud="variant" aria-hidden="true">
    <svg viewBox="0 0 124 142">
      <g class="figure">
        <!-- Segmented, hand-drawn silhouettes match the cel-shaded stage. No
             combatant, hit zone, rig slot or asset file is created for the spell. -->
        <ellipse cx="60" cy="135" rx="35" ry="5" class="shadow" />
        <path class="aura" d="M56 133Q28 114 28 75T54 12M83 115Q100 86 83 63T73 25M32 63l-8 9m72 17 10-9m-64-50-8 8" />
        <path class="outline dark" d="m52 85-10 21-18 17 9 10 24-16 12-29m-3-3 14 17 4 25-11 5-7-22-17-15" />
        <path class="mid" d="m45 104 11 3-10 12-13 8-3-4zm22-12 9 10 5 19-6 2-6-13-7-9z" />
        <path class="outline mid" d="m49 48-15 4-8 24 6 6 12-20 11 8 8-11z" />
        <path class="outline dark" d="m49 44 14-8 18 10 4 16-11 9-5 19-22 8-5-13 4-17-9-9z" />
        <path class="light" d="m57 43 7-6 15 11 2 11-12 8-7 12-13 5 7-17-10-12z" />
        <path class="mid" d="m68 66-6 16-12 9 18-3 9-21z" />
        <path class="outline dark" d="M53 38 51 24l5-12 12 3 10 12-3 12-9 10-10-6Z" />
        <path class="light" d="M55 25 61 10l10 9 6 10-11 3-11-3Z" />
        <path class="eye" d="m64 32 12-3-2 5-10 2z" />
        <path v-if="variant === 'restoration'" class="reconstruction"
          d="m99 87 13-9 5 17-11 13-10-10 3-11 13-9m-6 30 3-14 8 1m-21 3 13-4" />
        <path v-if="stationary" class="ward" d="M75 64 101 54l15 7-4 22-16 20-19-24zM85 67l15-6v15h9m-9 0v15m0-15h-9" />
        <g class="arm">
          <path class="outline mid" d="m70 48 10-4 12 10 5-1 13-9 9 2 1 10-21 11-10-1-15-6z" />
          <path class="light" d="m77 48 9 4 7 9 9-4-10 8-12-5-6-7zm32 0 6 1 1 5-10 4-4-3z" />
          <path class="eye" d="m109 47 7 1 1 3-7 1z" />
        </g>
      </g>
    </svg>
  </div>
</template>

<style scoped>
.stand-proud {
  position: absolute;
  z-index: 7;
  left: var(--contact-x);
  top: var(--contact-y);
  width: clamp(54px, 6.5%, 130px);
  transform: translate(-50%, -97%);
  pointer-events: none;
  opacity: .9;
  --dark: #232746;
  --mid: #625e99;
  --light: #a7e8d7;
  --glow: #e2fff0;
}
.stand-proud[data-stand-proud='heal'] {
  --mid: #3d8b7b;
  --light: #aff2b9;
  --glow: #ffedb3;
}
.stand-proud[data-stand-proud^='gold-'] {
  --dark: #50334b;
  --mid: #b38740;
  --light: #fbd477;
  --glow: #fff3bb;
}
.reconstruction, .ward { fill: var(--dark); stroke: var(--glow); stroke-width: 1.7; stroke-linejoin: round; }
.reconstruction { opacity: 0; }
.animated .reconstruction { animation: apparition-rebuild var(--duration) linear both; }
.stand-proud[data-stand-proud='restoration']:not(.animated) .reconstruction { opacity: .9; }
svg { display: block; width: 100%; overflow: visible; filter: drop-shadow(0 0 7px #b4e7ed99); }
.figure { transform-box: view-box; transform-origin: 50% 95%; scale: var(--direction) 1; }
.outline { stroke: #151929; stroke-width: 2; stroke-linejoin: round; }
.dark { fill: var(--dark); }
.mid { fill: var(--mid); }
.light { fill: var(--light); }
.eye { fill: var(--glow); }
.shadow { fill: #10233d; opacity: .4; }
.aura { fill: none; stroke: var(--glow); stroke-width: 1.5; stroke-linecap: round; opacity: .72; }
.arm { transform-box: view-box; transform-origin: 59% 37%; }
.animated { animation: apparition-flight var(--duration) linear both; }
.animated .arm { animation: apparition-strike var(--duration) linear both; }
@keyframes apparition-flight {
  0% { left: var(--origin-x); top: var(--origin-y); opacity: 0; scale: .8; }
  14% { opacity: .9; scale: .95; }
  46%, 54% { left: var(--contact-x); top: var(--contact-y); opacity: 1; scale: 1; }
  72% { left: var(--contact-x); top: var(--contact-y); opacity: .85; scale: 1; }
  100% { left: var(--contact-x); top: var(--contact-y); opacity: 0; scale: .94; }
}
@keyframes apparition-strike {
  0%, 27% { rotate: 40deg; }
  43% { rotate: 28deg; }
  54%, 62% { rotate: 0deg; }
  82%, 100% { rotate: 19deg; }
}
@keyframes apparition-rebuild {
  0%, 48% { opacity: 0; scale: .7; }
  59%, 81% { opacity: .9; scale: 1; }
  100% { opacity: 0; scale: 1; }
}
@media (prefers-reduced-motion: reduce) {
  .animated, .animated .arm, .animated .reconstruction { animation: none; }
  .animated .reconstruction { opacity: .9; }
}
</style>
