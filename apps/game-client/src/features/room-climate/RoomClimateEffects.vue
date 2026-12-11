<script setup lang="ts">
import { computed } from 'vue';
import type { CSSProperties } from 'vue';

import type { RoomClimateStateDto } from '../runs/types/runTypes';

type ParticleStyle = CSSProperties & Record<`--${string}`, string>;
type WeatherParticle = 'rain-drop' | 'hail-stone' | 'heat-mote' | 'grey-wisp'
  | 'calm-mote' | 'fog-bank' | 'storm-drop' | 'ash-flake' | 'violet-drop';

const props = withDefaults(defineProps<{
  climate?: RoomClimateStateDto | null;
  motion?: boolean;
  surface?: 'exploration' | 'combat';
}>(), { motion: true, surface: 'exploration' });

// Presentation only: the Catalog/Game Engine own the condition and combat effects.
// Both views draw a bounded, deterministic population; no timers or per-frame JS.
const profiles = {
  Grey: { modifier: 'grey', particle: 'grey-wisp', count: 9, seconds: 12, spread: 5 },
  Rain: { modifier: 'rain', particle: 'rain-drop', count: 42, seconds: 1.7, spread: 1.3 },
  Hail: { modifier: 'hail', particle: 'hail-stone', count: 28, seconds: 1.2, spread: .9 },
  Heatwave: { modifier: 'heatwave', particle: 'heat-mote', count: 15, seconds: 5.2, spread: 4.1 },
  Accalmie: { modifier: 'accalmie', particle: 'calm-mote', count: 16, seconds: 8, spread: 4 },
  Brume: { modifier: 'brume', particle: 'fog-bank', count: 7, seconds: 16, spread: 7 },
  Orage: { modifier: 'orage', particle: 'storm-drop', count: 36, seconds: 1.15, spread: .85 },
  PluieDeCendres: { modifier: 'pluie-de-cendres', particle: 'ash-flake', count: 32, seconds: 10, spread: 9 },
  PluieViolacee: { modifier: 'pluie-violacee', particle: 'violet-drop', count: 32, seconds: 2.8, spread: 1.8 },
} satisfies Record<string, { modifier: string; particle: WeatherParticle; count: number; seconds: number; spread: number }>;

const kind = computed(() => {
  const raw = typeof props.climate === 'string' ? props.climate : props.climate?.type ?? props.climate?.key;
  const normalized = raw?.trim().toLowerCase().replace(/[-_ ]/g, '');
  return (Object.keys(profiles) as (keyof typeof profiles)[]).find(key => key.toLowerCase() === normalized);
});
const profile = computed(() => kind.value ? profiles[kind.value] : undefined);

function particleStyle(index: number, seconds: number, spread: number): ParticleStyle {
  const duration = seconds + (index * .73 % spread);
  return {
    '--x': `${(index * 37 + 3) % 103}%`,
    '--y': `${(index * 23 + 5) % 91}%`,
    '--delay': `${-(index * .631 % duration)}s`,
    '--duration': `${duration}s`,
    '--scale': `${.6 + (index * 19 % 31) / 40}`,
  };
}
</script>

<template>
  <div v-if="profile" class="rce-root"
    :class="[`rce-root--${profile.modifier}`, { 'rce-root--still': !motion }]"
    :data-climate-effect="kind" :data-weather-layer="surface" aria-hidden="true">
    <template v-if="kind === 'Heatwave'">
      <span class="rce-heat-beams" />
      <span class="rce-heat-shimmer" />
      <span class="rce-heat-reflection" />
    </template>
    <span v-if="kind === 'Accalmie'" class="rce-light-rays" />

    <svg v-if="kind === 'Orage'" class="rce-storm-fork" viewBox="0 0 120 160" fill="none">
      <path d="M75 5 36 42 65 51 24 105 53 99 32 148M54 68 87 81 83 105 105 123M66 14 95 25 86 43" />
    </svg>

    <span v-for="index in profile.count" :key="`${kind}:${index}`"
      class="rce-particle" :class="`rce-${profile.particle}`"
      :style="particleStyle(index, profile.seconds, profile.spread)" />

    <span v-for="index in (kind === 'Rain' || kind === 'PluieViolacee' ? 5 : 0)"
      :key="`ripple:${index}`" class="rce-ripple"
      :style="particleStyle(index, 2.8, 1.7)" />
  </div>
