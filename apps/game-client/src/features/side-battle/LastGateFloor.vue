<script setup lang="ts">
import { computed, useId } from 'vue';
import type { PaintedTrack } from './paintedFxTracks';
import portal from '../../assets/combat-fx/signatures/gate.webp';

const props = defineProps<{
  gate: NonNullable<PaintedTrack['gate']>; age: number; duration: number; breaking: boolean;
}>();
const uid = useId();
const ease = (n: number) => .5 - .5 * Math.cos(Math.PI * Math.min(1, Math.max(0, n)));
const plane = computed(() => {
  const { far, near, width } = props.gate;
  return `matrix(${width/100} 0 ${(near.x-far.x)/200} ${(near.y-far.y)/200} ${far.x} ${far.y})`;
});
const light = computed(() => {
  const t = props.age / props.duration;
  const split = props.breaking ? ease(t / .46) : 0;
  const breathe = .5 + .5*Math.sin(props.age / 325);
  return {
    split, opacity: props.breaking ? ease((1 - t)/.54) : ease(props.age/225),
    draw: props.breaking ? 1 : ease(props.age/505),
    fire: props.breaking ? Math.sin(Math.PI * ease(t/.85)) : .18 + .16*breathe,
    lift: props.breaking ? ease(t) : 0,
  };
});
const flecks = Array.from({length: 22}, (_,i) => ({
  x: (i%2===0 ? -1 : 1) * (4 + i*19%26), y: 29 + i*41%155, size: 1+i%3,
}));
</script>

<template>
  <svg class="last-gate" viewBox="0 0 100 100" preserveAspectRatio="none" aria-hidden="true">
    <defs>
      <radialGradient :id="uid+'-mist'">
        <stop stop-color="#ffce96" />
        <stop offset=".34" stop-color="#d96385" stop-opacity=".85" />
        <stop offset=".75" stop-color="#a541dc" stop-opacity=".54" />
        <stop offset="1" stop-color="#77193e" stop-opacity="0" />
      </radialGradient>
      <clipPath :id="uid+'-left'"><rect x="-47" width="47" height="200" /></clipPath>
      <clipPath :id="uid+'-right'"><rect width="47" height="200" /></clipPath>
      <linearGradient :id="uid+'-split'" x2="0" y2="1">
        <stop stop-color="#f8a7ff" stop-opacity="0" /><stop offset=".54" stop-color="#fff5c3" />
        <stop offset="1" stop-color="#ed7fff" stop-opacity="0" />
      </linearGradient>
    </defs>
    <g :transform="plane" :opacity="light.opacity">
      <ellipse cy="105" rx="50" ry="104" :fill="`url(#${uid}-mist)`" :opacity=".32+light.fire*.55" />
      <g v-for="dir in [-1,1]" :key="dir"
        :transform="`translate(${dir*light.split*8} ${(1-light.draw)*15}) scale(${1-light.split*.19} ${.85+light.draw*.15})`"
        :clip-path="`url(#${uid + (dir===-1?'-left':'-right')})`">
        <image :href="portal" preserveAspectRatio="none" x="-46" y="0" width="92" height="200"
          :opacity="(.55+light.fire*.68)*(1-light.split*.55)" />
      </g>
      <ellipse cy="102" :rx="9+light.fire*28" ry="87" :fill="`url(#${uid}-mist)`" :opacity=".35+light.fire*.61" />
      <path d="M0 10 -1 64 1 98 -1 133 1 174 0 196" fill="none" :stroke="`url(#${uid}-split)`"
        :stroke-width=".8+light.fire*6" pathLength="1" stroke-dasharray="1" :stroke-dashoffset="1-light.draw" />
      <path v-if="breaking" d="M0 86 -14 70 -22 71 -37 41 M0 54 18 42 21 29 M0 150 10 135 22 133 32 107 M0 139 -10 147 -20 142 -31 160"
        fill="none" stroke="#feccfc" stroke-width="1.25" :opacity="light.fire" />
      <ellipse v-if="breaking" cy="111" :rx="44*light.split" :ry="80*light.split" fill="none"
        stroke="#ffe0ae" stroke-width="1.6" :opacity="light.fire" />
      <g v-for="(ember,i) in flecks" :key="i"
        :transform="`translate(${ember.x*(1+light.split*.4)} ${ember.y - light.lift*(24+i%7*9)})`"
        :opacity="breaking ? light.fire : .4+.4*Math.sin(age/208+i)">
        <path d="M0 -3 1 0 0 3 -1 0Z" :fill="i%3 ? '#ffda8b' : '#f0a8ff'"
          :transform="`rotate(${i*42+light.lift*186}) scale(${ember.size*(.42+light.fire*.7)})`" />
      </g>
    </g>
  </svg>
</template>

<style scoped>
.last-gate { position:absolute; inset:0; width:100%; height:100%; pointer-events:none; }
</style>
