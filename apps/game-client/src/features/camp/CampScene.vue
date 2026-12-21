<script setup lang="ts">
import {computed, nextTick, onMounted, onUnmounted, ref, shallowRef, triggerRef} from 'vue';
import {closeViewObjects, companions, siblings, hizumi, approach, distance, entrance, height, path, people, ruin, sites, walkable, width, type Point, type Site} from './camp';
import { createFormation } from './formation';
import { campOccluders } from './campScenery';
import groundAtlasUrl from '../../assets/hall-diorama/noeuds.png';
import groundAtlas from '../../assets/hall-diorama/noeuds.json';
import { usePrologueCamera, walkFacing } from './prologueMotion';
import WalkingFigure from '../locomotion/WalkingFigure.vue';
import NvIcon from '../../ui/nocturne/NvIcon.vue';
import '../../ui/nocturne/tokens.css';

const emit = defineEmits<{leave:[], enter:[]}>();
const art = import.meta.glob<string>('./art/*.webp',{eager:true,import:'default'});
const image = (id:string) => art['./art/'+id+'.webp'];
const world = ref<HTMLElement>();
const modal = ref<HTMLDialogElement>();
const player = ref<Point>({...entrance});
const group=shallowRef(createFormation());
const notice=ref('');
let timer:ReturnType<typeof setTimeout>;
function announce(text:string){
  clearTimeout(timer);
  notice.value=text;
  timer=setTimeout(()=>notice.value='',2800);
}
const missing=computed(()=>[siblings,hizumi].filter(s=>!group.value.has(s)));
const waiting=computed(()=>companions.filter(c=>!group.value.has(c.site)));
const objective=computed(()=>missing.value.length?'Recruter '+missing.value[0]!.name:'Rejoindre les ruines');
const faceAssets=import.meta.glob<string>('../../assets/hero-portraits/*-face.webp',{eager:true,import:'default'});
const face=(id:string)=>faceAssets['../../assets/hero-portraits/'+id+'-face.webp'];
const current = ref<Site>();
// Unrecruited companions are on-map NPCs; after joining, only show formation at the ruin event.
const shownMembers = computed(() => current.value?.id === 'ruin' ? group.value.members : []);
const pending = ref<Site>();
const destination = ref<Point>();
const near = computed(()=>sites.find(site=>!group.value.has(site) && distance(player.value,stand(site))<55));
const reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
const {follow,style:camera,toggle:toggleCamera,advance:advanceCamera}=usePrologueCamera(player,width,height,reduced);
const keys = new Set<string>();
const porter = ref<Point>({...people[2]});
const facing = ref(1);
const flip = ref(false);

