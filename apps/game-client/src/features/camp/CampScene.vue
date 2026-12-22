<script setup lang="ts">
import { defineAsyncComponent } from 'vue';
import {computed, nextTick, onMounted, onUnmounted, ref, shallowRef, triggerRef, watch} from 'vue';
import {basile, closeViewObjects, companions, southExitBlocks, southExitNearby, southLookout, siblings, hizumi, approach, distance, entrance, height, path, people, ruin, sites, walkable, width, type Point, type Site} from './camp';
import { createFormation } from './formation';
import { basileBriefing, cameraReminder, campObjective, campQuestStep, southAdvice, type CampQuestPhase } from './campQuest';
import {campSpeakerNames, earlyRastreDialogue, hizumiRecruitDialogue} from './campRecruitDialogue';
import { getSelectedCharacterId } from '../account/selectedCharacter';
import { getAccessToken } from '../account/authSession';
import { playerApi } from '../../shared/api/playerApi';
import { campPieces } from './campScenery';
import { actorOrder } from '../painted-map/scenery';
import PaintedScenery from '../painted-map/PaintedScenery.vue';
import floor from './art/terrain.webp';
import forest from './art/tones/foret.webp';
import groundAtlasUrl from '../../assets/hall-diorama/noeuds.png';
import groundAtlas from '../../assets/hall-diorama/noeuds.json';
import { usePrologueCamera, walkFacing } from './prologueMotion';
import { paintedActorScale, paintedActorRanges } from '../infinite-way/spatial/paintedActorPerspective';
import PaintedAtmosphere from './PaintedAtmosphere.vue';
import WalkingFigure from '../locomotion/WalkingFigure.vue';
import {explorationSheetImages,sourceImage} from '../locomotion/actor';
import {prepareCampImages} from './prepareCampImages';
import CampDialogueText from './CampDialogueText.vue';
import PrologueMenu from './PrologueMenu.vue';
import ExplorerNotebook from './ExplorerNotebook.vue';
import CampLoadingScreen from './CampLoadingScreen.vue';
import NvIcon from '../../ui/nocturne/NvIcon.vue';
import '../../ui/nocturne/tokens.css';

const DepthInspector=import.meta.env.DEV ? defineAsyncComponent(()=>import('../painted-map/DepthInspector.vue')) : undefined;
const inspectDepth=ref(false);
const depthOffsets=ref<Record<string,number>>({});
function previewDepth(id:string,offset?:number){
  if(offset===undefined) delete depthOffsets.value[id];
  else depthOffsets.value[id]=offset;
}
const scenery=computed(()=>import.meta.env.DEV && inspectDepth.value
  ?campPieces.map(p=>p.id in depthOffsets.value?{...p,depth:depthOffsets.value[p.id]}:p)
  :campPieces);
const emit = defineEmits<{leave:[], enter:[]}>();
const art = import.meta.glob<string>('./art/*.webp',{eager:true,import:'default'});
const image = (id:string) => art['./art/'+id+'.webp'];
const world = ref<HTMLElement>();
const modal = ref<HTMLDialogElement>();
const player = ref<Point>({...entrance});
const group=shallowRef(createFormation());
const notice=ref('');
let timer:ReturnType<typeof setTimeout>;
let notesTimer:ReturnType<typeof setTimeout>;
const playerName=ref('');
const phase=ref<CampQuestPhase>('explore');
const southLine=ref<0|1>(0);
const notesHighlighted=ref(false);
let wasNearSouth=false;
function highlightNotes(){
  clearTimeout(notesTimer);
  notesHighlighted.value=true;
  notesTimer=setTimeout(()=>notesHighlighted.value=false,3500);
}
function advanceSouthDialogue(){
  southLine.value=1;
  announce(cameraReminder,6500);
}
async function loadPlayerName(){
  const id=getSelectedCharacterId(), token=getAccessToken();
  if(!id || !token) return;
  try {
    const account=await playerApi.getAccount(token);
    playerName.value=account.characters.find(c=>c.id===id)?.displayName ?? '';
  }catch{ /* The local tutorial remains playable if the profile is unavailable. */ }
}
function announce(text:string, duration=2800){
  clearTimeout(timer);
  notice.value=text;
  timer=setTimeout(()=>notice.value='',duration);
}
const missing=computed(()=>[siblings,hizumi].filter(s=>!group.value.has(s)));
const waiting=computed(()=>companions.filter(c=>!group.value.has(c.site)));
const questTarget=computed(()=>({explore:basile,hizumi,siblings,report:basile,ruins:ruin})[phase.value]);
const faceAssets=import.meta.glob<string>('../../assets/hero-portraits/*-face.webp',{eager:true,import:'default'});
const face=(id:string)=>faceAssets['../../assets/hero-portraits/'+id+'-face.webp'];
const current = ref<Site>();
const lines=shallowRef<ReturnType<typeof hizumiRecruitDialogue>>([]);
const lineIndex=ref(0);
const activeLine=computed(()=>lines.value[lineIndex.value]);
const hasNextLine=computed(()=>lineIndex.value+1<lines.value.length);
const campBriefing=ref('');
const spokenText=computed(()=>activeLine.value?.text ?? (current.value?.id==='basile'
  ? campBriefing.value
  : current.value?.id==='anselme' ? southAdvice[southLine.value] : ''));
