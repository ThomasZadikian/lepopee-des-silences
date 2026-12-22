<script setup lang="ts">
import { computed, nextTick, onMounted, onUnmounted, ref } from 'vue';
import { distance, type Point } from '../camp/camp';
import { usePrologueCamera, walkFacing } from '../camp/prologueMotion';
import { paintedActorScale, paintedActorRanges } from '../infinite-way/spatial/paintedActorPerspective';
import PaintedAtmosphere from '../camp/PaintedAtmosphere.vue';
import { templeDoorSupports } from './templeScenery';
import WalkingFigure from '../locomotion/WalkingFigure.vue';
import { entrance, exit, height, inscription, symbols, templePath, threshold, unlocks, width, type SymbolId } from './temple';
import PrologueMenu from '../camp/PrologueMenu.vue';
import ExplorerNotebook from '../camp/ExplorerNotebook.vue';
import '../../ui/nocturne/tokens.css';

const emit = defineEmits<{leave: []}>();
const menuOpen=ref(false);
const notebookOpen=ref(false);
const player = ref<Point>({ ...entrance });
const trail = ref<Point[]>(Array.from({length: 23}, (_,i)=>{
  const points=[{...entrance},{x:865,y:802},{x:752,y:825},{x:836,y:845}];
  const segment=Math.min(2,Math.floor(i/6));
  const a=points[segment]!, b=points[segment+1]!;
  const t=Math.min(1,(i-segment*6)/6);
  return {x:a.x+(b.x-a.x)*t,y:a.y+(b.y-a.y)*t};
}));
const formation = computed(() => [
  { id: 'porteur', point: player.value },
  ...(['mina','thomas','mane'] as const).map((id,i)=>({id,point:trail.value[(i+1)*6] ?? trail.value.at(-1)!})),
]);
const observed = ref(false);
const open = ref(false);
const opening = ref(false);
let doorTimer: ReturnType<typeof setTimeout>;
const arrived = ref(false);
const heading = ref(3);
const reverse = ref(false);
const destination = ref<Point>();
const panel = ref<'inscription'|'door'>();
const actors = computed(() => panel.value === 'door' ? formation.value : formation.value.slice(0, 1));
const detail = ref('');
const dialog = ref<HTMLDialogElement>();
const stage = ref<HTMLElement>();
const world = ref<HTMLElement>();
const reduced = window.matchMedia('(prefers-reduced-motion: reduce)');
const {follow,style:camera,atmosphere,followBlend,toggle:toggleCamera,advance:advanceCamera}=usePrologueCamera(player,width,height,reduced);
let path:Point[] = [], arrival:(()=>void)|undefined;
let frame = 0, last = 0;
const pos = (p:Point) => ({ left: p.x/width*100+'%', top: p.y/height*100+'%' });
const actorPlacement = (p:Point) => ({
  ...pos(p), zIndex:Math.round(p.y),
  '--actor-scale':paintedActorScale(p.y,paintedActorRanges.temple,followBlend.value),
});
const sceneLight = computed(()=>({'--light-x':player.value.x/width*100+'%', '--light-y':(player.value.y-33)/height*100+'%'}));
function stop(){path=[]; arrival=undefined; destination.value=undefined;}
function closePanel(){dialog.value?.close(); panel.value=undefined;}
function walk(point:Point, then?:()=>void){
  if(panel.value || arrived.value || opening.value) return;
  const route=templePath(player.value,point,open.value);
  if(!route.length) return;
  path=distance(player.value,route[0]!)<.01?route.slice(1):route;
  arrival=then; destination.value=route.at(-1);
  if(!path.length){stop(); then?.();}
}
function clickFloor(event:MouseEvent){
  const box=world.value!.getBoundingClientRect();
  walk({x:(event.clientX-box.left)*width/box.width,y:(event.clientY-box.top)*height/box.height});
}
async function inspect(target:'inscription'|'door'){
  if(target==='inscription') observed.value=true;
  detail.value='';
  panel.value=target;
  await nextTick(); dialog.value?.showModal();
}
const goInscription = () => walk(inscription,()=>void inspect('inscription'));
const goDoor = () => open.value
  ? walk(exit,()=>{arrived.value=true;void nextTick(()=>stage.value?.querySelector<HTMLButtonElement>('.terminal button')?.focus());})
  : walk(threshold,()=>void inspect('door'));
