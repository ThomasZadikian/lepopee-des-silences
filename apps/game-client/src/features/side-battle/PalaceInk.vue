<script setup lang="ts">
import { computed, useId } from 'vue';
import type { BattleAnchors } from './formation';
import IllustratedStrike from './IllustratedStrike.vue';
import { inkFrame, type InkStroke } from './palaceInk';

const props = defineProps<{
  strokes: readonly InkStroke[]; points: BattleAnchors; width: number; height: number; now: number;
}>();
const uid = useId();
const shown = computed(() => props.strokes.flatMap(stroke => {
  const frame = inkFrame(stroke, props.points, props.width, props.height, props.now);
  return frame ? [frame] : [];
}));
const diamond = 'M0 -9 Q.7 -1.6 5 0 Q.7 1.4 0 9 Q-.7 1.4 -5 0 Q-.7 -1.6 0 -9Z';
const petal = 'M0 0 Q-8 -7 -1 -17 Q7 -11 0 0Z';
const leaf = 'M0 0 Q-9 -3 -12 -15 Q-2 -13 0 0Z';
const crown = 'M0 -53 L9 -40 Q24 -33 42 -35 Q42 13 0 50 Q-42 13 -42 -35 Q-24 -33 -9 -40Z';
const bloom = [-68,-42,-20,0,20,42,68];
const rays = [25,75,126,183,224,242,306,354];
const travel = (t: number) => Math.pow(Math.min(1, Math.max(0, (t - .31) / .69)), 1.45);
</script>
<template>
  <svg v-if="shown.length" class="palace-ink" :viewBox="`0 0 ${width} ${height}`" aria-hidden="true">
    <g v-for="f in shown" :key="f.id" :data-ink="f.motif" :data-recipient="f.target"
      :transform="f.transform" :color="f.color" :opacity="f.motif === 'lantern' ? 1 : f.alpha">
      <defs>
        <radialGradient :id="uid + '-' + f.id">
          <stop stop-color="#fff5ce" stop-opacity=".85" />
          <stop offset=".24" :stop-color="f.color" stop-opacity=".52" />
          <stop offset="1" :stop-color="f.color" stop-opacity="0" />
        </radialGradient>
      </defs>
      <IllustratedStrike v-if="f.motif === 'echo-jab' || f.motif === 'index-prism'"
        :frame="f" :light="`url(#${uid}-${f.id})`" />
      <template v-else-if="f.motif === 'lantern'">
        <g :transform="`translate(${f.dx + 31*f.dir} ${f.dy - 9}) scale(${f.dir} 1)`" :opacity="f.alpha">
          <circle :r="19 + 17*f.open" :fill="`url(#${uid}-${f.id})`" />
          <path :d="diamond" fill="#fff3bc" :transform="`rotate(${90*f.t}) scale(${2*f.open})`" />
          <path d="M-23 -29 C-31 16 21 41 52 -4 C36 31 -38 35 -23 -29" fill="currentColor"
            :transform="`rotate(${144*f.open-117})`" />
        </g>
        <g v-if="f.t > .31" fill="none" stroke-linecap="round">
          <path v-for="(w,i) in [23,11,5,2]" :key="w" :d="f.ribbon" pathLength="1" :stroke-width="w"
            :stroke="i === 3 ? '#fff6cb' : 'currentColor'" :opacity="[.08,.24,.68,1][i]"
            :stroke-dasharray="`${Math.min(travel(f.t), .07 + i*.054)} 2`"
            :stroke-dashoffset="-Math.max(0,travel(f.t) - .07 - i*.054)" />
          <path v-for="s in [-1,1]" :key="s" :d="f.ribbon" pathLength="1" stroke="currentColor"
            :stroke-dasharray="`${travel(f.t)} 1`" stroke-width=".9" :opacity=".72*f.alpha"
            :transform="`translate(0 ${s * (4 + 8*f.t)}) rotate(${s*2*f.dir})`" />
          <path :d="f.ribbon" pathLength="1" stroke="#fffcd9" stroke-width="8"
            stroke-dasharray=".004 2" :stroke-dashoffset="-travel(f.t)" />
        </g>
      </template>
      <template v-else>
        <circle :r="34+f.rise*30" :fill="`url(#${uid}-${f.id})`" :opacity="f.motif === 'sparks' ? .24 : .42" />
        <g v-if="f.motif === 'bastion'" :transform="`translate(13 ${24*(1-f.open)}) scale(${.55+.45*f.open})`">
          <path :d="crown" fill="currentColor" fill-opacity=".08" stroke="currentColor" stroke-width="2"
            pathLength="1" :stroke-dasharray="`${f.open*.5} ${1-f.open} ${f.open*.5} 1`" />
          <path :d="crown" fill="none" stroke="#fff1ba" stroke-width=".85" transform="scale(.86)" />
          <path d="M-32 -11 Q-12 -7 0 20 Q12 -7 32 -11 L20 0 L23 1 Q8 6 0 31 Q-8 6 -23 1 L-20 0Z" fill="currentColor" />
          <path :d="diamond" fill="#ffefbd" transform="translate(0 -10) scale(1.5 2)" />
          <g v-for="s in [-1,1]" :key="s" :transform="`scale(${s} 1)`">
            <path v-for="j in 4" :key="j" :d="leaf" fill="currentColor" :opacity=".82"
              :transform="`translate(${-16-j*8} ${54-j*j*3.2}) rotate(${j*13-65}) scale(${f.open})`" />
          </g>
        </g>
        <g v-else-if="f.motif === 'embrace' || f.motif === 'petals'" :transform="`translate(0 ${56-19*f.rise})`">
          <g v-if="f.motif === 'embrace'">
            <g v-for="s in [-1,1]" :key="s" :transform="`scale(${s} 1)`">
              <path d="M-8 1 C41 6 77 -38 24 -85 C69 -39 31 9 -8 1" fill="#ebffcc" :opacity="f.open" />
              <path d="M-9 -4 C49 10 54 -63 19 -76" stroke="currentColor" fill="none"
                pathLength="1" :stroke-dasharray="`${f.open} 1`" />
              <path v-for="j in 5" :key="j" :d="leaf" fill="currentColor"
                :transform="`translate(${Math.sin(j*.47)*43} ${5-13*j}) rotate(${130-21*j}) scale(${Math.max(0,f.open*1.35 - j*.10)})`" />
            </g>
          </g>
          <path v-for="(angle,j) in bloom" :key="angle" :d="petal" :fill="j%2 ? '#fff4bd' : 'currentColor'"
            :transform="`rotate(${angle}) translate(0 ${-4-(j%3*9+33)*f.rise}) rotate(${f.t*104}) scale(${.42 + (j%3)*.16})`" />
        </g>
        <g v-else-if="['compass','vigil','expose'].includes(f.motif)" fill="none" stroke="currentColor"
          :transform="`scale(${(.55 + .45*f.open)*(f.motif==='compass' ? 1 : .79)})`">
          <g :transform="`rotate(${(1-f.open)*-65})`">
            <path v-for="j in 4" :key="j" d="M-34 -28 Q-26 -40 -9 -43 L0 -56 L9 -43 Q26 -40 34 -28 M-3 -38 L0 -49 L3 -38"
              :transform="`rotate(${j*90})`" stroke-width="1.25" />
            <circle v-if="f.motif==='compass'" r="36" stroke-dasharray="1 5.283" stroke-width="4" />
          </g>
          <path v-if="f.motif==='vigil'" d="M-27 4 L0 -23 L27 4 L0 -12Z M-18 17 L0 -1 L18 17" fill="#ffda94" />
          <path v-else d="M-29 0 Q0 -29 29 0 Q0 29 -29 0Z M-38 0 H-23 M23 0 H38" stroke-width="1.5" />
          <path v-if="f.motif!=='vigil'" :d="diamond" transform="scale(1.45)" fill="#ecffff" />
          <path v-if="f.motif==='expose'" d="M-13 18 L0 33 L13 18" stroke-width="3" />
        </g>
        <g v-else-if="f.motif === 'summon'" fill="none" stroke="currentColor">
          <ellipse cy="41" :rx="44*f.open" :ry="9*f.open" stroke-width="2" />
          <ellipse cy="41" :rx="53*f.open" :ry="12*f.open" stroke-dasharray="1 5" />
          <path v-for="j in 5" :key="j" :d="`M${(j-3)*20} 40 q${16*(j-3)} -50 0 -86`"
            pathLength="1" stroke-width="1.4" stroke-dasharray=".17 1" :stroke-dashoffset="-(f.t*.85)" />
        </g>
        <g v-else-if="f.motif === 'thread' || f.motif === 'eclipse'" :transform="`rotate(${(1-f.rise)*72})`">
          <g v-for="s in [0,180]" :key="s" :transform="`rotate(${s}) scale(${.44 + f.rise*.55})`">
            <path d="M-42 6 Q-21 -48 24 -29 Q-22 -43 -42 6Z" fill="currentColor" />
            <path :d="diamond" fill="#fff3d4" transform="translate(-32 -15) scale(.8)" />
          </g>
          <path v-if="f.motif==='thread'" d="M-18 0 Q-16 -15 0 0 T18 0 Q16 -15 0 0 T-18 0"
            fill="none" stroke="currentColor" stroke-width="1.4" />
          <path v-else d="M-6 -15 Q-11 0 9 10 Q-14 8 -6 -15Z" fill="#d9c6ff" />
        </g>
        <g v-else :transform="`rotate(${f.dir*39})`">
          <path v-if="f.motif==='embers'" d="M-47 -40 Q33 12 67 -29 Q45 20 -47 -40"
            fill="#fff1ba" :transform="`rotate(${f.rise*135 - 130})`" />
          <path v-for="(angle,j) in rays" :key="angle" :d="diamond" :fill="j%3 ? 'currentColor' : '#fff1cb'"
            :transform="`rotate(${angle}) translate(0 ${-(9 + (25+10*(j%3))*f.rise)}) scale(.29 ${(1.9-f.rise)*(j % 2 ? .56 : 1)})`" />
        </g>
        <g v-if="f.motif !== 'sparks'">
          <path v-for="(angle,j) in rays" :key="angle" :d="diamond" :fill="j%2 ? '#fff3d1' : 'currentColor'"
            :transform="`translate(0 ${12-28*f.rise}) rotate(${angle + 15*f.t}) translate(0 ${-19-(24+j%3*9)*f.rise}) scale(${j%3===0 ? .50 : .24})`" />
        </g>
      </template>
    </g>
  </svg>
</template>
<style scoped>
.palace-ink { position:absolute; inset:0; width:100%; height:100%; pointer-events:none; overflow:hidden; }
</style>