let clock=0, walked=0, frame=0, last=0;
let route:Point[]=[];
const place = (p:Point) => ({left:p.x/width*100+'%', top:p.y/height*100+'%'});
function groundDetailBox(art: keyof typeof groundAtlas.frames) {
  const {rect, pivot, width, height} = groundAtlas.frames[art];
  return [rect[0]! + pivot[0]! - width / 2, rect[1]! + pivot[1]! - height, width, height].join(' ');
}
function stand(site:Site){
  if(site.id==='silas') return {x:porter.value.x-74,y:porter.value.y+49};
  return approach(site);
}
function cancel(){
  route=[]; pending.value=undefined; destination.value=undefined;
}
async function inspect(site:Site){
  cancel(); keys.clear();
  facing.value=site.id==='ruin'?3:site.id==='nora'?1:4;
  flip.value=false;
  if(site.id==='siblings' || site.id==='hizumi'){
    group.value.recruit(site,player.value);
    triggerRef(group);
    announce(site.id==='siblings'?'Mina et Satyr ont rejoint le groupe':'Hizumi a rejoint le groupe');
    return;
  }
  if(site.id==='ruin' && !group.value.ready){
    announce('Groupe incomplet · '+missing.value.map(s=>s.name).join(' · '));
    return;
  }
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
  if(group.value.has(site)) return;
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
    if(key==='v') toggleCamera();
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
        if(site && distance(player.value,stand(site))<55) {void inspect(site); return true;}
      }
    }else break;
  }
  return false;
}
function draw(now:number){
  const dt=last?Math.min(.1,(now-last)/1000):0; last=now;
  if(!current.value){
    const before=walked, start=player.value;
    const interacted=advance(dt);
    if(walked!==before && !interacted){
      const pose=walkFacing(player.value.x-start.x,player.value.y-start.y);
      facing.value=pose.row;
      flip.value=pose.flip;
    }else walked=0;
    if(group.value.advance(player.value,dt)) triggerRef(group);
    if(!reduced.matches && pending.value?.id!=='silas' && distance(player.value,porter.value)>105){
      clock=(clock+dt)%16;
      const t=clock<3 ? 0 : clock<8 ? (clock-3)/5 : clock<11 ? 1 : (16-clock)/5;
      const moving=t>0 && t<1;

      if(moving || porter.value.x!==1130+t*150) porter.value={x:1130+t*150,y:415-t*94};
      backwards.value=clock>=8;
    }
  }
  advanceCamera(now);
  frame=requestAnimationFrame(draw);
}
const backwards=ref(false);
onMounted(()=>{

  window.addEventListener('keydown',keyDown);window.addEventListener('keyup',keyUp);
  window.addEventListener('blur',blur);frame=requestAnimationFrame(draw);
});
onUnmounted(()=>{
  clearTimeout(timer);
  window.removeEventListener('keydown',keyDown);window.removeEventListener('keyup',keyUp);
  window.removeEventListener('blur',blur);cancelAnimationFrame(frame);
});
</script>

