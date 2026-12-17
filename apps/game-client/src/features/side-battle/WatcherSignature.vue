<script setup lang="ts">
import { computed } from 'vue';
import type { BattleAnchors } from './formation';
import type { WatcherSignature } from './watcherSignatureEffects';

const props = defineProps<{
  variant: WatcherSignature;
  target: BattleAnchors[string];
  source?: BattleAnchors[string];
  animated: boolean;
  duration: number;
}>();

const isWard = computed(() => ['ward', 'ward-mirror', 'grace'].includes(props.variant));
const isInquisition = computed(() => ['inquisition', 'sentence'].includes(props.variant));
const projection = computed(() => {
  const { target, source, variant } = props;
  const x = target.groundX * 10, floor = target.feet * 6;
  // Keep the readable contour below the floating impact/reaction text.
  const body = (target.y * .14 + target.feet * .86) * 6 + 19;
  const scale = Math.max(.74, Math.min(1.3, target.fxScale ?? 1));
  if (!source) return { x, floor, body, scale };
  const sx = source.groundX * 10, sy = source.feet * 6;
  if (variant === 'sight') {
    const eye = (source.y * .85 + source.feet * .15) * 6;
    return { x, floor, body, scale, path: `M${sx} ${eye}Q${(sx+x)/2} ${Math.min(eye, body)-14} ${x} ${body-18}` };
  }
  return { x, floor, body, scale, path: `M${sx} ${sy}Q${(sx+x)/2} ${(sy+floor)/2-18} ${x} ${floor}` };
});

const motes = [
  { x: -47, y: -10, dx: -18, dy: -22 },
  { x: -33, y: -28, dx: -12, dy: -25 },
  { x: 7, y: -36, dx: 4, dy: -24 },
  { x: 37, y: -21, dx: 17, dy: -22 },
  { x: 53, y: 1, dx: 24, dy: -16 },
];
</script>

<template>
  <svg class="watcher-signature" :class="{ 'watcher-signature--animated': animated }" :data-watcher-signature="variant"
    :style="{ '--watcher-time': `${duration}ms` }" viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true">
    <g class="watcher-veil">
      <g v-if="projection.path" class="watcher-connection" :class="{ 'watcher-connection--sight': variant === 'sight' }">
        <path class="watcher-connection__shadow" :d="projection.path" />
        <path class="watcher-connection__filament" :d="projection.path" pathLength="1" />
      </g>
      <g :transform="`translate(${projection.x} ${projection.floor}) scale(${projection.scale})`">
        <path v-if="isWard" class="ward-floor" d="M-50 0Q-39-11 0-12Q39-11 50 0Q36 11 0 11Q-36 11-50 0Z" />
        <path v-else-if="variant === 'vigil'" class="vigil-floor" d="M-59 3Q-34-11 0-12Q37-11 59 3M-43 10Q-9 22 42 11" />
      </g>
      <g :transform="`translate(${projection.x} ${projection.body}) scale(${projection.scale})`">
        <g v-if="isWard" class="ward-bastion">
          <path class="ward-shell" d="M0-57Q31-48 54-22Q62 3 35 27Q17 40 0 42Q-17 40-35 27Q-62 3-54-22Q-31-48 0-57Z" />
          <path class="ward-lines" pathLength="1" d="M0-57Q31-48 54-22Q62 3 35 27Q17 40 0 42Q-17 40-35 27Q-62 3-54-22Q-31-48 0-57ZM-38 18Q-50 3-45-17M45-17Q50 3 38 18M-32-37-23-44M32-37 23-44" />
          <path v-if="variant === 'ward-mirror'" class="ward-mirror" d="M-30-13 12-29-12 18ZM-12 18 28-1 0 24ZM12-29 28-1-12 18ZM-19-24-11-34M20 17 31 12" />
          <path v-if="variant === 'grace'" class="ward-grace" d="M0-21V17M-12-3H12M-24 18Q0 33 24 18M-33-2Q-22-15-9-18M33-2Q22-15 9-18" />
        </g>

        <g v-else-if="isInquisition" class="inquisition-seal">
          <path class="inquisition-shade" d="M0-44 35-12 28 27 0 44-28 27-35-12Z" />
          <path class="inquisition-jaws" pathLength="1" d="M-55-27-31-30-15-17M-54-9-35-11-23 4M-55 22-38 15-21 25M55-27 31-30 15-17M54-9 35-11 23 4M55 22 38 15 21 25" />
          <path class="inquisition-stamp" d="M0-28 19-9 12 16 0 27-12 16-19-9ZM0-15V8M0 16v2" />
          <path v-if="variant === 'sentence'" class="inquisition-sentence" d="M0-52 45-18 37 32 0 51-37 32-45-18ZM-23 35-12 25-4 30 3 21 13 24 29 9M-34-7-26 1-30 9-19 18" />
        </g>

        <g v-else-if="variant === 'sight'" class="sight-target">
          <path class="sight-brackets" d="M-42-17V-30H-28M42-17V-30H28M-42 17V30H-28M42 17V30H28" />
          <path class="sight-scan" d="M-43 0H43M-37 6h74" />
          <path class="sight-eye" d="M-29 0Q0-26 29 0Q0 24-29 0ZM0-11Q13 0 0 11Q-13 0 0-11ZM0-4V4" />
        </g>

        <g v-else class="vigil-opening">
          <path class="vigil-smoke" d="M0-54Q37-46 53-18L42 11 18 29 0 40-18 29-42 11-53-18Q-37-46 0-54Z" />
          <path class="vigil-left" d="M-5-45Q-37-36-46-17L-34 11-18 18-21 26-7 32M-36 11-29 0-39-8" />
          <path class="vigil-right" d="M6-45Q37-36 46-17L35 11 16 18 20 25 7 32M35 11 28 2 38-9" />
          <path class="vigil-fissure" d="M1-36-8-18 5-9-5 1 4 9-5 28" />
        </g>

        <g v-for="(speck, index) in motes" :key="index" class="watcher-mote" :transform="`translate(${speck.x} ${speck.y})`">
          <path d="M0-4 2.4 0 0 4-2.4 0Z" :style="{ '--dx': `${speck.dx}px`,
            '--dy': `${speck.dy}px`, '--delay': `${index * 24}ms` }" />
        </g>
      </g>
    </g>
  </svg>
