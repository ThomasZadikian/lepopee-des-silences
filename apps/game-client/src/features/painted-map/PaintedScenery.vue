<script setup lang="ts">
import {computed} from 'vue';
import PaintedFire from './PaintedFire.vue';
import {box,fabricReveal,projected,viewVariables} from './projection';
import {toneFor} from './paintedTones';
import {groundShadows,insidePaintedView,paintedViewport} from './sceneCache';
import {pieceOrder,type Piece} from './scenery';

const props=defineProps<{pieces:readonly Piece[];width:number;height:number;floor:string;forest:string;description:string;
  focus:{x:number;y:number};framing:{s:number;x:number;y:number};reducedMotion:boolean}>();
const view=computed(()=>viewVariables(props.focus.x,props.focus.y,props,props.reducedMotion));
const files=import.meta.glob<string>('./art/*.webp',{eager:true,import:'default'});
const tonedFiles=import.meta.glob<string>('./tones/*/*.webp',{eager:true,import:'default'});
const shadows=computed(()=>groundShadows(props.pieces,props));
const viewport=computed(()=>paintedViewport(props.framing,props));
const decor=computed(()=>props.pieces.map(p=>{
  const shared=projected(p,props);
  const tone=toneFor(p);
  const url=tonedFiles['./tones/'+tone+'/'+p.art+'.webp'] ?? files['./art/'+p.art+'.webp'];
  return {p,shared,url,parallax:shared.transform.includes('--view-'),
    glow:p.lamp && {left:p.lamp[0]*100+'%',top:p.lamp[1]*100+'%',width:Math.min(180,42*p.h/p.w)+'%'},
    flame:{...box(p,props),zIndex:pieceOrder(p)+Math.round(p.h*6)}};
}));
const reveals=computed(()=>new Map(decor.value.flatMap(({p})=>{
  if (!insidePaintedView(p,viewport.value)) return [];
  const style=fabricReveal(p,props.focus,props);
  return style ? [[p.id,style] as const] : [];
})));
</script>

<template>
  <!-- Fragment: the map actors and the painted pieces share a single stacking context. -->
  <img class="forest" data-layer="forest" :src="forest" :style="view" alt="" draggable="false">
  <img class="land" data-layer="ground" :src="floor" :alt="description" draggable="false">
  <img class="shade" data-layer="shadows" :src="shadows" alt="" draggable="false">
  <template v-for="{p,shared,url,parallax,glow,flame} in decor" :key="p.id">
    <img v-show="insidePaintedView(p,viewport)" :src="url" :data-scenery="p.id" :data-layer="p.layer" :data-art="p.art"
      :style="[shared,parallax ? view : undefined,reveals.get(p.id)]" :class="{fabric:p.fabric}" alt="" draggable="false">
    <div v-if="glow" :style="[shared,parallax ? view : undefined]" data-layer="lights" aria-hidden="true">
      <i class="glow" :style="glow"/>
    </div>
    <div v-if="p.fire" :style="flame" data-layer="lights" class="fire" aria-hidden="true">
      <PaintedFire/>
    </div>
  </template>
</template>

<style scoped>
[data-layer]{position:absolute;pointer-events:none;user-select:none}
.forest{width:119%;height:126%;left:-9.5%;top:-12%;z-index:-110;
 transform:translate(calc(var(--view-x)*2.8%),calc(var(--view-y)*2.5%))}
.land{inset:0;width:100%;height:100%;z-index:-100;mask-image:linear-gradient(transparent 4%,#0009 17%,#000 27%)}
.shade{inset:0;width:100%;height:100%;z-index:-30}
.glow,.fire:before{position:absolute;aspect-ratio:1;transform:translate(-50%,-50%);background:radial-gradient(#ffbd53b3,#ff881142 34%,transparent 70%);animation:warmth 1.6s ease infinite alternate}
.fire:before{content:'';width:154%;left:50%;top:46%;animation-duration:.46s}
@keyframes warmth{from{opacity:.5}to{opacity:.95}}
@media(prefers-reduced-motion:reduce){.fire:before,.glow{animation:none}}
</style>