const currentSpeaker=computed(()=>activeLine.value && campSpeakerNames[activeLine.value.speaker]);
const busts=import.meta.glob<string>('../../assets/dialogue-portraits/*-neutral.webp',{eager:true,import:'default'});
const currentPortrait=computed(()=>activeLine.value ? busts['../../assets/dialogue-portraits/'+activeLine.value.speaker+'-neutral.webp'] : current.value && image(current.value.id));
const dialogueLabel=computed(()=>current.value?.id==='hizumi' ? campSpeakerNames.mane : current.value?.name);
const hoveredPerson=ref<string>();
const focusedPerson=ref<string>();
const contextLabel=computed(()=>{
  if(current.value) return;
  const id=hoveredPerson.value ?? focusedPerson.value;
  const npc=people.find(person=>person.id===id);
  if(npc) return {at:npc.id==='silas'?porter.value:npc, label:npc.name};
  const recruit=waiting.value.find(person=>person.id===id);
  if(recruit) return {at:recruit,label:recruit.name};
});
function clearHovered(id:string){if(hoveredPerson.value===id) hoveredPerson.value=undefined;}
function clearFocused(id:string){if(focusedPerson.value===id) focusedPerson.value=undefined;}
// Unrecruited companions are on-map NPCs; after joining, only show formation at the ruin event.
const shownMembers = computed(() => current.value?.id === 'ruin' ? group.value.members : []);
const pending = ref<Site>();
const destination = ref<Point>();
const near = computed(()=>sites.find(site=>!group.value.has(site) && distance(player.value,stand(site))<55));
const reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
const reducedMotion=ref(reduced.matches);
function onMotionPreference(event:MediaQueryListEvent){reducedMotion.value=event.matches;}
const {follow,style:camera,atmosphere,followBlend,framing,toggle:toggleCamera,advance:advanceCamera}=usePrologueCamera(player,width,height,reduced);
const keys = new Set<string>();
const menuOpen=ref(false);
const notebookOpen=ref(false);
const campStage=ref<HTMLElement>();
const preparing=ref(true);
const preparation=new AbortController();
watch([menuOpen,notebookOpen],open=>{if(open.some(Boolean)) keys.clear();});
const porter = ref<Point>({...people[2]});
const facing = ref(1);
const flip = ref(false);