</template>

<style scoped>
.rce-root {
  position: absolute;
  inset: 0;
  z-index: 0;
  overflow: hidden;
  pointer-events: none;
  user-select: none;
  container-type: size;
  contain: layout paint;
}
.rce-root::before {
  content: '';
  position: absolute;
  inset: 0;
  background: var(--weather-light);
}
.rce-particle {
  position: absolute;
  top: var(--y);
  left: var(--x);
  animation-duration: var(--duration);
  animation-delay: var(--delay);
  animation-iteration-count: infinite;
}
.rce-rain-drop, .rce-storm-drop, .rce-violet-drop {
  width: 1px;
  height: calc(var(--length) * var(--scale));
  background: linear-gradient(transparent, var(--drop));
  transform: rotate(var(--angle));
  animation-name: rce-fall;
  animation-timing-function: linear;
}

/* Water: silver sheets and small reflections on the floor. */
.rce-root--rain {
  --weather-light: linear-gradient(170deg, #90bbdf36, transparent 53%, #71b6d611);
  --drop: #c1e6ffb0;
  --length: 37px;
  --angle: 16deg;
  --wind: -15cqw;
  --ring: #b7eeff70;
}
.rce-ripple {
  position: absolute;
  left: var(--x);
  top: calc(64% + var(--y) * .32);
  width: clamp(12px, 4vw, 52px);
  height: clamp(4px, .7vw, 12px);
  border: 1px solid var(--ring);
  border-radius: 50%;
  opacity: .44;
  animation: rce-ripple var(--duration) ease-out var(--delay) infinite;
}

/* Hail: angular icy grains, with a brief bounce rather than a flash. */
.rce-root--hail { --weather-light: radial-gradient(75% 68% at 67% 5%, #c0e8ff37, transparent 72%); }
.rce-hail-stone {
  width: calc(6px * var(--scale));
  height: calc(8px * var(--scale));
  clip-path: polygon(53% 0, 100% 32%, 76% 93%, 27% 100%, 0 44%);
  background: linear-gradient(150deg, #f8ffffd9 20%, #8ec0dc81 57%, #fff8 64%);
  animation-name: rce-hail;
  animation-timing-function: cubic-bezier(.36,.03,.77,.53);
}

/* Canicule is a shaft of sunlight breaking across the room, not a sun icon.
   Only opacity and transforms move; there is no blur of the scene or the HUD. */
.rce-root--heatwave {
  --weather-light: linear-gradient(155deg, #ed9e3b36, #ffa94d15 41%, transparent 68%),
    linear-gradient(0deg, #e87c2827, transparent 41%);
}
.rce-heat-beams {
  position: absolute;
  inset: -8% -18% 0 -12%;
  background:
    linear-gradient(123deg, transparent 21%, #ffe6ae54 27%, #ffcd7a38 31%, transparent 37%),
    linear-gradient(125deg, transparent 39%, #ffda8b40 44%, #ffc26f22 48%, transparent 53%),
    linear-gradient(128deg, transparent 58%, #ffd99629 64%, transparent 71%);
  mask-image: linear-gradient(180deg, #000 8%, #000b 57%, transparent 98%);
  opacity: .73;
  animation: rce-heat-light 10s ease-in-out infinite alternate;
}
.rce-heat-shimmer {
  position: absolute;
  inset: 44% -12% -10%;
  background: repeating-linear-gradient(3deg, transparent 0 24px, #ffbf5036 30px, #ffe2a324 34px, transparent 45px 67px);
  mask-image: radial-gradient(68% 71% at 51% 64%, #000, transparent 88%);
  opacity: .46;
  animation: rce-heat-wave 6s ease-in-out -.8s infinite alternate;
}
.rce-heat-reflection {
  position: absolute;
  inset: 55% -8% -10%;
  background:
    radial-gradient(ellipse at 42% 60%, #ffc56850, #ff9a3830 25%, transparent 58%),
    radial-gradient(ellipse at 72% 45%, #ffd6933a, transparent 38%);
  opacity: .54;
  animation: rce-heat-reflection 8s ease-in-out -2.5s infinite alternate;
}
.rce-heat-mote, .rce-calm-mote {
  width: calc(4px * var(--scale));
  height: calc(4px * var(--scale));
  border-radius: 50%;
  background: var(--mote);
  opacity: .5;
  animation-name: rce-float;
  animation-timing-function: ease-in-out;
  animation-direction: alternate;
}
.rce-root--heatwave { --mote: #ffce7abb; }
.rce-heat-mote {
  top: calc(44% + var(--y) * .5);
  animation-name: rce-heat-rise;
  animation-direction: normal;
}
.rce-root--accalmie {
  --weather-light: radial-gradient(62% 74% at 51% -3%, #fff8dc54, #eff4ce14 49%, transparent 76%);
  --mote: #fff6cfdb;
}
.rce-calm-mote {
  width: calc(9px * var(--scale));
  height: calc(9px * var(--scale));
  clip-path: polygon(50% 0, 60% 41%, 100% 50%, 60% 60%, 50% 100%, 41% 60%, 0 50%, 41% 41%);
}
.rce-light-rays {
  position: absolute;
  inset: -2% -2% 0;
  background:
    linear-gradient(106deg, transparent 33%, #fff8dc48 40%, #fff8dc24 46%, transparent 51%),
    linear-gradient(111deg, transparent 53%, #fff8dc36 57%, #fff8dc24 61%, transparent 67%),
    linear-gradient(116deg, transparent 68%, #edf3cb22 72%, transparent 77%);
  mask-image: radial-gradient(82% 115% at 49% 1%, #000, transparent 85%);
  animation: rce-gentle-pulse 12s ease-in-out infinite;
}

/* Overcast hangs above the room; mist moves along its floor. */
.rce-root--grey {
  --weather-light: linear-gradient(180deg, #34425471, #67737d13 53%, transparent);
}
.rce-grey-wisp {
  top: calc(-10% + var(--y) * .37);
  left: calc(var(--x) - 16%);
  width: 44%;
  height: calc(29% * var(--scale));
  opacity: .65;
  background: radial-gradient(ellipse at 45% 60%, #8d9bac78, #7281953d 39%, transparent 70%);
  animation-name: rce-cloud;
  animation-direction: alternate;
  animation-timing-function: ease-in-out;
}
.rce-root--brume {
  --weather-light: linear-gradient(0deg, #9fc2cb51, #a9bacd28 29%, transparent 62%);
}
.rce-fog-bank {
  top: calc(55% + var(--y) * .42);
  left: calc(var(--x) - 29%);
  width: 59%;
  height: calc(28% * var(--scale));
  opacity: .62;
  background: radial-gradient(ellipse at 45% 66%, #bedfe5a9, #9db8ce61 36%, transparent 72%);
  animation-name: rce-fog;
  animation-direction: alternate;
  animation-timing-function: ease-in-out;
}

/* Storm: strong rain and a localized, low-frequency electrical glow, not a strobe. */
.rce-root--orage {
  --weather-light: radial-gradient(70% 77% at 73% 0%, #7174bc68, #3d466e2c 46%, transparent 74%);
  --drop: #acbbf4b4;
  --length: 58px;
  --angle: 26deg;
  --wind: -21cqw;
}
.rce-storm-fork {
  position: absolute;
  top: 1%;
  right: 12%;
  width: 19%;
  height: 48%;
  opacity: .32;
  color: #d3dcffab;
  animation: rce-storm-glow 11s ease-in-out infinite;
}
.rce-storm-fork path {
  stroke: currentColor;
  stroke-width: 1.25;
  stroke-linecap: round;
  stroke-linejoin: round;
  vector-effect: non-scaling-stroke;
}

/* Ash swirls in warm smoke; the purple rain leaves violet echoes at ground level. */
.rce-root--pluie-de-cendres {
  --weather-light: radial-gradient(69% 90% at 14% 6%, #e2896355, transparent 77%),
    linear-gradient(0deg, #bf68552d, transparent 55%);
}
.rce-ash-flake {
  width: calc(6px * var(--scale));
  height: calc(4px * var(--scale));
  border-radius: 58% 32% 65% 35%;
  background: linear-gradient(115deg, #edb498c2, #c6896f92);
  opacity: .7;
  animation-name: rce-ash;
  animation-timing-function: ease-in-out;
}
.rce-root--pluie-violacee {
  --weather-light: radial-gradient(80% 75% at 29% 0%, #a88cf851, transparent 78%),
    linear-gradient(0deg, #7454a535, transparent 44%);
  --drop: #d8a4ffbf;
  --length: 28px;
  --angle: 12deg;
  --wind: -8cqw;
  --ring: #dda6f7a3;
}
.rce-violet-drop { width: 2px; border-radius: 70%; }
.rce-root--pluie-violacee .rce-ripple { border-style: dashed; }

.rce-root:not(.rce-root--still) :is(.rce-rain-drop, .rce-storm-drop, .rce-violet-drop, .rce-hail-stone, .rce-ash-flake) {
  top: -11%;
}

@keyframes rce-fall {
  from { transform: translate3d(0, 0, 0) rotate(var(--angle)); }
  to { transform: translate3d(var(--wind), 115cqh, 0) rotate(var(--angle)); }
}
@keyframes rce-hail {
  0% { transform: translate3d(0, 0, 0) rotate(21deg); }
  75% { transform: translate3d(-12cqw, 99cqh, 0) rotate(41deg); opacity: .8; }
  86% { transform: translate3d(-14cqw, 93cqh, 0) rotate(110deg); }
  100% { transform: translate3d(-15cqw, 103cqh, 0) rotate(225deg); opacity: 0; }
}
@keyframes rce-ash {
  0% { transform: translate3d(0,0,0) rotate(-35deg); opacity: .35; }
  48% { transform: translate3d(7cqw, 48cqh, 0) rotate(86deg); opacity: .8; }
  100% { transform: translate3d(3cqw, 112cqh, 0) rotate(169deg); opacity: .35; }
}
@keyframes rce-ripple {
  0% { transform: scale(.2); opacity: 0; }
  21% { opacity: .57; }
  100% { transform: scale(1.7); opacity: 0; }
}
@keyframes rce-float {
  from { transform: translate3d(-10px,16px,0); opacity: .2; }
  to { transform: translate3d(18px,-42px,0); opacity: .76; }
}
@keyframes rce-cloud {
  from { transform: translate3d(-10%,0,0); opacity: .45; }
  to { transform: translate3d(17%,5%,0); opacity: .74; }
}
@keyframes rce-fog {
  from { transform: translate3d(-13%,7%,0) scale(.93); opacity: .43; }
  to { transform: translate3d(26%,-6%,0) scale(1.16); opacity: .83; }
}
@keyframes rce-heat-light {
  from { transform: translate3d(-6%, -2%, 0) skewX(-5deg); opacity: .48; }
  to { transform: translate3d(9%, 2%, 0) skewX(8deg); opacity: .94; }
}
@keyframes rce-heat-wave {
  from { transform: translate3d(-5%, 6%, 0) skewX(-6deg); opacity: .28; }
  to { transform: translate3d(6%, -11%, 0) skewX(7deg); opacity: .69; }
}
@keyframes rce-heat-reflection {
  from { transform: translate3d(-9%, 1%, 0) scaleX(.9); opacity: .4; }
  to { transform: translate3d(5%, -3%, 0) scaleX(1.09); opacity: .68; }
}
@keyframes rce-heat-rise {
  0% { transform: translate3d(-11px, 9px, 0); opacity: 0; }
  24% { opacity: .73; }
  60% { transform: translate3d(9px, -38px, 0); opacity: .47; }
  100% { transform: translate3d(24px, -88px, 0); opacity: 0; }
}
@keyframes rce-gentle-pulse {
  0%, 100% { opacity: .67; transform: scale(.97); }
  50% { opacity: 1; transform: scale(1.06); }
}
@keyframes rce-storm-glow {
  0%, 47%, 100% { opacity: .08; }
  52% { opacity: .42; }
  57% { opacity: .22; }
  62% { opacity: .51; }
  80% { opacity: .12; }
}

.rce-root--still > * { animation: none; }
@media (prefers-reduced-motion: reduce) {
  .rce-root > * { animation: none; }
  .rce-root:not(.rce-root--still) :is(.rce-rain-drop, .rce-storm-drop, .rce-violet-drop, .rce-hail-stone, .rce-ash-flake) {
    top: var(--y);
  }
}
</style>
