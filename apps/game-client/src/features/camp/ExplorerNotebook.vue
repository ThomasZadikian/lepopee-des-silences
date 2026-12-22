<script setup lang="ts">
import { computed, ref, watch } from 'vue';
import { getSelectedCharacterId } from '../account/selectedCharacter';
import type { ItemDefinitionView } from '../party/types/itemTypes';
import { equipmentPositions } from '../runs/components/team-management/runEquipment';
import { itemsApi } from '../party/api/itemsApi';
import { usePlayerStore } from '../party/stores/playerStore';
import { statLabels, statDescriptions, statOrder, statValue } from '../party/constants/statDescriptions';
import type { PlayerCharacterView, PlayerStatKind } from '../party/types/playerTypes';
import StatRadarChart from '../runs/components/team-management/StatRadarChart.vue';
import { heroPortraitForDefinition } from '../side-battle/heroPortraits';
import { companionName } from '../../shared/config/palaceHeroNames';
import NvIcon from '../../ui/nocturne/NvIcon.vue';
import TomeDialog from '../../ui/nocturne/TomeDialog.vue';

const open=defineModel<boolean>('open',{default:false});
const dialog=ref<{show():void}>();
const tabs={equipe:'Équipe',statistiques:'Statistiques',equipement:'Équipement'};
const page=ref<keyof typeof tabs>('statistiques');
const player=usePlayerStore();
const selected=ref<string|null>(null);
const roster=computed(()=>player.profile?.characters??[]);
const hero=computed(()=>roster.value.find(c=>c.id===selected.value)??roster.value[0]);
const stats:PlayerStatKind[]=['AttackPower','MagicAttack','Defense','MagicDefense','StartingGuard','Speed','Focus'];
const values=computed(()=>Object.fromEntries(statOrder.map(k=>[k,statValue(hero.value?.stats,k)])) as Record<PlayerStatKind,number>);
const catalog=ref(new Map<string,ItemDefinitionView>());
const equipped=computed(()=>hero.value?.items.filter(i=>i.isEquipped)??[]);
const slotName=(slot?:string)=>slot==='Weapon'?'Arme':slot==='Accessory'?'Accessoire':slot==='Relic'?'Relique':'Objet';
function shortName(c:PlayerCharacterView) {
  return companionName(c.definitionKey,c.displayName).replace(/ (Hisore|Mastore|Rastre)$/u,'');
}

function reveal(){
  selected.value=getSelectedCharacterId();
  page.value='statistiques';
  open.value=true;
  dialog.value?.show();
  void player.loadProfile();
}
watch(page,async key=>{
  if(key!=='equipement'||catalog.value.size)return;
  try {
    const {items}=await itemsApi.listActive();
    catalog.value=new Map(items.map(item=>[item.key,item]));
  } catch { /* Local slots remain available without the catalogue. */ }
});
</script>

<template>
  <div class="explorer-notebook">
    <button type="button" class="explorer-notebook__toggle" aria-label="Carnet des explorateurs"
      aria-haspopup="dialog" :aria-expanded="open" @click="reveal">
      <NvIcon name="book"/> Carnet
    </button>
    <TomeDialog ref="dialog" v-model="page" label="Carnet des explorateurs" :tabs="tabs" @closed="open=false">
      <section v-if="open && hero" class="nv-fiche">
        <div>
          <button v-for="c in roster" :key="c.id" type="button" class="nv-line nv-companion"
            :aria-label="companionName(c.definitionKey,c.displayName)" :aria-current="hero.id===c.id?'page':undefined" @click="selected=c.id">
            <img v-if="heroPortraitForDefinition(c.definitionKey)" :src="heroPortraitForDefinition(c.definitionKey)?.face" alt="">
            <span>{{shortName(c)}}</span>
          </button>
        </div>
        <img v-if="heroPortraitForDefinition(hero.definitionKey)" :src="heroPortraitForDefinition(hero.definitionKey)?.figure" alt="">
        <article :key="hero.id+page">
          <small class="folio-title">Profil · {{roster.indexOf(hero)+1}} / {{roster.length}} · Hors traversée</small>
          <h2>{{page==='equipe'?'Équipe':companionName(hero.definitionKey,hero.displayName)}}</h2>
          <template v-if="page==='statistiques'">
            <div class="nv-vitals">
              <label>Vitalité max <b>{{values.MaxVitality}}</b>
                <progress v-if="values.MaxVitality" aria-hidden="true" :value="values.MaxVitality" :max="values.MaxVitality"/></label>
              <label>Mana <b>{{values.Mana}}</b>
                <progress v-if="values.Mana" aria-hidden="true" :value="values.Mana" :max="values.Mana"/></label>
            </div>
            <div class="nv-stats">
              <span v-for="key in stats" :key="key" class="cst-row"><span>{{statLabels[key]}}</span><b>{{values[key]}}</b></span>
              <span>Charge <b>0 / 5</b></span>
            </div>
            <details><summary>Lire les caractéristiques</summary>
              <p v-for="key in statOrder" :key="key"><b>{{statLabels[key]}}</b> · {{statDescriptions[key]}}</p>
              <p>La charge revient à zéro après chaque combat.</p>
              <StatRadarChart :values="values"/>
            </details>
          </template>
          <template v-else-if="page==='equipe'">
            <div v-for="c in roster" :key="c.id" class="team-entry">
              <b>{{companionName(c.definitionKey,c.displayName)}}</b>
              <span>{{c.stats.maxVitality}} PV · {{c.stats.mana}} PM</span>
              <small>{{c.skills.filter(s=>s.isEquipped).length}} / {{c.maxEquippedSkills}} compétences équipées</small>
            </div>
          </template>
          <template v-else>
            <h3>Équipement</h3>
            <p v-if="!equipped.length">Aucun objet équipé.</p>
            <p v-for="item in equipped" :key="item.itemInstanceId??item.itemKey" class="profile-item">
              {{item.position ? equipmentPositions[item.position] : slotName(item.slot)}}
              <b>{{catalog.get(item.itemKey)?.displayName??item.itemKey}}</b>
              <small>{{catalog.get(item.itemKey)?.description}}</small>
            </p>
          </template>
        </article>
      </section>
      <section v-else-if="open" class="folio-spread">
        <div class="folio-index"><h2>Carnet des explorateurs</h2></div>
        <article><p v-if="player.isLoading" role="status">Chargement…</p>
          <p v-else-if="player.error" role="alert">Les fiches du profil sont indisponibles pour le moment.</p>
          <p v-else>Aucun personnage disponible.</p>
        </article>
      </section>
    </TomeDialog>
  </div>
</template>

<style scoped>
.explorer-notebook{pointer-events:auto}
.explorer-notebook__toggle{display:inline-flex;align-items:center;gap:.45rem;min-height:44px;padding:0 1.15rem;border:0;
  color:#fff0d6;background:var(--wash,#241c31) center/100% 100% no-repeat;text-shadow:0 1px 5px #090714;cursor:pointer;font:inherit}
.explorer-notebook__toggle svg{width:1.05rem;height:1.05rem;color:#ffda99}
.explorer-notebook__toggle:focus-visible{outline:2px solid #ffd684;outline-offset:3px}
.team-entry,.profile-item{display:flex;flex-wrap:wrap;justify-content:space-between;gap:.35em;border-bottom:1px solid #dec69855;padding:.45em 0}
.team-entry small,.profile-item small{width:100%;color:#e5d7cd}
</style>