</template>

<style scoped>
.watcher-signature {
  position:absolute; inset:0; width:100%; height:100%; overflow:hidden; pointer-events:none;
  --watcher-light:#d3fcff; --watcher-hue:#6acde2; --watcher-glass:#48748765;
}
[data-watcher-signature='ward-mirror'] { --watcher-light:#e4efff; --watcher-hue:#98aef4; }
[data-watcher-signature='grace'] { --watcher-light:#fff0c1; --watcher-hue:#e5c27d; }
[data-watcher-signature='inquisition'],[data-watcher-signature='sentence'] {
  --watcher-light:#ffe2fc; --watcher-hue:#cf98ee; --watcher-glass:#63337d75;
}
[data-watcher-signature='sight'] { --watcher-light:#e6fff3; --watcher-hue:#8cdec7; }
[data-watcher-signature='vigil'] { --watcher-light:#ffdbc8; --watcher-hue:#f2a08e; --watcher-glass:#813d4966; }
.watcher-signature path { vector-effect:non-scaling-stroke; stroke-linecap:round; stroke-linejoin:round; }
.watcher-connection__shadow { fill:none; stroke:var(--watcher-hue); stroke-width:6; opacity:.17; }
.watcher-connection__filament { fill:none; stroke:var(--watcher-light); stroke-width:1.55; stroke-dasharray:1 0; opacity:.72; }
.watcher-connection--sight .watcher-connection__filament { stroke-dasharray:.035 .014; opacity:.59; }
.ward-floor,.vigil-floor { fill:none; stroke:var(--watcher-hue); stroke-width:1.3; opacity:.62; }
.ward-bastion,.inquisition-seal,.sight-eye { transform-origin:center; transform-box:fill-box; }
.ward-shell,.inquisition-shade,.vigil-smoke { fill:var(--watcher-glass); }
.ward-lines,.ward-grace,.inquisition-stamp,.sight-brackets,.sight-eye,.vigil-fissure {
  fill:none; stroke:var(--watcher-light); stroke-width:2.05;
  filter:drop-shadow(0 0 5px var(--watcher-hue));
}
.ward-mirror { fill:#c4dbff4a; stroke:#d4e6ff; stroke-width:1.5; }
.inquisition-jaws,.inquisition-sentence,.sight-scan,.vigil-left,.vigil-right {
  fill:none; stroke:var(--watcher-hue); stroke-width:1.8;
}
.inquisition-sentence { stroke:#fed1a2; filter:drop-shadow(0 0 4px #f5987c); }
.sight-eye { fill:#25453f65; }
.vigil-left,.vigil-right { stroke-width:2.1; }
.watcher-mote path { fill:var(--watcher-light); opacity:.7; }
@media(prefers-reduced-motion:no-preference) {
  .watcher-signature--animated .watcher-veil { animation:watcher-reveal var(--watcher-time) ease-out both; }
  .watcher-signature--animated .watcher-connection__filament { animation:watcher-thread var(--watcher-time) ease-out both; }
  .watcher-signature--animated .ward-bastion { animation:watcher-shield var(--watcher-time) ease-out both; }
  .watcher-signature--animated .inquisition-seal { animation:watcher-press var(--watcher-time) ease-out both; }
  .watcher-signature--animated .sight-scan { animation:watcher-scan var(--watcher-time) ease-in-out both; }
  .watcher-signature--animated .sight-eye { animation:watcher-eye var(--watcher-time) ease-out both; }
  .watcher-signature--animated .vigil-left { animation:watcher-open-left var(--watcher-time) ease-out both; }
  .watcher-signature--animated .vigil-right { animation:watcher-open-right var(--watcher-time) ease-out both; }
  .watcher-signature--animated .watcher-mote path {
    animation:watcher-rise calc(var(--watcher-time) * .8) ease-out var(--delay) both;
  }
}
@keyframes watcher-reveal { 0% { opacity:0; } 18%,78% { opacity:1; } 100% { opacity:0; } }
@keyframes watcher-thread { 0% { stroke-dasharray:.12 .88; stroke-dashoffset:.38; } 52%,100% { stroke-dashoffset:0; } }
@keyframes watcher-shield { 0% { scale:.65 .36; translate:0 20px; } 54%,100% { scale:1; translate:0 0; } }
@keyframes watcher-press { 0% { scale:1.32 1.15; opacity:0; } 63%,100% { scale:1; opacity:1; } }
@keyframes watcher-scan { 0% { translate:0 -25px; } 66%,100% { translate:0 24px; } }
@keyframes watcher-eye { 0%,32% { scale:1 .1; } 63%,100% { scale:1; } }
@keyframes watcher-open-left { 0% { translate:0 0; } 67%,100% { translate:-15px 0; } }
@keyframes watcher-open-right { 0% { translate:0 0; } 67%,100% { translate:15px 0; } }
@keyframes watcher-rise { 0% { opacity:0; } 42% { opacity:.9; } 100% { translate:var(--dx) var(--dy); opacity:0; } }
</style>
