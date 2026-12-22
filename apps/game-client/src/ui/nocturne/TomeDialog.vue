<script setup lang="ts" generic="T extends string">
import { computed, onBeforeUnmount, ref } from 'vue';
import { allowsPalaceCinematic } from '../../features/infinite-way/motionPreference';
import NvIcon from './NvIcon.vue';
import './nocturne.css';
import './folio.css';

const props = defineProps<{ label:string; tabs:Record<T,string> }>();
const chapter = defineModel<T>({ required:true });
const chapters=computed(()=>Object.keys(props.tabs) as T[]);
const emit = defineEmits<{ closed:[] }>();
const book = ref<HTMLDialogElement>();
const leaf = ref<HTMLElement>();
const verso = ref<HTMLElement>();
let motion:Animation[] = [];
let closing = false;

function cancelMotion(){
  for (const animation of motion) animation.cancel();
  motion = [];
  if (book.value) delete book.value.dataset.motion;
}
onBeforeUnmount(cancelMotion);

// Only one decorative leaf is composited. The underlying form, focus and draft stay live.
function animate(kind:'open'|'close'|'next'|'previous', done?:()=>void){
  cancelMotion();
  const el=book.value, sheet=leaf.value;
  if (!el || !verso.value || !sheet?.animate || !allowsPalaceCinematic()) { done?.(); return; }
  el.dataset.motion=kind;
  const cover=kind==='open'||kind==='close';
  const timing:KeyframeAnimationOptions={
    duration:cover ? (kind==='open'?720:530) : 420,
    direction:kind==='close'||kind==='previous'?'reverse':'normal',
    easing:'cubic-bezier(.36,.07,.22,1)', fill:'both',
  };
  if(cover){
    // Reveal the left half as the outer board passes the binding.
    motion.push(el.animate([
      {clipPath:'inset(0 0 0 50%)', transform:'translateX(-22%) scale(.88)',opacity:0},
      {clipPath:'inset(0 0 0 50%)', transform:'translateX(-21%) scale(.9)',opacity:1,offset:.12},
      {clipPath:'inset(0 0 0 50%)', transform:'translateX(-9%) scale(.96)',offset:.5},
      {clipPath:'inset(0)', transform:'translateX(0) scale(1)',opacity:1},
    ],timing));
  }
  // Independent faces avoid flattening a preserve-3d subtree during the fade.
  const frames=(base:number)=>[0,7,90,171,180].map((angle,i)=>({
    transform:'rotateY('+(base-angle)+'deg)',
    offset:[0,.12,.5,.87,1][i]!,
    opacity:[cover?1:0,1,1,1,0][i]!,
  }));
  const flip=sheet.animate(frames(0),timing);
  motion.push(flip,verso.value.animate(frames(180),timing));
  flip.onfinish=()=>{
    if(!motion.includes(flip)) return;
    cancelMotion();
    done?.();
  };
}
function show(){
  if(!book.value||book.value.open)return;
  closing=false;
  book.value.showModal();
  animate('open');
}
function close(){
  if(closing || !book.value?.open)return;
  closing=true;
  animate('close',()=>book.value?.close());
}
function choose(key:T,step?:number){
  if(closing||chapter.value===key)return;
  const keys=chapters.value;
  animate((step??keys.indexOf(key)-keys.indexOf(chapter.value))>0?'next':'previous');
  chapter.value=key;
}
function turn(e:KeyboardEvent, step:number){
  const keys=chapters.value;
  const index=(keys.indexOf(chapter.value)+step+keys.length)%keys.length;
  choose(keys[index]!,step);
  (e.currentTarget as HTMLElement).querySelectorAll('button')[index]?.focus();
}
defineExpose({show,close});
</script>

<template>
  <dialog ref="book" class="nv nv-carnet tome" :aria-label="label" :data-chapter="chapter"
    @cancel.prevent="close" @close="emit('closed')" @keydown.stop>
    <header><em>Le Tome des Silences</em>
      <button type="button" aria-label="Fermer le carnet" autofocus @click="close"><NvIcon name="close"/></button>
    </header>
    <nav aria-label="Chapitres" @keydown.left.prevent="turn($event,-1)" @keydown.right.prevent="turn($event,1)">
      <button v-for="key in chapters" :key="key" type="button" :aria-current="key===chapter?'page':undefined"
        @click="choose(key)">{{tabs[key]}}</button>
    </nav>
    <slot/>
    <div class="binding" aria-hidden="true"><div class="leaf" ref="leaf"/><div class="verso" ref="verso"/></div>
  </dialog>
</template>
