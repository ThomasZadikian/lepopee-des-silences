<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, shallowRef, useId } from 'vue';
import type { BattleAnchors } from './formation';
import { timeSuspensionGeometry } from './minaTimeSuspension';
import clock from '../../assets/combat-fx/signatures/clock.webp';

const props = defineProps<{ point: BattleAnchors[string]; duration: number; animated: boolean; contactMs?: number }>();
const dial = computed(() => timeSuspensionGeometry(props.point));
const uid = useId();
const clamp = (n: number) => Math.min(1, Math.max(0, n));
const smooth = (n: number) => clamp(n) ** 2 * (3 - 2 * clamp(n));
const elapsed = shallowRef(0);
let raf = 0;
onMounted(() => {
  if (!props.animated) return;
  const start = performance.now();
  function tick(now: number) {
    elapsed.value = Math.max(0, now - start);
    if (elapsed.value < props.duration) raf = requestAnimationFrame(tick);
  }
  raf = requestAnimationFrame(tick);
});
onBeforeUnmount(() => cancelAnimationFrame(raf));
// The clock stops at the cast's contact. Only the replay can freeze a fighter.
const t = computed(() => props.animated ? clamp(elapsed.value / props.duration) : .56);
const contact = computed(() => props.contactMs != null ? props.contactMs / props.duration : .53);
const wind = computed(() => smooth(t.value / contact.value));
const visibility = computed(() => props.animated ? smooth(t.value / .24) * smooth((1 - t.value) / .26) : .78);
const pulse = computed(() => props.animated ? Math.exp(-(((t.value - contact.value) / .068) ** 2)) : 0);
const lines = Array.from({ length: 41 }, (_, i) => ({
  x: (i * 197 + 43) % 1080 - 57, y: (i * 127 + 31) % 574 + 14,
  length: 23 + (i * 19) % 78, opacity: .25 + (i * 17 % 31) / 42,
}));
</script>

<template>
  <div class="stopped-clock" :class="{ animated }" :style="{ opacity: visibility }" aria-hidden="true">
    <svg viewBox="0 0 1000 600" preserveAspectRatio="none" class="clock-floor">
      <defs>
        <linearGradient :id="uid+'-trail'">
          <stop stop-color="#a6cfff" stop-opacity="0" />
          <stop offset=".7" stop-color="#e4edff" stop-opacity=".85" />
          <stop offset="1" stop-color="#bdcfff" stop-opacity="0" />
        </linearGradient>
      </defs>
      <g v-if="animated" :transform="`translate(${500 + (dial.x-500)*.15} 280)`" fill="none" stroke="#bfd7ff">
        <circle :r="wind*638" :opacity="Math.sin(Math.PI*wind)*.66" stroke-width="2" />
        <circle :r="wind*605" :opacity="Math.sin(Math.PI*wind)*.33" />
      </g>
      <g v-for="(line,i) in lines" :key="i" :opacity="line.opacity"
        :transform="`translate(${line.x + (wind-1)*line.length*1.6} ${line.y + (1-wind)*12}) rotate(-9)`">
        <path v-if="animated" :d="`M0 0 L${line.length*.72} -1 L${line.length} 0 L${line.length*.72} .7Z`" :fill="`url(#${uid}-trail)`" />
        <path v-if="i%3===0" d="M0 -4 1 -1 4 0 1 1 0 4 -1 1 -4 0 -1 -1Z" fill="#ecf7ff" />
      </g>
      <ellipse cx="500" :cy="dial.floor" :rx="dial.width*wind" :ry="dial.height*wind" fill="none"
        stroke="#c1dfff" :opacity="pulse*.52" />
    </svg>
    <svg class="time-dial" viewBox="-110 -110 220 220"
      :style="{ left: `${50 + (dial.x-500)*.015}%`, transform: `translate(-50%,-50%) scale(${.82+wind*.18})` }">
      <defs>
        <radialGradient :id="uid+'-glow'">
          <stop stop-color="#fffadf" />
          <stop offset=".22" stop-color="#ffce76" stop-opacity=".82" />
          <stop offset="1" stop-color="#ff8f2d" stop-opacity="0" />
        </radialGradient>
      </defs>
      <g :transform="`rotate(${(wind-1)*42})`">
        <image :href="clock" x="-105" y="-100.5" width="210" height="201" />
        <path v-for="i in 12" :key="i" class="hour-tick" d="M0 -80 1 -72 0 -69 -1 -72Z"
          :transform="`rotate(${i*30})`" fill="#fff3b4" />
      </g>
      <g stroke="#975620" stroke-width=".58" fill="#ffdf8a" stroke-linejoin="round">
        <path d="M0 -65 3 -50 1 -46 1.8 7 0 14 -1.8 7 -1 -46 -3 -50Z" :transform="`rotate(${89 + wind*625})`" />
        <path d="M0 -48 4 -36 1.5 -34 2 6 0 12 -2 6 -1.5 -34 -4 -36Z" :transform="`rotate(${59 + wind*254})`" />
      </g>
      <circle :r="17 + pulse*17" :fill="`url(#${uid}-glow)`" />
      <path d="M0 -12 1 -1 12 0 1 1 0 12 -1 1 -12 0 -1 -1Z" fill="#fffacc" />
      <circle r="71" fill="none" stroke="#fff4cc" :opacity="pulse*.6" stroke-width="1.5" />
    </svg>
  </div>
</template>

<style scoped>
.stopped-clock,.clock-floor { position:absolute; inset:0; width:100%; height:100%; pointer-events:none; }
.stopped-clock { background:radial-gradient(ellipse at 50% 49%, #99b4ff66, #4d65d354 45%, #1b22523b 75%, transparent); }
.time-dial { position:absolute; top:51%; width:90%; height:65%; filter:drop-shadow(0 0 6px #ffc85052); }
</style>