function select(id:SymbolId){
  if(unlocks(observed.value,id)){
    open.value=true; closePanel();
    if(!reduced.matches){opening.value=true; doorTimer=setTimeout(()=>{opening.value=false;},1150);}
  }
  else detail.value=observed.value?'La porte ne réagit pas.':'Le motif de la stèle manque encore.';
}
const floorDirection: Record<string, Point> = {
  ArrowUp: {x: 0,y: -1}, ArrowDown: {x: 0,y: 1},
  ArrowLeft: {x: -1,y: 0}, ArrowRight: {x: 1,y: 0},
};
function keyFloor(event:KeyboardEvent){
  const step = floorDirection[event.key];
  if (!step || event.altKey || event.ctrlKey || event.metaKey || menuOpen.value || notebookOpen.value) return;
  event.preventDefault();
  walk({x:player.value.x+step.x*32,y:player.value.y+step.y*32});
}
function key(event:KeyboardEvent){
  if(event.defaultPrevented || event.repeat || panel.value || menuOpen.value || notebookOpen.value || event.ctrlKey || event.metaKey || event.altKey) return;
  switch(event.key.toLowerCase()){
    case 'v':toggleCamera();break;
    case 'e':
      if(distance(player.value,inscription)<64) goInscription();
      else if(distance(player.value,threshold)<72) goDoor();
      break;
    case 'escape':stop();break;
  }
}
function draw(now:number){
  let budget=last?Math.min(.08,(now-last)/1000)*230:0;
  last=now;
  const start=player.value;
  let moving=false;
  while(!menuOpen.value && !notebookOpen.value && path.length && budget>0){
    const from=player.value, point=path[0]!, gap=distance(from,point);
    const step=Math.min(budget,gap);
    if(gap){
      const dx=point.x-from.x,dy=point.y-from.y;
      player.value={x:from.x+dx*step/gap,y:from.y+dy*step/gap};
      moving=true;
      if(distance(trail.value[0]!,player.value)>=8) trail.value=[player.value,...trail.value.slice(0,22)];
    }
    budget-=step;
    if(gap<=step) path.shift();
    if(!path.length){const action=arrival;stop();action?.();}
  }
  if(moving){
    const pose=walkFacing(player.value.x-start.x,player.value.y-start.y);
    heading.value=pose.row;
    reverse.value=pose.flip;
  }
  advanceCamera(now);
  frame=requestAnimationFrame(draw);
}
onMounted(()=>{ stage.value?.focus(); window.addEventListener('keydown',key);frame=requestAnimationFrame(draw);});
onUnmounted(()=>{window.removeEventListener('keydown',key);cancelAnimationFrame(frame);clearTimeout(doorTimer);});
</script>

<template>
  <section class="camp nv temple-preview" aria-label="Temple · prototype">
    <div ref="stage" class="stage" tabindex="-1" :data-view="follow?'follow':'wide'" :data-door-open="open">
      <div ref="world" class="world" :style="[camera,sceneLight]" @click="clickFloor" tabindex="0" aria-label="Carte du vestibule · déplacement aux flèches" @keydown.self="keyFloor">
        <img class="land" src="./art/temple.webp" alt="Vestibule souterrain en pierre, avec une stèle à gauche et une arche au fond." draggable="false">
        <PaintedAtmosphere place="temple" :drift="atmosphere"/>
        <img v-for="support in templeDoorSupports" :key="support.id" class="door-support"
          :data-scenery="support.id" :style="{clipPath:support.clipPath,zIndex:support.foot}"
          src="./art/temple.webp" alt="" aria-hidden="true" draggable="false">
        <div class="stone-door" aria-hidden="true"><i/><i/></div>
        <div class="darkness" aria-hidden="true"/>
        <div v-if="destination" class="target" :style="pos(destination)"/>
        <button type="button" class="site slate" :style="pos(inscription)" aria-label="Examiner la stèle" @click.stop="goInscription"><span class="label">Stèle gravée</span></button>
        <button type="button" class="site threshold" :style="pos(threshold)" :aria-label="open?'Franchir la porte':'Examiner la porte'" @click.stop="goDoor"><span class="label">{{open?'Franchir la porte':'Porte de pierre'}}</span></button>
        <div v-for="a in actors" :key="a.id" class="hero" :data-hero="a.id" aria-hidden="true" :style="actorPlacement(a.point)">
          <WalkingFigure :figure="a.id" :point="a.point" :row="heading" :flip="reverse" :size="width*.078"/>
        </div>
        <span class="lantern" :style="pos(player)" aria-hidden="true"/>
      </div>
      <header><small>Prologue · Prototype</small><h1>Le vestibule du temple</h1></header>
      <div class="prologue-tools">
        <div class="prologue-tools__actions">
          <ExplorerNotebook v-model:open="notebookOpen"/>
          <PrologueMenu v-model:open="menuOpen" @leave="emit('leave')"/>
        </div>
      </div>
      <footer>
        <span class="hint">Clic au sol <b>·</b> V : vue d’ensemble</span>
        <button type="button" class="action" :disabled="arrived || opening" @click="observed?goDoor():goInscription()">{{open?'Franchir la porte':observed?'Rejoindre la porte':'Examiner la stèle'}}</button>
      </footer>
      <div v-if="arrived" class="terminal" role="status">
        <p>Porte franchie. La suite du prologue n’est pas encore accessible.</p>
        <button type="button" @click="emit('leave')">Retour au menu</button>
      </div>
    </div>
    <dialog ref="dialog" aria-labelledby="temple-panel-title" @cancel.prevent="closePanel">
      <div class="dialog-body">
        <small>Interaction provisoire</small>
        <h2 id="temple-panel-title">{{panel==='inscription'?'Stèle gravée':'Porte de pierre'}}</h2>
        <p v-if="panel==='inscription'">Sous l’étoile, un croissant est profondément gravé. <strong>☾</strong></p>
        <p v-else>Trois marques sont gravées sur le seuil. {{observed?'Laquelle correspond à la stèle ?':'Il manque un repère.'}}</p>
        <div class="answers">
          <template v-if="panel==='door' && observed">
            <button type="button" v-for="s in symbols" :key="s.id" @click="select(s.id)">{{s.glyph}} {{s.name}}</button>
          </template>
          <button type="button" @click="closePanel">Fermer <kbd>Échap</kbd></button>
        </div>
        <p v-if="detail" role="status">{{detail}}</p>
      </div>
    </dialog>
  </section>
