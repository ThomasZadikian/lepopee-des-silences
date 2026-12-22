<script setup lang="ts">
import {computed, nextTick, onBeforeUnmount, onMounted, ref, watch} from 'vue';
import {revealDialogueText, useDialogueMotion} from '../dialogue/dialogueReveal';
import {campDialoguePages} from './campDialoguePages';

const props=defineProps<{text:string; line?:number}>();
const emit=defineEmits<{finish:[]}>();
const box=ref<HTMLElement>();
const probe=ref<HTMLElement>();
const pages=ref<string[]>([]);
const index=ref(0);
const page=computed(()=>pages.value[index.value]??'');
const multi=computed(()=>pages.value.length>1);
const shown=ref('');
const typing=ref(false);
const motion=useDialogueMotion(()=>undefined);
let observer:ResizeObserver|undefined;
let disposed=false;
let cancel:(()=>void)|undefined;

function paginate(){
  const measuring=probe.value;
  if(disposed || !measuring || !measuring.clientWidth) return;
  const lineHeight=Number.parseFloat(getComputedStyle(measuring).lineHeight);
  const chunks=campDialoguePages(props.text,chunk=>{
    measuring.textContent=chunk;
    return measuring.scrollHeight<=lineHeight*3+1;
  });
  measuring.textContent='';
  if(chunks.length===pages.value.length && chunks.every((chunk,i)=>chunk===pages.value[i])) return;
  // A resize should not take the reader back to the start of the exchange.
  const seen=pages.value.slice(0,index.value).join(' ').length;
  let consumed=0, target=0;
  while(target<chunks.length-1 && consumed+chunks[target]!.length<seen){
    consumed+=chunks[target]!.length+1;
    target++;
  }
  pages.value=chunks;
  index.value=target;
}
function finishWriting(){
  cancel?.();
  cancel=undefined;
  shown.value=page.value;
  typing.value=false;
}
function advance(){
  if(!page.value) return;
  if(typing.value){finishWriting();return;}
  if(index.value+1<pages.value.length){index.value++;return;}
  emit('finish');
}

watch([()=>props.text,()=>props.line],()=>{
  pages.value=[];
  index.value=0;
  void nextTick(paginate);
},{flush:'sync'});
watch([page,motion,index],([text,animated],_,onCleanup)=>{
  if(!text || !animated){finishWriting();return;}
  shown.value='';
  typing.value=true;
  const stop=revealDialogueText(text,false,(value,done)=>{
    shown.value=value;
    if(done) finishWriting();
  });
  cancel=stop;
  onCleanup(stop);
},{immediate:true});
onMounted(()=>{
  let width=0, lineHeight='';
  observer=new ResizeObserver(()=>{
    const measuring=probe.value;
    if(!measuring) return;
    const nextWidth=measuring.clientWidth, nextLineHeight=getComputedStyle(measuring).lineHeight;
    // The box can now shrink between pages; that height change doesn't reflow the text.
    if(nextWidth===width && nextLineHeight===lineHeight) return;
    width=nextWidth;lineHeight=nextLineHeight;
    paginate();
  });
  if(box.value) observer.observe(box.value);
  void document.fonts?.ready.then(paginate);
  void nextTick(paginate);
});
onBeforeUnmount(()=>{disposed=true;observer?.disconnect();cancel?.();});
</script>

<template>
  <div ref="box" class="camp-dialogue-text" :data-typing="typing" :data-page="index+1" :data-pages="pages.length">
    <div ref="probe" class="copy probe" aria-hidden="true"/>
    <p class="copy spoken" aria-hidden="true">{{shown}}<span class="unwritten">{{page.slice(shown.length)}}</span></p>
    <p class="sr-only" aria-live="polite" aria-atomic="true">{{page}}</p>
  </div>
  <slot :advance="advance" :typing="typing" :has-next="index+1<pages.length" :multi="multi" :page-number="index+1" :page-count="pages.length" />
</template>

<style scoped>
.camp-dialogue-text{position:relative;margin:.65em 0;min-width:0}
.copy{display:block;width:100%;margin:0;padding:0;line-height:1.32;overflow-wrap:anywhere;white-space:normal;color:#fff1d7}
.probe{position:absolute;inset:0 auto auto 0;visibility:hidden;pointer-events:none}
.unwritten{visibility:hidden}
.sr-only{position:absolute;width:1px;height:1px;margin:-1px;padding:0;overflow:hidden;clip-path:inset(50%);white-space:nowrap}
</style>
