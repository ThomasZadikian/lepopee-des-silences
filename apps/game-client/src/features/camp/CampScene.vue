<script setup lang="ts">
import {computed, nextTick, onMounted, onUnmounted, ref} from 'vue';
import {approach, distance, entrance, height, path, people, ruin, sites, walkable, width, type Point, type Site} from './camp';
import NvIcon from '../../ui/nocturne/NvIcon.vue';
import '../../ui/nocturne/tokens.css';

const emit = defineEmits<{leave:[], enter:[]}>();
const art = import.meta.glob<string>('./art/*.webp',{eager:true,import:'default'});
const image = (id:string) => art['./art/'+id+'.webp'];
const world = ref<HTMLElement>();
const modal = ref<HTMLDialogElement>();
const player = ref<Point>({...entrance});
const follow = ref(false);
const current = ref<Site>();
const pending = ref<Site>();
const destination = ref<Point>();
const near = computed(()=>sites.find(site=>distance(player.value,stand(site))<57));
const reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
const keys = new Set<string>();
const porter = ref<Point>({...people[2]});
const gait = ref(0);
const facing = ref(1);
const flip = ref(false);
const carrying = ref(1);
let clock=0, walked=0, frame=0, last=0;
let route:Point[]=[];
const place = (p:Point) => ({left:p.x/width*100+'%', top:p.y/height*100+'%'});
const camera = computed(()=>{
  const s=follow.value ? 1.48 : 1;
  const pan = (n:number) => Math.min(0,Math.max(1-s,.5-s*n))*100;
  return {transform:'translate('+pan(player.value.x/width)+'%,'+pan(player.value.y/height)+'%) scale('+s+')'};
});
function stand(site:Site){
  if(site.id==='silas') return {x:porter.value.x-74,y:porter.value.y+49};
  return approach(site);
}
function cancel(){
  route=[]; pending.value=undefined; destination.value=undefined;
}
async function inspect(site:Site){
  cancel(); keys.clear();
  facing.value=site.id==='ruin'?4:site.id==='nora'?1:3;
  flip.value=false;
  current.value=site;
  await nextTick();
  modal.value?.showModal();
}
function dismiss(){
  modal.value?.close(); current.value=undefined;
}
function go(to:Point,site?:Site){
  if(current.value || !walkable(to)) return;
  if(site && distance(player.value,to)<55) {void inspect(site); return;}
  const steps=path(player.value,to);
  if(!steps.length) return;
  keys.clear(); route=steps; destination.value=steps.at(-1); pending.value=site;
}
function select(site:Site){
  go(stand(site),site);
}
function clickGround(event:MouseEvent){
  const rect=world.value!.getBoundingClientRect();
  go({x:(event.clientX-rect.left)*width/rect.width,y:(event.clientY-rect.top)*height/rect.height});
}
const direction:Record<string,[number,number]>={
  arrowup:[0,-1],z:[0,-1],w:[0,-1],arrowdown:[0,1],s:[0,1],
  arrowleft:[-1,0],q:[-1,0],a:[-1,0],arrowright:[1,0],d:[1,0],
};
function keyDown(event:KeyboardEvent){
  if(current.value || event.altKey || event.metaKey || event.ctrlKey) return;
  const key=event.key.toLowerCase();
  if(Object.hasOwn(direction,key)){
    event.preventDefault(); cancel(); keys.add(key);
  }else if(!event.repeat){
    if(key==='e' && near.value) select(near.value);
    if(key==='v') follow.value=!follow.value;
    if(key==='escape') cancel();
  }
}
function keyUp(e:KeyboardEvent){keys.delete(e.key.toLowerCase());}
function blur(){keys.clear();last=0;}
function move(x:number,y:number){
  const a=player.value;
  const next={x:a.x+x,y:a.y+y};
  if(!walkable(next)) return false;
  if (x!==0 && y!==0 && (!walkable({x:a.x,y:next.y}) || !walkable({x:next.x,y:a.y}))) return false;
  player.value=next;
  walked+=Math.hypot(x,y);
  flip.value=x<0;
  facing.value=Math.round(Math.atan2(Math.abs(x),y)*4/Math.PI);
  return true;
}
function advance(dt:number){
  let dx=0,dy=0;
  keys.forEach(key=>{dx+=direction[key]![0];dy+=direction[key]![1];});
  const len=Math.hypot(dx,dy);
  let budget=dt*178;
  while(budget>.001){
    const step=Math.min(budget,3);
    if(len){
      const x=dx*step/len,y=dy*step/len;
      if(!move(x,y) && x && y && !move(x,0)) move(0,y);
      budget-=step;
    }else if(route.length){
      const p=route[0]!,a=player.value, gap=distance(a,p);
      const n=Math.min(gap,step);
      if(gap && !move((p.x-a.x)*n/gap,(p.y-a.y)*n/gap)){cancel();break;}
      budget-=n;
      if(gap<=step) route.shift();
      if(!route.length){
        const site=pending.value; cancel();
        if(site && distance(player.value,stand(site))<55) void inspect(site);
      }
    }else break;
  }
}
function draw(now:number){
  const dt=last?Math.min(.1,(now-last)/1000):0; last=now;
  if(!current.value){
    const before=walked;
    advance(dt);
    gait.value=walked===before || reduced.matches?0:[0,2,1,3][Math.floor(walked/15)%4]!;
    if(!reduced.matches && pending.value?.id!=='silas' && distance(player.value,porter.value)>105){
      clock=(clock+dt)%16;
      const t=clock<3 ? 0 : clock<8 ? (clock-3)/5 : clock<11 ? 1 : (16-clock)/5;
      const moving=t>0 && t<1;
      carrying.value=moving?1+Math.floor(clock*6)%2:1;
      if(moving || porter.value.x!==1130+t*150) porter.value={x:1130+t*150,y:415-t*94};
      backwards.value=clock>=8;
    }
  }
  frame=requestAnimationFrame(draw);
}
const backwards=ref(false);
onMounted(()=>{
  window.addEventListener('keydown',keyDown);window.addEventListener('keyup',keyUp);
  window.addEventListener('blur',blur);frame=requestAnimationFrame(draw);
});
onUnmounted(()=>{
  window.removeEventListener('keydown',keyDown);window.removeEventListener('keyup',keyUp);
  window.removeEventListener('blur',blur);cancelAnimationFrame(frame);
});
</script>