</template>

<style scoped src="../camp/camp.css"></style>
<style scoped>
.stage{aspect-ratio:16/9;width:min(100vw,177.778vh)}
.hero{width:7.8%}
footer .action{pointer-events:auto}
.door-support{position:absolute;inset:0;width:100%;height:100%;pointer-events:none}
.darkness{position:absolute;inset:0;pointer-events:none;background:radial-gradient(ellipse 32% 43% at var(--light-x) var(--light-y),#cb73210d 0%,transparent 23%,#06060970 66%,#030305ae 100%);z-index:940}
.stone-door{position:absolute;left:43.1%;top:13%;width:13.8%;height:42.5%;z-index:5;overflow:hidden;clip-path:polygon(0 100%,0 35%,3% 29%,10% 21%,21% 13%,35% 6%,50% 0,65% 6%,79% 13%,90% 21%,97% 29%,100% 35%,100% 100%);pointer-events:none;perspective:400px}
.stone-door i{position:absolute;inset:0 50% 0 0;background:#332e2b url('./art/temple.webp') 36% 36%/1200% 560% no-repeat;box-shadow:inset -4px 0 12px #080708bd;transform-origin:left center;transition:transform 1.15s ease,filter 1.15s}
.stone-door i+i{inset:0 0 0 50%;transform-origin:right center;box-shadow:inset 4px 0 12px #080708bd;background-position:33% 37%}
.stage[data-door-open=true] .stone-door i{transform:rotateY(86deg);filter:brightness(.47)}
.stage[data-door-open=true] .stone-door i+i{transform:rotateY(-86deg)}
.camp button.site{position:absolute;transform:translate(-50%,-50%);width:10%;height:11%;border-radius:50%;z-index:945;}
.camp button.site:hover,.camp button.site:focus-visible{box-shadow:inset 0 0 20px #dbab674d}
.site:is(:hover,:focus-visible) .label{opacity:1;white-space:nowrap}
.camp button.slate{height:30%;transform:translate(-50%,-95%)}
.camp button.threshold{height:37%;transform:translate(-50%,-96%)}
.lantern{position:absolute;transform:translate(2.2cqw,-1.7cqw);z-index:952;width:.35cqw;height:.47cqw;background:#fff2b0;border-radius:35%;box-shadow:0 0 .45cqw .19cqw #fdb65fb0,0 0 2.5cqw 1cqw #d5813c70;pointer-events:none}
.terminal{position:absolute;inset:0;z-index:990;display:grid;align-content:center;justify-items:center;background:#090810cf}
.terminal button{border:1px solid #cbaa69a6;padding:0 1.4em}
@media (prefers-reduced-motion:reduce){.stone-door i{transition:none}}
</style>
