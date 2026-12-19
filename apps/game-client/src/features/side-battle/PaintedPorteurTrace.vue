<script setup lang="ts">
import {computed, onBeforeUnmount, shallowRef, watch} from 'vue';
import type {BattleAnchors} from './formation';
import {porteurFlowFrame,type PorteurFlow} from './paintedPorteurFlow';

const props=defineProps<{flow:PorteurFlow;stable:BattleAnchors;live:BattleAnchors}>();
const time=shallowRef(0);
let raf=0;
function tick(now:number){
  raf=0;
  time.value=now;
  const end=props.flow.at==null?props.flow.start+props.flow.duration
    : props.flow.at+Math.max(125,props.flow.duration-props.flow.lead);
  if(now<end)raf=requestAnimationFrame(tick);
}
watch(()=>[props.flow.id,props.flow.at],()=>{
  if(typeof requestAnimationFrame==='undefined')return;
  if(raf)cancelAnimationFrame(raf);
  tick(performance.now());
},{immediate:true});
onBeforeUnmount(()=>{if(raf)cancelAnimationFrame(raf);});
const frame=computed(()=>porteurFlowFrame(props.flow,props.stable,props.live,time.value));
const leap=computed(()=>props.flow.variant==='bond'||props.flow.variant==='rank-bond');
const flecks=computed(()=>{
  const a=frame.value;
  if(!a||a.contact!=='hit')return [];
  const {center,tail,side}=a;
  return Array.from({length:9},(_,i)=>{
    const direction=(i*2.39+props.flow.ordinal*.66);
    const r=(14+((i*29+23)%35))*Math.sin(tail*Math.PI*.69);
    return {x:center.x+Math.cos(direction)*r+side*tail*11,y:center.y+Math.sin(direction)*r+tail*tail*20,
      r:i%3===0?2.55:1.75};
  });
});
</script>

<template>
  <svg v-if="frame" class="porteur-trace" :class="{ 'porteur-trace--gold': leap || flow.variant==='riposte' }"
    viewBox="0 0 1000 600" preserveAspectRatio="none" aria-hidden="true"
    :data-porteur-choreography="flow.variant" :data-porteur-beat="flow.ordinal+1">
    <g :opacity="frame.charge">
      <g v-if="leap" :transform="`translate(${frame.a.x} ${frame.a.y})`">
        <ellipse rx="23" ry="7" class="air-glint" />
        <path d="M-32 6Q-17-2 0 4M-24 13l6 1M9 10l15-3M20 14l9-1" class="trace-core" />
      </g>
      <g v-else :transform="`translate(${frame.body.x} ${frame.body.y}) scale(${frame.side} 1)`">
        <path d="M14-12L32-17 20-10 18 2Z" class="blade-glint" />
        <path d="M9-20L24-23M29-9L40-12" class="trace-core" />
      </g>
    </g>
    <g v-if="frame.ribbon" :opacity="frame.light">
      <path :d="frame.ribbon" class="trace-wash"/>
      <path :d="frame.ribbon" class="trace-core"/>
      <path v-if="frame.seam" :d="frame.seam" class="trace-seam"/>
    </g>
    <g v-if="frame.contact==='hit'" :opacity="frame.hitFade" data-porteur-contact-kind="hit" :data-porteur-hit-target="flow.recipient">
      <path :d="frame.pale" class="blade-fill" />
      <ellipse v-if="leap" :cx="frame.ground.x" :cy="frame.ground.y" :rx="14+32*frame.tail" :ry="4+10*frame.tail" class="air-glint" />
      <circle v-for="(mark,i) in flecks" :key="i" :cx="mark.x" :cy="mark.y" :r="mark.r" class="fleck" />
    </g>
    <g v-else-if="frame.contact==='guard'" :opacity="frame.hitFade*.72" data-porteur-contact-kind="guard"
      :transform="`translate(${frame.center.x} ${frame.center.y}) scale(${frame.side} 1)`">
      <path d="M-23-20Q-34 0-23 23M-31-12l-12-5m13 19-17 2m18 10-11 7" class="trace-core" />
    </g>
  </svg>
</template>

<style scoped>
.porteur-trace {position:absolute;inset:0;width:100%;height:100%;pointer-events:none;z-index:8;overflow:hidden;
 --edge:#f4e3ff;--pigment:#c29aff;--shadow:#805dd6;}
.porteur-trace--gold {--edge:#fff2cb;--pigment:#efbd76;--shadow:#db7838;}
.porteur-trace path,.porteur-trace ellipse{stroke-linecap:round;stroke-linejoin:round;vector-effect:non-scaling-stroke;}
.trace-wash {fill:none;stroke:var(--shadow);stroke-width:11;opacity:.34;}
.trace-core {fill:none;stroke:var(--edge);stroke-width:1.7;}
.trace-seam {fill:none;stroke:var(--pigment);stroke-width:2;opacity:.68;}
.air-glint {fill:none;stroke:var(--pigment);stroke-width:1.7;opacity:.59;}
.blade-fill {fill:var(--pigment);fill-opacity:.27;stroke:var(--edge);stroke-width:2;}
.blade-glint,.fleck{fill:var(--edge);}
</style>
