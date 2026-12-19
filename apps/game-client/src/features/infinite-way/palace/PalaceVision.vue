<script setup lang="ts">
import { computed } from 'vue'
import { cell } from './palaceLife'
import { themes } from './choreography'
import scenes from './reception.webp'
import folded from './rites.webp'
import banners from './tentures.webp'
import actors from './habitants.webp'
const props = defineProps<{theme:string;motion:boolean}>()
const seats = ['porteur','mina','thomas','mane-canon'].map(n=>new URL(`./assis-${n}.webp`,import.meta.url).href)
const figures = computed(()=>{
  switch(props.theme){
    case 'deuil':return [...seats.map(url=>({url,tile:-1})),{url:scenes,tile:10}]
    case 'fete':return [8,9,8].map(tile=>({url:scenes,tile}))
    case 'melancolique':return [12,15].map(tile=>({url:actors,tile}))
    case 'hostile':return [{url:scenes,tile:13}]
    case 'assoupi':return [{url:banners,tile:themes.indexOf(props.theme)}]
    case 'curieux':return [{url:scenes,tile:14}]
    case 'bienveillant':return [{url:folded,tile:11}]
    case 'oublie':return [{url:scenes,tile:15}]
    default:return [{url:scenes,tile:12}]
  }
})
</script>
<template>
  <div class="vision" :class="[theme,{playing:motion}]" aria-hidden="true">
    <i v-for="({url,tile},i) in figures" :key="i" :class="{seat:tile<0}"
      :style="{backgroundImage:'url('+url+')',...tile<0 ? {} : cell(tile)}"></i>
  </div>
</template>
<style scoped>
.vision { display:flex;align-items:end;justify-content:center;min-height:7rem;background:radial-gradient(ellipse at 50% 100%,#75538275,transparent 71%);overflow:hidden;border-bottom:1px solid #caac7455 }
i { width:5.7rem;max-width:20%;aspect-ratio:1;background-size:400% 400%;background-repeat:no-repeat;transform-origin:bottom }
.seat {background-size:300% 100%;image-rendering:pixelated}
@media (prefers-reduced-motion:no-preference) {
 .playing.deuil .seat:nth-child(2) {animation:turn 3s steps(1) both}
 .playing.deuil .seat {animation:leave 5s both}
 .playing.fete i:first-child,.playing.fete i:last-child {animation:dance 5s ease-in-out both}
 .playing.fete i:last-child {animation-direction:reverse}
 .playing.fete i:nth-child(2),.playing.melancolique i:last-child {animation:appear 4s both}
 .playing.oublie i,.playing.assoupi i,.playing.bienveillant i {animation:float 3s ease-in-out 2}
 .playing.curieux i {animation:dance 4s both}
 .playing.hostile i {animation:shadow 4s both}
 .playing.ordinaire i {animation:chime .45s 2}
}
@keyframes turn {0%{background-position:0 0}40%{background-position:100% 0}85%,100%{opacity:0}}
@keyframes leave {0%,45%{opacity:1}90%,100%{opacity:0}}
@keyframes appear {0%,25%{opacity:0}100%{opacity:1}}
@keyframes dance {0%{transform:translateX(-150%);opacity:0}50%{opacity:.85}100%{transform:translateX(140%);opacity:0}}
@keyframes float {50%{transform:translateY(-16%) rotate(5deg)}}
@keyframes shadow {50%{filter:drop-shadow(25px -20px 3px #000) drop-shadow(-38px -12px 4px #000)}}
@keyframes chime {50%{filter:brightness(1.7)}}
</style>
