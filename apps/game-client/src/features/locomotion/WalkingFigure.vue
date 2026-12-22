<script setup lang="ts">
import {onMounted,onUnmounted,ref} from 'vue';
import {createResident} from './resident';
import {createActor,sourceImage} from './actor';
const props=defineProps<{figure:string;resident?:string;point:{x:number;y:number};row:number;flip:boolean;size:number}>();
const surface=ref<HTMLCanvasElement>();
let frame=0;
onMounted(()=>{
 const canvas=surface.value!;
 const img=props.resident && sourceImage(props.resident);
 const render=img?createResident(canvas,img,img,-1,true):createActor(canvas,props.figure);
 const reduced=matchMedia('(prefers-reduced-motion: reduce)');
 let x=props.point.x,y=props.point.y,previous=0;
 function tick(now:number){
   const elapsed=previous?(now-previous)/1000:0;
   const travel=Math.hypot(props.point.x-x,props.point.y-y)*128/props.size;
   x=props.point.x;y=props.point.y;previous=now;
   render(elapsed,travel,props.row,props.flip,!reduced.matches);
   frame=requestAnimationFrame(tick);
 }
 frame=requestAnimationFrame(tick);
});
onUnmounted(()=>cancelAnimationFrame(frame));
</script>
<template>
 <canvas ref="surface" width="192" height="192" aria-hidden="true" :data-bearing="flip ? -row : row" />
</template>
<style scoped>
canvas{position:absolute;inset:0;width:100%;height:100%;pointer-events:none;filter:drop-shadow(0 2px 2px #190e18a6)}
</style>
