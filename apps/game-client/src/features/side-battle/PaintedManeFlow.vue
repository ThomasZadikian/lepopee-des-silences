<script setup lang="ts">
import { computed, useId } from 'vue';
import type { BattleAnchors } from './formation';
import { judgementCrest, compassionFlow } from './paintedManeFlow';
import type { PaintedTrack } from './paintedFxTracks';

const props = defineProps<{ track: PaintedTrack; points: BattleAnchors; progress:number; motion:boolean }>();
const id = useId();
const attack = computed(() => props.track.maneFlow === 'thorns');
const room = computed(() => props.track.module === 'wave' ? judgementCrest(props.track,props.points,props.motion?props.progress:.11) : undefined);
const boon = computed(() => props.track.module === 'bud' && props.motion && props.track.maneFlow
  ? compassionFlow(props.track,props.points,props.progress) : undefined);
const bands = computed(() => {
  const crest=room.value;
  if (!crest || !props.motion) return [];
  const [x,y]=crest.center, {cut,halfSpan:h,side}=crest;
  return Array.from({length:3},(_,i) => {
    const back=side*i*(19+16*crest.flight), w=cut+i*8, bottom=h*(1.04+i*.11), top=h*(.80+i*.08);
    const at=(u:number,v:number)=>`${x-back+side*u} ${y+v}`;
    return {
      core: `M${at(-w*.8,-top)} Q${at(w*.62,-top*.76)} ${at(w*.72,-top*.37)} Q${at(w*1.12,h*.31)} ${at(-w*.65,bottom)} Q${at(w*.15,h*.32)} ${at(-w*.07,-top*.18)} Q${at(-w*.28,-top*.63)} ${at(-w*.8,-top)}Z`,
      spine: `M${at(-w*.77,-top)} Q${at(w*.48,-top*.78)} ${at(w*.73,-top*.35)} Q${at(w*1.08,h*.32)} ${at(-w*.66,bottom)}`,
      wash: `M${at(-w*2.9,-top*.74)} Q${at(-w*.45,-top)} ${at(w*.79,-top*.33)} Q${at(w*.96,h*.32)} ${at(-w*.77,bottom)} Q${at(-w*.96,h*.67)} ${at(-w*3.2,h*.67)} Q${at(-w*1.78,h*.09)} ${at(-w*2.9,-top*.74)}Z`,
    };
  });
});
const flecks = computed(() => {
  const f=room.value;
  if (!f || !props.motion) return [];
  return Array.from({length:15},(_,i) => {
    const sway = ((i*41)%17)/17;
    const spread = ((i*47)%19)/19;
    const x=f.center[0]-f.side*(16+spread*113)*(1+f.flight*.36);
    const y=f.center[1]+(sway-.51)*f.halfSpan*1.79-(1+sway)*Math.sin(f.flight*Math.PI)*(5+spread*17);
    return {x,y,r:1.6+spread*3.7,angle:24+i*29};
  });
});
const petals = computed(()=>{
  const m=boon.value;
  if(!m)return [];
  return Array.from({length:8},(_,i)=>{
    const amount=Math.max(0,m.t-i*.072), [x,y]=m.at(amount);
    return {x,y:y+Math.sin(i*2+amount*6)*4,r:7-i*.64,angle:i*19+amount*75,opacity:1-i*.11};
  });
});
</script>

