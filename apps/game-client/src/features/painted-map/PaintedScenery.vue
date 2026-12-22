<script setup lang="ts">
import {computed} from 'vue';
import PaintedFire from './PaintedFire.vue';
import {box,projected} from './projection';
import {pieceOrder,type Piece} from './scenery';

const props=defineProps<{pieces:readonly Piece[];width:number;height:number;floor:string;forest:string;description:string}>();
const files=import.meta.glob<string>('./art/*.webp',{eager:true,import:'default'});
const decor=computed(()=>props.pieces.map(p=>{
  const sw=p.w*(p.shadow??0);
  const shared=projected(p,props);
  return {p,shared,url:files['./art/'+p.art+'.webp'],
    shade:box({...p,w:sw*1.45,h:sw*.32,y:p.y+(p.pivot??0)+sw*.103},props),
    glow:p.lamp && {left:p.lamp[0]*100+'%',top:p.lamp[1]*100+'%',width:Math.min(180,42*p.h/p.w)+'%'},
    flame:{...box(p,props),zIndex:pieceOrder(p)+Math.round(p.h*6)}};
}));
</script>

<template>
  <!-- Fragment: the map actors and the painted pieces share a single stacking context. -->
  <img class="forest" data-layer="forest" :src="forest" alt="" draggable="false">
  <img class="land" data-layer="ground" :src="floor" :alt="description" draggable="false">
  <template v-for="{p,shared,url,shade,glow,flame} in decor" :key="p.id">
    <i v-if="p.shadow" data-layer="shadows" class="shade" :style="shade"/>
    <img :src="url" :data-scenery="p.id" :data-layer="p.layer" :data-art="p.art"
      :style="shared" :class="{fabric:p.fabric}" alt="" draggable="false">
    <div v-if="glow" :style="shared" data-layer="lights" aria-hidden="true">
      <i class="glow" :style="glow"/>
    </div>
    <div v-if="p.fire" :style="flame" data-layer="lights" class="fire" aria-hidden="true">
      <PaintedFire/>
    </div>
  </template>
</template>

<style scoped>
[data-layer]{position:absolute;pointer-events:none;user-select:none}
.forest{width:119%;height:126%;left:-9.5%;top:-12%;z-index:-110;filter:brightness(.83);
 transform:translate(calc(var(--view-x)*2.8%),calc(var(--view-y)*2.5%))}
.land{inset:0;width:100%;height:100%;z-index:-100;mask-image:linear-gradient(transparent 4%,#0009 17%,#000 27%)}
.shade{z-index:-30;background:radial-gradient(ellipse,#100a21e6 6%,#1b10317a 45%,transparent 71%)}
[data-layer=luggage],[data-layer=excavation],[data-layer=rocks]{filter:brightness(.88)}
[data-layer=plants]:is([data-art=fern],[data-art=daisy],[data-art=shrub],[data-art=grass]){filter:brightness(.64) saturate(.65)}
[data-layer=interiors]:not(.fabric){filter:brightness(.63)}
/* Reveal the traveller through canvas only when the feet are behind the seam. */
.fabric{
 --behind:clamp(0,calc((var(--line) - var(--focus-depth)) / 20),1);
 mask-image:radial-gradient(circle at calc(var(--focus-x) - var(--local-x)) calc(var(--focus-y) - var(--local-y) - 2.8cqw),
 rgb(0 0 0 / calc(1 - .78 * var(--behind))) 1.8cqw,black 5.6cqw)
}
.glow,.fire:before{position:absolute;aspect-ratio:1;transform:translate(-50%,-50%);background:radial-gradient(#ffbd53b3,#ff881142 34%,transparent 70%);animation:warmth 1.6s ease infinite alternate}
.fire:before{content:'';width:154%;left:50%;top:46%;animation-duration:.46s}
@keyframes warmth{from{opacity:.5}to{opacity:.95}}
@media(prefers-reduced-motion:reduce){.fire:before,.glow{animation:none}}
</style>