<template>
  <section class="camp nv" aria-label="Camp des fouilles">
    <div class="stage" :data-view="follow ? 'follow' : 'wide'">
      <div class="world" ref="world" :style="camera" @click="clickGround">
        <img class="land" src="./art/camp.webp" alt="Campement à la tombée du jour. Les ruines sont au nord-est." draggable="false">
        <img v-for="prop in campOccluders" :key="prop.id" class="land prop-foreground"
          :data-scenery="prop.id" :style="{clipPath: prop.clipPath, zIndex: prop.foot}"
          src="./art/camp.webp" alt="" aria-hidden="true" draggable="false">
        <template v-if="follow">
          <svg v-for="object in closeViewObjects" :key="object.id" class="close-detail" role="img" :aria-label="object.label"
            :viewBox="groundDetailBox(object.art)" :style="{...place(object),zIndex:object.y}">
            <image :href="groundAtlasUrl" :width="groundAtlas.size[0]" :height="groundAtlas.size[1]"/>
          </svg>
        </template>
        <div class="hearth" aria-hidden="true"><i v-for="i in 8" :key="i" :style="{'--i':i}"/></div>
        <span v-for="[x,y] in [[445,375],[405,576],[1288,466],[780,300],[978,222]] as const" :key="x" class="light" :style="place({x,y})"/>
        <button class="ruins" aria-label="Rejoindre les ruines" @click.stop="select(ruin)"/>
        <div v-if="destination" class="target" :style="place(destination)"/>
        <button v-for="p in people" :key="p.id" :data-person="p.id" class="person" :aria-label="'Voir '+p.name"
          :class="{chosen:pending?.id===p.id || near?.id===p.id}" :style="{...place(p.id==='silas'?porter:p),zIndex:Math.round(p.id==='silas'?porter.y:p.y)}" @click.stop="select(p)">
          <WalkingFigure v-if="p.id==='silas'" figure="silas" :resident="image('silas-map')!" :point="porter"
            :row="backwards?1:4" :flip="backwards" :size="width*.061"/>
          <span v-else class="pose" :style="{backgroundImage:'url('+image(p.id+'-map')+')',backgroundPositionX:'33.333%'}"/>
          <span class="label">{{p.name}}</span>
        </button>
        <button v-for="c in waiting" :key="c.id" class="hero recruit" :data-hero="c.id"
          :aria-label="'Recruter '+c.site.name+' · '+c.name" :style="{...place(c),zIndex:c.y}"
          @click.stop="select(c.site)">
          <WalkingFigure :figure="c.id" :point="c" :row="c.id==='mane'?0:1" :flip="c.id==='thomas'" :size="width*.09"/>
          <em class="label">{{c.name}}</em>
        </button>
        <div v-for="m in shownMembers" :key="'ally-'+m.id" class="hero" aria-hidden="true" :data-hero="m.id"
          :style="{...place(m),zIndex:Math.round(m.y)}">
          <WalkingFigure :figure="m.id" :point="m" :row="m.row" :flip="m.flip" :size="width*.09"/>
        </div>
        <div class="hero" data-hero="porteur" aria-hidden="true" :style="{...place(player),zIndex:Math.round(player.y)}">
          <WalkingFigure figure="porteur" :point="player" :row="facing" :flip="flip" :size="width*.09"/>
        </div>
      </div>
      <aside class="roster" aria-label="Groupe">
        <img :src="face('porteur')" alt="Le Porteur">
        <button v-for="c in companions" :key="c.id" :disabled="group.has(c.site)" :title="c.name"
          :aria-label="group.has(c.site)?c.name+' dans le groupe':'Rejoindre '+c.name" @click="select(c.site)">
          <img :src="face(c.id)" alt=""/>
        </button>
        <output>{{group.members.length+1}} / 4</output>
      </aside>
      <header><small>Prologue</small><h1>Le Camp des fouilles</h1></header>
      <div class="camp-camera">
        <nav aria-label="Caméra et sortie du camp">
          <button type="button" :aria-pressed="!follow" @click="toggleCamera()" title="Changer de vue (V)"><NvIcon name="observe"/>{{follow?'Vue d’ensemble':'Suivre le Porteur'}}</button>
          <button aria-label="Quitter le camp" title="Quitter le camp" @click="emit('leave')">×</button>
        </nav>
        <div class="notice" role="status">
          <Transition name="camp-notice"><span v-if="notice" class="notice-card">{{notice}}</span></Transition>
        </div>
      </div>
      <footer>
        <span class="hint"><NvIcon name="feather"/> Clic au sol ou ZQSD <b>·</b> V pour changer de vue</span>
        <button v-if="near && (near.id==='siblings'||near.id==='hizumi')" class="action" @click="select(near)"><kbd>E</kbd>Recruter {{near.name}}</button>
        <button v-else-if="near && (near.id!=='ruin'||group.ready)" class="action" @click="select(near)"><kbd>E</kbd>{{near.id==='ruin'?'Examiner les ruines':'Voir '+near.name}}</button>
        <button v-else class="action" @click="select(missing[0] ?? ruin)"><NvIcon :name="group.ready?'hall':'team'"/> {{objective}}</button>
      </footer>
    </div>
    <dialog ref="modal" :class="{'ruins-dialog':current?.id==='ruin'}" aria-labelledby="name" @cancel.prevent="dismiss" @click.self="dismiss">
      <template v-if="current">
        <img v-if="current.id!=='ruin'" :src="image(current.id)" alt=""/>
        <div class="dialog-body">
          <small>{{current.job}}</small>
          <h2 id="name">{{current.name}}</h2>
          <div class="answers">
            <button @click="dismiss">{{current.id==='ruin'?'Rester au camp':'Fermer'}} <kbd>Échap</kbd></button>
            <button v-if="current.id==='ruin' && group.ready" @click="dismiss();emit('enter')">Entrer dans le temple ›</button>
          </div>
        </div>
      </template>
    </dialog>
  </section>
</template>

<style scoped src="./camp.css"></style>