<template>
  <svg v-if="room || boon" viewBox="0 0 1000 600" preserveAspectRatio="none" class="mane-flow"
    :data-spell-choreography="room ? 'judgement' : 'compassion'" :data-wave-front-x="room?.center[0].toFixed(1)" aria-hidden="true">
    <defs>
      <radialGradient :id="id+'glow'">
        <stop stop-color="#f8ffe3" stop-opacity=".85" /><stop offset=".27" :stop-color="attack ? '#ffb481' : '#bcffd5'" stop-opacity=".69" />
        <stop offset=".62" :stop-color="attack ? '#dd3a34' : '#69eec4'" stop-opacity=".34" /><stop offset="1" stop-color="#319d76" stop-opacity="0" />
      </radialGradient>
      <linearGradient :id="id+'edge'" x1="0" y1="0" x2=".28" y2="1">
        <stop stop-color="#dcfff3" stop-opacity=".57" /><stop offset=".38" stop-color="#f3ffdb" />
        <stop offset=".60" stop-color="#bfffd0" /><stop offset="1" stop-color="#4ddbb2" stop-opacity=".29" />
      </linearGradient>
    </defs>
    <template v-if="room">
      <g :transform="`translate(${room.origin.join(' ')})`" :opacity="motion ? room.charge : .54">
        <ellipse rx="87" ry="38" :fill="`url(#${id}glow)`" />
        <ellipse rx="43" ry="17" fill="none" stroke="#adfddd" stroke-width="2.1" pathLength="110" stroke-dasharray="19 8" />
        <ellipse rx="32" ry="12" fill="none" stroke="#f8ffd0" stroke-width="1.2" />
        <path d="M-39-5L0-17 42-3 3 12Z" fill="none" stroke="#7defc3" stroke-width="1.1" />
        <path d="M0-51Q-11-40 0-28Q11-40 0-51Z" fill="#dfffda" stroke="#f9fff0" />
      </g>
      <g v-if="motion" :opacity="room.present">
        <ellipse :cx="room.center[0]" :cy="room.center[1]+13" :rx="room.cut*1.83" :ry="room.halfSpan*.79" :fill="`url(#${id}glow)`" opacity=".66" />
        <g v-for="(segment,i) in bands" :key="i" :opacity="[1,.61,.32][i]">
          <path :d="segment.wash" fill="#39cc9a" :opacity="[.25,.19,.16][i]" />
          <path :d="segment.core" :fill="`url(#${id}edge)`" opacity=".55" />
          <path :d="segment.spine" fill="none" stroke="#64ffc4" stroke-width="12" opacity=".27" />
          <path :d="segment.spine" fill="none" :stroke="`url(#${id}edge)`" :stroke-width="i ? 2 : 3.6" />
        </g>
        <path v-for="(f,i) in flecks" :key="i" :d="`M0 ${-f.r}Q${1.5*f.r} 0 0 ${f.r}Q${-.7*f.r} 0 0 ${-f.r}Z`"
          fill="#dcffcd" :opacity=".5+i%3*.17" :transform="`translate(${f.x} ${f.y}) rotate(${f.angle})`" />
      </g>
    </template>
    <g v-if="boon" :opacity="boon.alpha">
      <ellipse :cx="boon.a[0]" :cy="boon.a[1]" rx="37" ry="29" :fill="`url(#${id}glow)`" />
      <path :d="`M${boon.a.join(' ')} Q${boon.c.join(' ')} ${boon.b.join(' ')}`" pathLength="100" fill="none" :stroke="attack ? '#ff7258' : '#adffcb'"
        stroke-width="2.8" :stroke-dasharray="`${Math.min(44,100*boon.t)} 160`"
        :stroke-dashoffset="-Math.max(0,100*boon.t-44)" opacity=".8" />
      <g :transform="'translate(' + boon.at(boon.t).join(' ') + ')'">
        <ellipse rx="39" ry="33" :fill="'url(#'+id+'glow)'" opacity=".76"/>
        <path d="M-16 0 -3 -2 0 -14 2 -2 16 0 2 2 0 14 -3 2Z" fill="#fff5c3"/>
      </g>
      <path v-for="(petal,i) in petals" :key="i" :d="`M0 ${-petal.r}Q${1.4*petal.r} 0 0 ${petal.r}Q${-.8*petal.r} 0 0 ${-petal.r}Z`"
        :transform="`translate(${petal.x} ${petal.y}) rotate(${petal.angle})`" :opacity="petal.opacity" :fill="attack ? (i%2 ? '#f74d42' : '#ffc48c') : (i%3 ? '#c1ffe0' : '#f7ffe2')" />
    </g>
  </svg>
</template>

<style scoped>
.mane-flow {position:absolute;inset:0;width:100%;height:100%;pointer-events:none;overflow:hidden;}
.mane-flow path,.mane-flow ellipse {stroke-linecap:round;stroke-linejoin:round;vector-effect:non-scaling-stroke;}
</style>