<template>
  <section class="camp nv" aria-label="Camp des fouilles">
    <div class="stage">
      <div class="world" ref="world" :style="camera" @click="clickGround">
        <img class="land" src="./art/camp.webp" alt="Campement à la tombée du jour. Les ruines sont au nord-est." draggable="false">
        <div class="hearth" aria-hidden="true"><i v-for="i in 8" :key="i" :style="{'--i':i}"/></div>
        <span v-for="[x,y] in [[445,375],[405,576],[1288,466],[780,300],[978,222]] as const" :key="x" class="light" :style="place({x,y})"/>
        <button class="ruins" aria-label="Rejoindre les ruines" @click.stop="select(ruin)"/>
        <div v-if="destination" class="target" :style="place(destination)"/>
        <button v-for="p in people" :key="p.id" :data-person="p.id" class="person" :aria-label="'Parler à '+p.name"
          :class="{chosen:pending?.id===p.id || near?.id===p.id}" :style="{...place(p.id==='silas'?porter:p),zIndex:Math.round(p.id==='silas'?porter.y:p.y)}" @click.stop="select(p)">
          <span class="pose" :class="{reverse:p.id==='silas' && backwards}"
            :style="{backgroundImage:'url('+image(p.id+'-map')+')',backgroundPositionX:((p.id==='silas'?carrying:1)*100/3)+'%'}"/>
          <span class="label">{{p.name}}</span>
        </button>
        <div class="hero" aria-hidden="true" :style="{...place(player),zIndex:Math.round(player.y)}">
          <span :class="{reverse:flip}" :style="{backgroundPosition:(gait*100/3)+'% '+([0,1,2,4,3][facing]! *20)+'%'}"/>
        </div>
      </div>
      <header><small>Prologue</small><h1>Le Camp des fouilles</h1></header>
      <nav>
        <button type="button" :aria-pressed="follow" @click="follow=!follow" title="Changer de vue (V)"><NvIcon name="observe"/>{{follow?'Vue d’ensemble':'Suivre le Porteur'}}</button>
        <button aria-label="Quitter le camp" title="Quitter le camp" @click="emit('leave')">×</button>
      </nav>
      <footer>
        <span class="hint"><NvIcon name="feather"/> Clic au sol ou ZQSD <b>·</b> V pour changer de vue</span>
        <button v-if="near" class="action" @click="select(near)"><kbd>E</kbd>{{near.id==='ruin'?'Examiner les ruines':'Parler à '+near.name}}</button>
        <button v-else class="action" @click="select(ruin)"><NvIcon name="hall"/> Rejoindre les ruines</button>
      </footer>
    </div>
    <dialog ref="modal" aria-labelledby="name" @cancel.prevent="dismiss" @click.self="dismiss">
      <template v-if="current">
        <img v-if="current.id!=='ruin'" :src="image(current.id)" alt=""/>
        <div class="dialog-body">
          <small>{{current.job}}</small>
          <h2 id="name">{{current.name}}</h2>
          <p v-if="current.id!=='ruin'">PLACEHOLDER</p>
          <div class="answers">
            <button @click="dismiss">{{current.id==='ruin'?'Rester au camp':'Fermer'}} <kbd>Échap</kbd></button>
            <button v-if="current.id==='ruin'" @click="dismiss();emit('enter')">Franchir le seuil ›</button>
          </div>
        </div>
      </template>
    </dialog>
  </section>
</template>

<style scoped src="./camp.css"></style>
