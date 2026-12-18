<script setup lang="ts">
import { computed } from 'vue';
import type { inkFrame } from './palaceInk';
import echo from '../../assets/combat-fx/signatures/echo.webp';
import star from '../../assets/combat-fx/signatures/star.webp';
import book from '../../assets/combat-fx/signatures/grimoire.webp';
import prism from '../../assets/combat-fx/signatures/prism.webp';
import dial from '../../assets/combat-fx/signatures/dial.webp';

const props = defineProps<{ frame: NonNullable<ReturnType<typeof inkFrame>>; light: string }>();
const clamp = (n: number) => Math.min(1, Math.max(0, n));
const smooth = (n: number) => clamp(n) ** 2 * (3 - 2 * clamp(n));
const phase = computed(() => {
  const { dx, dy, dir, t, duration } = props.frame;
  const elapsed = t * duration;
  const lead = duration - 275;
  const load = clamp(elapsed / lead);
  const fall = smooth((elapsed - lead) / 275);
  const birth = smooth(load / .55);
  const strike = smooth((load - .44) / .56);
  const x = dx + dir * Math.min(78, Math.abs(dx) * .46), y = dy - 10;
  const bend = Math.max(26, Math.min(82, Math.abs(x) * .17));
  // One quadratic for both the glints and the projectile. Its tip stops short
  // of the silhouette. Contact art follows the actual impact track separately.
  function sample(u: number) {
    const px = x * (1-u) - dir * 16 * u;
    const py = y * (1-u) - 4 * u - 4 * bend * u * (1-u);
    return { x:px, y:py, angle:Math.atan2(-y-4 - 4*bend*(1-2*u), -x-dir*16)*180/Math.PI };
  }
  const f = sample(strike);
  const tail = sample(Math.max(0,strike-.46));
  return { load, birth, strike, fall, x, y, f, tail, bend, sample };
});
const sparkle = 'M0 -7 1 -1 5 0 1 1 0 7 -1 1 -5 0 -1 -1Z';
</script>

<template>
  <g v-if="frame.motif === 'echo-jab'" data-signature="mina">
    <g :transform="`scale(${frame.dir} 1) translate(${-78 + 33*phase.strike - 18*phase.fall} ${12-21*phase.birth+8*phase.strike-17*phase.fall})`">
      <g :transform="`scale(${phase.birth*(1-.45*phase.fall)})`">
        <ellipse rx="66" ry="42" :fill="light" opacity=".8" />
        <path v-for="i in 3" :key="i" d="M34 22 C9 48 -66 43 -46 7 C-52 35 9 44 34 22"
          :fill="i===1?'#ffdda0':'#ee82e2'" :transform="`rotate(${i*13-29+phase.strike*12}) scale(${1+i*.11})`" />
        <image :href="echo" x="-54" y="-44" width="108" height="88"
          :transform="`rotate(${13 - 17*phase.strike + 19*phase.fall})`" />
        <image :href="star" x="14" y="-40" width="52" height="52"
          :opacity="Math.sin(Math.PI*phase.load)" />
      </g>
      <path v-for="i in 7" :key="i" :d="sparkle" :fill="i%2?'#ffdfa1':'#ffd9fd'"
        :transform="`rotate(${i*51+phase.strike*25}) translate(0 ${-33-19*frame.t-(i%3)*7}) scale(${.35+.43*phase.birth})`" />
    </g>
  </g>
  <g v-else data-signature="thomas">
    <g :transform="`translate(${phase.x} ${phase.y}) scale(${phase.birth*(1-.67*phase.fall)})`">
      <circle r="72" :fill="light" opacity=".72" />
      <image :href="dial" x="-46" y="-46" width="92" height="92"
        :transform="`rotate(${phase.load*119})`" opacity=".82" />
      <image :href="book" x="-34" y="-25" width="68" height="68" :transform="`rotate(${12-21*phase.birth})`" />
    </g>
    <g v-if="phase.strike>0" :opacity="1-phase.fall">
      <path v-for="i in 4" :key="i"
        :d="`M${phase.tail.x} ${phase.tail.y} Q${(phase.tail.x+phase.f.x)/2} ${(phase.tail.y+phase.f.y)/2 - 2*phase.bend*Math.min(.46,phase.strike)**2 + (i===4 ? 0 : (i-2)*13)} ${phase.f.x} ${phase.f.y}`"
        fill="none" :stroke="i===2?'#ddffff':i===1?'#ffdd9e':'#45fcff'" :stroke-width="i===4?10:i===2?2.3:1.1" :opacity="i===4 ? .2 : 1" />
      <g v-for="i in 9" :key="i" :transform="`translate(${phase.sample(Math.max(0,phase.strike-i*.053)).x} ${phase.sample(Math.max(0,phase.strike-i*.053)).y + Math.sin(i*12.7)*16})`">
        <path :d="sparkle" :fill="i%2?'#bbffff':'#ffd781'" :transform="`scale(${1-i*.075})`" />
      </g>
      <g :transform="`translate(${phase.f.x} ${phase.f.y}) rotate(${phase.f.angle+90}) scale(${.48+phase.strike*.52})`">
        <circle r="43" :fill="light" />
        <image :href="prism" x="-19" y="-19" width="38" height="38" />
      </g>
    </g>
  </g>
</template>