let clock=0, walked=0, frame=0, last=0;
let route:Point[]=[];
const place = (p:Point) => ({left:p.x/width*100+'%', top:p.y/height*100+'%'});
const actorPlacement = (p:Point) => ({
  ...place(p), zIndex:actorOrder(p.y),
  '--actor-scale':paintedActorScale(p.y,paintedActorRanges.camp,followBlend.value),
});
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
  if(site.id==='hizumi'){
    if(phase.value!=='hizumi'){
      if(phase.value==='explore') announce('Parlez au Maître d’œuvre Basile.');
      return;
    }
    lines.value=hizumiRecruitDialogue(playerName.value);
  }else if(site.id==='siblings'){
    if(phase.value==='siblings'){
      recruit(siblings,'Mina et Satyr ont rejoint le groupe');
      if(group.value.ready) phase.value=campQuestStep(phase.value,'recruitment-complete');
      return;
    }
    if(phase.value!=='explore' && phase.value!=='hizumi') return;
    lines.value=earlyRastreDialogue;
  }
  if(site.id==='ruin' && phase.value!=='ruins'){
    if(phase.value==='hizumi' || phase.value==='siblings') announce('Groupe incomplet · '+missing.value.map(s=>s.name).join(' · '));
    else announce(phase.value==='explore'?'Parlez au Maître d’œuvre Basile.':campObjective.report);
    return;
  }
  if(site.id==='basile'){
    campBriefing.value=phase.value==='explore' || phase.value==='hizumi' || phase.value==='siblings'
      ? basileBriefing(playerName.value) : '';
  }
  if(site.id==='anselme'){
    southLine.value=0;
    wasNearSouth=true;
    highlightNotes();
  }
  current.value=site;
  await nextTick();
  if(current.value?.id===site.id) modal.value?.showModal();
}
function recruit(site:Site, notification:string){
  group.value.recruit(site,player.value);
  triggerRef(group);
  announce(notification);
}
function dismiss(){
  const renewCameraHint=current.value?.id==='anselme' && southLine.value===1;
  modal.value?.close(); current.value=undefined;
  lines.value=[]; lineIndex.value=0;
  if(renewCameraHint) announce(cameraReminder,6500);
}
function finishSpeech(){
  if(hasNextLine.value){lineIndex.value++;return;}
  if(current.value?.id==='anselme' && southLine.value===0){advanceSouthDialogue();return;}
  const encounter=current.value?.id;
  dismiss();
  if(encounter==='basile') phase.value=campQuestStep(phase.value,'basile-finished');
  if(encounter==='hizumi' && phase.value==='hizumi'){
    recruit(hizumi,'Hizumi a rejoint le groupe');
    phase.value=campQuestStep(phase.value,'hizumi-finished');
  }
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
  const point={x:(event.clientX-rect.left)*width/rect.width,y:(event.clientY-rect.top)*height/rect.height};
  if(southExitBlocks(point)){select(southLookout);return;}
  go(point);
}
const direction:Record<string,[number,number]>={
  arrowup:[0,-1],z:[0,-1],w:[0,-1],arrowdown:[0,1],s:[0,1],
  arrowleft:[-1,0],q:[-1,0],a:[-1,0],arrowright:[1,0],d:[1,0],
};
function keyDown(event:KeyboardEvent){
  if(preparing.value || current.value || menuOpen.value || notebookOpen.value || event.altKey || event.metaKey || event.ctrlKey) return;
  const key=event.key.toLowerCase();
  if(import.meta.env.DEV && key==='f8' && !event.repeat){inspectDepth.value=!inspectDepth.value;return}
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
  if(!preparing.value && !current.value && !menuOpen.value && !notebookOpen.value){
    const before=walked, start=player.value;
    let interacted=advance(dt);
    const nearSouth=southExitNearby(player.value);
    if(nearSouth && !wasNearSouth && !interacted && !current.value){
      void inspect(southLookout);
      interacted=true;
    }
    wasNearSouth=nearSouth;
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
async function revealCamp(){
  const rendered=Array.from(campStage.value?.querySelectorAll('img') ?? []);
  const residentSheets=people.map(person=>image(person.id+'-map')).filter((url):url is string=>!!url);
  const reserves=[...residentSheets,groundAtlasUrl].map(sourceImage);
  await prepareCampImages([...rendered,...reserves,...explorationSheetImages()],preparation.signal);
  if(!preparation.signal.aborted) preparing.value=false;
}

onMounted(()=>{
  void loadPlayerName();
  void revealCamp();
  reduced.addEventListener('change',onMotionPreference);

  window.addEventListener('keydown',keyDown);window.addEventListener('keyup',keyUp);
  window.addEventListener('blur',blur);frame=requestAnimationFrame(draw);
});
onUnmounted(()=>{
  preparation.abort();
  clearTimeout(timer);clearTimeout(notesTimer);
  reduced.removeEventListener('change',onMotionPreference);
  window.removeEventListener('keydown',keyDown);window.removeEventListener('keyup',keyUp);
  window.removeEventListener('blur',blur);cancelAnimationFrame(frame);
});
</script>

<template>
  <section class="camp nv" aria-label="Camp des fouilles">
    <div ref="campStage" class="stage" :aria-busy="preparing" :inert="preparing" :data-view="follow ? 'follow' : 'wide'">
      <div class="world" ref="world" :style="camera" @click="clickGround" tabindex="0" aria-label="Carte du camp · déplacement aux flèches" @keydown.self.stop="keyDown">
        <PaintedScenery :pieces="scenery" :width="width" :height="height" :floor="floor" :forest="forest" :focus="player" :framing="framing" :reduced-motion="reducedMotion"
          description="Campement dans la lumière du matin. Les ruines sont au nord-est."/>
        <PaintedAtmosphere place="camp" :drift="atmosphere"/>
        <DepthInspector v-if="DepthInspector && inspectDepth" :pieces="scenery" :width="width" :height="height" :actor="player" @preview="previewDepth"/>
        <template v-if="follow">
          <svg v-for="object in closeViewObjects" :key="object.id" class="close-detail" role="img" :aria-label="object.label"
            :viewBox="groundDetailBox(object.art)" :style="{...place(object),zIndex:actorOrder(object.y)}">
            <image :href="groundAtlasUrl" :width="groundAtlas.size[0]" :height="groundAtlas.size[1]"/>
          </svg>
        </template>
        <button class="ruins" aria-label="Rejoindre les ruines" @click.stop="select(ruin)"/>
        <div v-if="destination" class="target" :style="place(destination)"/>
        <button v-for="p in people" :key="p.id" :data-person="p.id" class="person" :aria-label="'Voir '+p.name"
          :class="{chosen:pending?.id===p.id || near?.id===p.id}" :style="actorPlacement(p.id==='silas'?porter:p)" @click.stop="select(p)"
          @pointerenter="hoveredPerson=p.id" @pointerleave="clearHovered(p.id)"
          @focusin="focusedPerson=p.id" @focusout="clearFocused(p.id)">
          <WalkingFigure v-if="p.id==='silas'" figure="silas" :resident="image('silas-map')!" :point="porter"
            :row="backwards?1:4" :flip="backwards" :size="width*.061"/>
          <span v-else class="pose" :style="{backgroundImage:'url('+image(p.id+'-map')+')',backgroundPositionX:'33.333%'}"/>
        </button>
        <button v-for="c in waiting" :key="c.id" class="hero recruit" :data-hero="c.id"
          :aria-label="'Recruter '+c.site.name+' · '+c.name" :style="actorPlacement(c)"
          @click.stop="select(c.site)"
          @pointerenter="hoveredPerson=c.id" @pointerleave="clearHovered(c.id)"
          @focusin="focusedPerson=c.id" @focusout="clearFocused(c.id)">
          <WalkingFigure :figure="c.id" :point="c" :row="c.id==='mane'?0:1" :flip="c.id==='thomas'" :size="width*.09"/>
        </button>
        <div v-for="m in shownMembers" :key="'ally-'+m.id" class="hero" aria-hidden="true" :data-hero="m.id"
          :style="actorPlacement(m)">
          <WalkingFigure :figure="m.id" :point="m" :row="m.row" :flip="m.flip" :size="width*.09"/>
        </div>
        <div class="hero" data-hero="porteur" aria-hidden="true" :style="actorPlacement(player)">
          <WalkingFigure figure="porteur" :point="player" :row="facing" :flip="flip" :size="width*.09"/>
        </div>
        <span v-if="contextLabel" class="actor-hint" :style="place(contextLabel.at)" aria-hidden="true">
          {{contextLabel.label}}
        </span>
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
      <div class="prologue-tools">
        <div class="prologue-tools__actions" role="navigation" aria-label="Outils du camp">
          <ExplorerNotebook v-model:open="notebookOpen"/>
          <PrologueMenu v-model:open="menuOpen" @leave="emit('leave')"/>
        </div>
        <div class="notice" role="status">
          <Transition name="camp-notice" mode="out-in"><span v-if="notice" :key="notice" class="notice-card">{{notice}}</span></Transition>
        </div>
      </div>
      <footer>
        <div class="quest-notes" :class="{'quest-notes--highlighted':notesHighlighted}" aria-label="Suivi de quête principale">
          <button type="button" class="quest-action" @click="questTarget && select(questTarget)">
            <NvIcon name="feather" aria-hidden="true"/>
            <span><small>Quête principale</small><span class="quest-current" aria-live="polite">
              <Transition name="camp-goal" mode="out-in"><span :key="phase" class="quest-current-text">{{campObjective[phase]}}</span></Transition>
            </span></span>
          </button>
        </div>
      </footer>
    </div>
    <Transition name="camp-load">
      <CampLoadingScreen v-if="preparing"/>
    </Transition>
    <dialog ref="modal" :class="{'ruins-dialog':current?.id==='ruin','south-dialog':current?.id==='anselme'}" :aria-label="dialogueLabel" @cancel.prevent="dismiss" @click.self="dismiss" @keydown.esc.prevent.stop="dismiss">
      <template v-if="current">
        <img v-if="currentPortrait" :src="currentPortrait" alt=""/>
        <div class="dialog-body">
          <small>{{currentSpeaker ? 'Discussion' : current.job}}</small>
          <h2 aria-live="polite">{{currentSpeaker ?? current.name}}</h2>
          <CampDialogueText v-if="spokenText" :line="lineIndex" :text="spokenText" @finish="finishSpeech">
            <template #default="{advance, typing, hasNext, multi, pageNumber, pageCount}">
              <div class="answers answers--speech">
                <span v-if="multi" class="dialogue-page" aria-label="Page de dialogue">{{pageNumber}} / {{pageCount}}</span>
                <button type="button" class="speech-advance" @click="advance">
                  {{typing?'Afficher le texte':hasNext || hasNextLine || (current.id==='anselme' && southLine===0)?'Continuer ›':'Fermer'}}
                </button>
              </div>
            </template>
          </CampDialogueText>
          <div v-else class="answers">
            <button @click="finishSpeech">{{current.id==='ruin'?'Rester au camp':'Fermer'}} <kbd v-if="current.id!=='basile' || phase!=='report'">Échap</kbd></button>
            <button v-if="current.id==='ruin' && phase==='ruins' && group.ready" @click="dismiss();emit('enter')">Entrer dans le temple ›</button>
          </div>
        </div>
      </template>
    </dialog>
  </section>
</template>

<style scoped src="./camp.css"></style>
