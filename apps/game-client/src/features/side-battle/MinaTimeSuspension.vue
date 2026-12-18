<script setup lang="ts">
import { computed, useId } from 'vue';
import type { BattleAnchors } from './formation';
import { timeSuspensionGeometry } from './minaTimeSuspension';

const props = defineProps<{ point: BattleAnchors[string]; duration: number; animated: boolean }>();
const dial = computed(() => timeSuspensionGeometry(props.point));
const glass = useId();
const brass = useId();
const marks = Array.from({ length: 60 }, (_, i) => ({ angle: i * 6, full: i % 5 === 0 }));
const suspended = [{ x: -88, y:-40 }, { x: 79, y:-51 }, { x:-68, y:52 }, { x:86, y:20 }, { x:-28, y:74 }, { x:43, y:65 }];
</script>

<template>
  <div class="stopped-clock" :class="{ animated }" :style="{ '--clock-time': `${duration}ms` }" aria-hidden="true">
    <span class="clock-vignette" />
    <svg viewBox="0 0 1000 600" preserveAspectRatio="none" class="clock-floor" aria-hidden="true">
      <g :transform="`translate(${dial.x} ${dial.floor})`">
        <ellipse class="dial-ripple-halo" :rx="dial.width" :ry="dial.height" />
        <ellipse class="dial-ripple-edge" :rx="dial.width + 16" :ry="dial.height + 4" />
        <ellipse class="dial-ripple-echo" :rx="dial.width + 53" :ry="dial.height + 3" />
      </g>
    </svg>
    <svg :style="{ left: `${dial.x / 10}%`, top: `${dial.y / 6}%`, '--dial-scale': dial.depth }"
      class="time-dial" viewBox="-101 -96 202 192" aria-hidden="true">
      <defs>
        <radialGradient :id="glass">
          <stop offset="0" stop-color="#172233" stop-opacity=".18" />
          <stop offset=".76" stop-color="#161624" stop-opacity=".78" />
          <stop offset="1" stop-color="#141223" stop-opacity=".85" />
        </radialGradient>
        <linearGradient :id="brass" x2="1" y2="1">
          <stop offset="0" stop-color="#8f74b9" />
          <stop offset=".48" stop-color="#f8e0ab" />
          <stop offset="1" stop-color="#a290d1" />
        </linearGradient>
      </defs>
      <g class="dial-structure">
        <circle :fill="`url(#${glass})`" :stroke="`url(#${brass})`" r="63" stroke-width="1.8" />
        <circle class="dial-ring-outer" r="68" />
        <circle class="dial-ring-inner" r="49" />
        <g :stroke="`url(#${brass})`">
          <path v-for="mark in marks" :key="mark.angle" :d="mark.full ? 'M0-57v8' : 'M0-57v3'"
            :class="{ 'hour-tick': mark.full }" :transform="`rotate(${mark.angle})`" />
        </g>
        <g class="dial-cardinals" fill="#f3ddb7" text-anchor="middle" aria-hidden="true">
          <text y="-36">XII</text><text x="40" y="3">III</text><text y="42">VI</text><text x="-40" y="3">IX</text>
        </g>
        <path class="dial-hand dial-hour" d="M0 9L0-27-2-22 0-35 2-22 0-27" />
        <path class="dial-hand dial-minute" d="M0 10L0-39-2-35 0-49 2-35 0-39" />
        <path class="dial-hand dial-seconds" d="M0 12V-53" />
        <circle r="2.8" fill="#fff1d2" />
        <path v-for="(speck, index) in suspended" :key="index" class="dial-speck"
          :d="`M${speck.x} ${speck.y - 2}l1.5 2-1.5 2-1.5-2Z`" />
      </g>
    </svg>
  </div>
</template>

<style scoped>
.stopped-clock, .clock-floor, .clock-vignette { position:absolute; inset:0; pointer-events:none; }
.clock-floor { width:100%; height:100%; overflow:hidden; }
.clock-vignette { background:radial-gradient(ellipse at 50% 49%, #6e6f9a0b 5%, #1a172c35 53%, #10102175); opacity:.77; }
.time-dial { position:absolute; width:calc(clamp(132px,17.5vw,245px) * var(--dial-scale)); height:auto; overflow:visible; transform:translate(-50%,-50%); }
.dial-ring-outer { fill:none; stroke:#c2a8f4; stroke-opacity:.43; stroke-width:.65; stroke-dasharray:1.9 5; }
.dial-ring-inner { fill:none; stroke:#baa8de; stroke-opacity:.47; stroke-width:.8; }
.time-dial g path { stroke-width:.6; }
.time-dial .hour-tick { stroke-width:1.8; }
.dial-cardinals { font:700 8px Georgia,serif; }
.time-dial .dial-hand { stroke:#fae3b8; fill:none; stroke-linecap:round; stroke-width:1.6; transform-origin:0 0; }
.time-dial .dial-hour { transform:rotate(315deg); stroke-width:2.1; }
.time-dial .dial-minute { transform:rotate(25deg); }
.time-dial .dial-seconds { transform:rotate(110deg); stroke:#c7aff9; stroke-width:.9; }
.dial-structure { filter:drop-shadow(0 3px 4px #0e101d) drop-shadow(0 0 7px #b698ff58); }
.dial-speck { fill:#d8cbf9; opacity:.72; }
.dial-ripple-halo, .dial-ripple-edge, .dial-ripple-echo { fill:none; transform-origin:0 0; }
.dial-ripple-halo { stroke:#a97eed; stroke-width:6; stroke-opacity:.35; opacity:.24; }
.dial-ripple-edge { stroke:#eee3ff; stroke-width:1.6; opacity:.58; }
.dial-ripple-echo { stroke:#a8b7ef; stroke-width:.8; opacity:.38; }

@media (prefers-reduced-motion:no-preference) {
  .animated .dial-structure { animation:clock-appear var(--clock-time) ease-out both; }
  .animated .dial-minute { animation:clock-minute var(--clock-time) linear both; }
  .animated .dial-seconds { animation:clock-seconds var(--clock-time) linear both; }
  .animated .clock-vignette { animation:clock-vignette var(--clock-time) ease-in-out both; }
  .animated :is(.dial-ripple-halo,.dial-ripple-edge) { animation:clock-ripple var(--clock-time) ease-out both; }
  .animated .dial-ripple-echo { animation:clock-echo var(--clock-time) ease-out both; }
}
@keyframes clock-appear {
  0% { opacity:0; transform:scale(.75); }
  31% { opacity:1; transform:scale(1); }
  65% { opacity:1; }
  100% { opacity:0; }
}
@keyframes clock-minute {
  0% { transform:rotate(-53deg); }
  31% { transform:rotate(-6deg); }
  52%,100% { transform:rotate(25deg); }
}
@keyframes clock-seconds {
  0% { transform:rotate(-180deg); }
  25% { transform:rotate(27deg); }
  42% { transform:rotate(92deg); }
  52%,100% { transform:rotate(110deg); }
}
@keyframes clock-vignette {
  0%,100% { opacity:0; }
  31%,68% { opacity:.93; }
}
@keyframes clock-ripple {
  0%,49% { opacity:0; transform:scale(.13,.25); }
  53% { opacity:.75; }
  79% { opacity:.4; }
  100% { opacity:0; transform:scale(1.66,1.3); }
}
@keyframes clock-echo {
  0%,53% { opacity:0; transform:scale(.17,.3); }
  63% { opacity:.61; }
  100% { opacity:0; transform:scale(1.57,1.24); }
}
</style>
