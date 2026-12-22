<script setup lang="ts">
import { companionName } from '../../shared/config/palaceHeroNames';
import { computed, ref, watch, onBeforeUnmount, toRaw } from 'vue';
import type { HallSpatialRunInfo } from '../../features/infinite-way/spatial/hallSpatialPreviewApi';
import type { PalaceView } from '../../features/infinite-way/palace/palaceLife';
import type { PalaceRelationshipFact } from '../../features/party/types/playerTypes';
import { heroPortraitForDefinition } from '../../features/side-battle/heroPortraits';
import PalaceRelationshipsPanel from '../../features/infinite-way/servant/PalaceRelationshipsPanel.vue';
import SessionMenu from '../../features/account/components/SessionMenu.vue';
import { getAccessToken } from '../../features/account/authSession';
import { isDevToolsEnabled } from '../../features/devtools/utils/isDevToolsEnabled';
import { getTraversalAvailability } from '../../features/runs/api/traversalAvailability';
import { playerApi } from '../../shared/api/playerApi';
import SpatialLoadout from './SpatialLoadout.vue';
import { useRunStore } from '../../features/runs/stores/runStore';
import { statLabels } from '../../features/party/constants/statDescriptions';
const labels: Record<string,string> = { ...statLabels, StartingGuard:'Garde initiale' };
import NvIcon from './NvIcon.vue';
import hall from '../../assets/palace-maps/hall-painted.webp';
import palier from '../../assets/palace-maps/palier-painted.webp';
const props = defineProps<{ info:HallSpatialRunInfo; mood?:PalaceView|null; facts?:PalaceRelationshipFact[]; objective:string }>();
const tabs = {party:'Équipe', equipment:'Équipement', talents:'Talents', besace:'Besace', laws:'Lois', journal:'Journal', relations:'Relations', atlas:'Atlas', pause:'Pause'};
type Chapter = keyof typeof tabs;
const page = ref<Chapter>('party');
const chapters = Object.keys(tabs) as Chapter[];
const chapterNumber = computed(() => ['I','II','III','IV','V','VI','VII','VIII','IX'][chapters.indexOf(page.value)]);
function turn(event: KeyboardEvent, step: number) {
  const index = (chapters.indexOf(page.value) + step + chapters.length) % chapters.length;
  page.value = chapters[index]!;
  (event.currentTarget as HTMLElement).querySelectorAll('button')[index]?.focus();
}
const selected = ref('');
const dialog = ref<HTMLDialogElement>();
const member = computed(()=>props.info.party.find(m=>m.id===selected.value) ?? props.info.party[0]);
const run = computed(()=>props.info.run);
const drafts = ref<Record<string,string[]>>({});
const emit = defineEmits<{ changed: [] }>();
const workshop = ref(false);
async function checkWorkshop() {
  const token = isDevToolsEnabled() ? getAccessToken() : null;
  workshop.value = false;
  if (!token || run.value.currentRoom.catalogRoomKey !== 'room.halldentree') return;
  try {
    const [{role}, availability] = await Promise.all([playerApi.getAccount(token), getTraversalAvailability()]);
    workshop.value = token === getAccessToken() && !!availability.developerTrainingEnabled
      && (role === 'Developer' || role === 'Administrator');
  } catch { /* No workshop shortcut without verified access. */ }
}
watch(page, tab => { if (tab === 'pause') void checkWorkshop(); });
let stopWatching: (() => void) | undefined;
onBeforeUnmount(() => stopWatching?.());
function open(key:string, id?:string){
  const store = useRunStore();
  stopWatching?.();
  store.clearCurrentRun();
  store.currentRun = toRaw(props.info.run);
  stopWatching = watch(() => store.currentRun, updated => {
    if (updated?.id === props.info.id && updated.currentRoom.id === props.info.roomId) emit('changed');
  });
  if(id) selected.value=id;
  page.value=chapters.find(chapter => chapter === key) ?? 'party';
  if(!dialog.value?.open)dialog.value?.showModal();
}
defineExpose({open});
</script>
<template>
<dialog class="nv nv-carnet" ref="dialog" aria-label="Carnet de la traversée" :data-chapter="page">
  <header><em>Le Tome des Silences</em><button aria-label="Fermer le carnet" @click="dialog?.close()"><NvIcon name="close"/></button></header>
  <nav aria-label="Chapitres" @keydown.left.prevent="turn($event,-1)" @keydown.right.prevent="turn($event,1)"><button v-for="(label,key) in tabs" :key="key" :aria-current="page===key?'page':undefined" @click="page=key">{{label}}</button></nav>
  <section v-if="member && page==='party'" class="nv-fiche">
    <div><button v-for="m in info.party" :key="m.id" class="nv-line nv-companion" :aria-current="member.id===m.id?'page':undefined" @click="selected=m.id">
      <img v-if="heroPortraitForDefinition(m.definitionKey)?.face" :src="heroPortraitForDefinition(m.definitionKey)?.face" alt="">
      <span>{{ companionName(m.definitionKey, m.displayName) }}<small>{{m.currentVitality}} / {{m.maxVitality}} PV</small></span></button></div>
    <img v-if="heroPortraitForDefinition(member.definitionKey)" :src="heroPortraitForDefinition(member.definitionKey)?.figure" alt="">
    <article :key="member.id"><small class="folio-title">Compagnon · {{ info.party.indexOf(member)+1 }} / {{ info.party.length }}</small><h2>{{ companionName(member.definitionKey, member.displayName) }}</h2>
      <div class="nv-vitals">
        <label>Vitalité <b>{{member.currentVitality}} / {{member.maxVitality}}</b>
          <progress :max="member.maxVitality" :value="member.currentVitality"/></label>
        <label v-if="member.maxMana">Mana <b>{{member.mana}} / {{member.maxMana}}</b>
          <progress :max="member.maxMana" :value="member.mana"/></label>
      </div>
      <div class="nv-stats"><span>Garde <b>{{member.guard}}</b></span><span v-for="s in member.combatStats?.filter(s => !['MaxVitality','Mana'].includes(s.stat))" :key="s.stat">{{labels[s.stat] ?? s.stat}} <b>{{s.total}}</b></span></div>
      <details><summary>Compétences</summary><p v-for="s in member.skills" :key="s.key">{{s.displayName}}</p></details>
    </article>
  </section>
  <SpatialLoadout v-else-if="page==='equipment' || page==='talents'" :page="page"
    v-model:selected="selected" v-model:drafts="drafts"/>
  <PalaceRelationshipsPanel v-else-if="page==='relations' && facts?.length" :facts="facts??[]"/>
  <section v-else :key="page" class="folio-spread">
    <div class="folio-index">
      <small class="folio-title">Chapitre {{ chapterNumber }}</small>
      <h2>{{ tabs[page] }}</h2>
      <img v-if="page==='atlas' || page==='journal' || page==='pause'" class="folio-location"
        :src="info.roomKey==='room.palier' ? palier : hall" alt="">
      <span v-else class="folio-emblem" aria-hidden="true"/>
      <p v-if="page==='journal' || page==='atlas'">{{objective}}</p>
      <p v-else>{{info.roomName}}</p>
    </div>
    <article v-if="page==='besace'"><h2>Besace · {{run.inventoryItems?.length ?? 0}} / {{run.runItemCapacity}}</h2>
      <p v-if="!run.inventoryItems?.length">La besace est vide.</p>
      <details v-for="item in run.inventoryItems" :key="item.id"><summary>{{item.displayName}} × {{item.quantity}}</summary>{{item.description}}</details>
    </article>
    <article v-else-if="page==='laws'"><h2>Lois du Palais</h2>
      <p v-if="!run.activePalaceLaws?.length">Aucune loi active.</p>
      <details v-for="law in run.activePalaceLaws" :key="law.key"><summary>{{law.displayName}}</summary>{{law.description}}</details>
    </article>
    <article v-else-if="page==='journal'"><h2>Carnet de bord</h2>
      <p v-if="!run.journalEnabled">Le Carnet de bord est nécessaire pour lire les entrées de la traversée.</p>
      <template v-else><p v-for="(entry,i) in run.journalEntries" :key="i">{{entry.roomDisplayName}} · {{entry.text}}</p></template>
      <p v-for="(text,i) in mood?.history" :key="i">{{text}}</p>
    </article>

    <article v-else-if="page==='atlas'"><h2>Atlas des Veilles</h2>
      <p v-for="room in run.rooms" :key="room.id">{{room.id===info.roomId?'✦':'◇'}} {{room.catalogName || room.roomType}}</p>
      <p v-for="(text,i) in mood?.traces" :key="i">{{text}}</p>
    </article>
    <article v-else-if="page==='relations'"><h2>Visages connus</h2>
      <PalaceRelationshipsPanel :facts="[]"/>
    </article>
    <article v-else><h2>Traversée en pause</h2><button class="nv-line" @click="dialog?.close()">Reprendre</button>
      <RouterLink :to="{name:'threshold'}">Retour à l’accueil</RouterLink>
      <RouterLink :to="{name:'tutoriel'}">Aide & références</RouterLink>
      <RouterLink v-if="workshop && !run.spatialMerchantAttemptId" :to="{name:'developer-island',query:{hall:run.id}}">Atelier de combat</RouterLink>
      <SessionMenu inline/>
    </article>
  </section>
</dialog>
</template>

<style src="./folio.css"></style>
