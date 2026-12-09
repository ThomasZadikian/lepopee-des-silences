<script setup lang="ts">
import { computed, nextTick, ref, useId } from 'vue';
import EmotionalTypeBadge from '../combat/components/EmotionalTypeBadge.vue';
import type { DeveloperTrainingScenario } from '../runs/types/runTypes';
import { frenzySkillKey, lastBastionSkillKey, porteurAdvancedSkillDetails, rafaleSkillKey, rankWideBondSkillKey } from '../side-battle/porteurTalentEffects';

type TalentPreset = Extract<DeveloperTrainingScenario, `talent-${string}`>;
const model = defineModel<TalentPreset | null>({ required: true });
defineProps<{ disabled: boolean }>();

const firstRow = [
  { id: 'talent-interposition', name: 'Interposition', tone: 'amber', register: 'effroi', hint: 'Rejoindre le rang',
    path: 'M6 17 12 7l6 10M12 7v14M8 11l4-4 4 4',
    detail: 'Lorsqu’il intercepte une attaque avec Contre-garde, le Porteur se place sur le rang qu’occupait l’allié protégé avant l’attaque.' },
  { id: 'talent-designation', name: 'Garde désignée', tone: 'mint', register: 'rupture', hint: 'Protéger l’allié choisi',
    path: 'M12 3 19 6v5c0 5-7 9-7 9s-7-4-7-9V6l7-3ZM12 8v7m-3-3.5h6',
    detail: 'Choisis un autre allié vivant en lançant Contre-garde. Seules les attaques contre lui peuvent être interceptées. Le Porteur subit 5 % de dégâts en moins sur le coup intercepté et sa riposte inflige 5 % de dégâts en plus.' },
  { id: 'talent-repli', name: 'Repli couvert', tone: 'violet', register: 'deni', hint: 'Faire reculer l’allié',
    path: 'M6 5l6 5 6-5M6 10l6 5 6-5M6 15l6 5 6-5',
    detail: 'Après le coup intercepté par Contre-garde, l’allié protégé recule d’un rang sans dépenser son action. S’il est déjà au rang Arrière, il y reste.' },
] as const;

const secondRow = [
  { id: 'talent-elan', name: 'Déplacement défensif', tone: 'amber', hint: '+10 % vitesse · −5 % dégâts subis',
    prerequisite: 'talent-interposition', path: 'm2 14 6-7m0 7 6-7m-1 0h8v8m0-8-9 10',
    detail: 'Quand le Porteur change de rang, avec ou sans Contre-garde, il gagne 10 % de sa vitesse de base et subit 5 % de dégâts en moins jusqu’à la fin de son prochain tour. Un nouveau changement de rang renouvelle la durée sans cumuler les bonus.' },
  { id: 'talent-riposte-differee', name: 'Riposte différée', tone: 'mint', hint: 'Riposte à 50 % dès le prochain tour',
    prerequisite: 'talent-designation', path: 'M5 10a7 7 0 1 1 1 7M5 5v5h5m2-3v5l3 2',
    detail: 'Dès la prochaine action après l’interception, et jusqu’à la fin du round suivant, la première perte de PV ou absorption de dégâts par la garde de cet allié déclenche une riposte à 50 % des dégâts normaux. Les dégâts directs et périodiques d’un ennemi vivant comptent, même si la garde absorbe tout. Une esquive ou une immunité qui annule tous les dégâts ne déclenche rien. Le Porteur ne riposte pas s’il est étourdi, réduit au silence ou immobilisé.' },
  { id: 'talent-protection-arriere', name: 'Protection arrière', tone: 'violet', hint: '−10 % dégâts subis derrière le Porteur',
    prerequisite: 'talent-repli', path: 'M12 3l7 3v5c0 5-7 9-7 9s-7-4-7-9V6l7-3Zm-3 8h6m-5 3h4',
    detail: 'Tant que le Porteur est vivant, tous les alliés vivants placés sur un rang strictement derrière lui subissent 10 % de dégâts en moins. Les alliés sur son rang ou devant lui ne sont pas protégés.' },
] as const;
const thirdRow = [
  { id: 'talent-bond', name: 'Bond', tone: 'amber', hint: 'Attaque hors de portée à 75 %',
    prerequisite: 'talent-elan', path: 'M3 19C7 8 12 4 20 9m-5-3 5 3-3 5M3 19h6',
    detail: 'Lorsqu’il est au Milieu ou à l’Arrière, le Porteur peut utiliser son attaque de base de mêlée contre un ennemi hors de sa portée normale. Il bondit jusqu’à lui, lui inflige 75 % des dégâts normaux, puis reprend son rang. Après le bond, Exposé augmente de 10 % les dégâts physiques directs et périodiques qu’il subit jusqu’à la fin de son prochain tour.' },
  { id: 'talent-double-riposte', name: 'Double riposte', tone: 'mint', hint: 'Un coup de plus à 25 %',
    prerequisite: 'talent-riposte-differee', path: 'M4 13l7-7m-2 0h2v3M10 19l9-9m-3 0h3v3',
    detail: 'Après une riposte de Contre-garde, immédiate ou différée, le Porteur frappe une deuxième fois le même ennemi. Ce coup inflige 25 % des dégâts d’une riposte normale. Il ne se déclenche pas si l’ennemi est déjà K.O. et ne peut pas produire une autre riposte.' },
  { id: 'talent-partage', name: 'Partage des dégâts', tone: 'violet', hint: '75 % allié · 15 % Porteur · 10 % annulés',
    prerequisite: 'talent-protection-arriere', path: 'M12 3v6m0 0-7 6m7-6 7 6M5 15v5m14-5v5M3 18l2 2 2-2m10 0 2 2 2-2',
    detail: 'Lorsqu’un allié sous Protection arrière subit des dégâts physiques directs, il en reçoit 75 %, le Porteur en reçoit 15 % et les 10 % restants sont annulés. Cette répartition remplace la réduction habituelle de Protection arrière pour ce coup. Les autres dégâts conservent la réduction de 10 %.' },
] as const;
const fourthRow = [
  { id: 'talent-hyper-attentif', name: 'Hyper attentif', tone: 'amber', hint: '+10 points d’évasion après Bond',
    prerequisite: 'talent-bond', path: 'M2 12s4-6 10-6 10 6 10 6-4 6-10 6S2 12 2 12Zm7 0a3 3 0 1 0 6 0 3 3 0 0 0-6 0Z',
    detail: 'Après Bond, le Porteur gagne 10 points d’évasion jusqu’à la fin de sa prochaine activation. Ce bonus dure aussi longtemps qu’Exposé, sans annuler ses 10 % de dégâts physiques subis en plus.' },
  { id: 'talent-garde-collective', name: 'Garde collective', tone: 'mint', hint: 'Protection arrière pour tout le groupe',
    prerequisite: 'talent-double-riposte', path: 'M12 3 17 6v5c0 3-5 5-5 5s-5-2-5-5V6l5-3ZM2 9v5c0 2 2 4 5 5m15-10v5c0 2-2 4-5 5m-8-8 2 2 4-4',
    detail: 'Quand Riposte différée se déclenche, tous les membres vivants du groupe, Porteur compris, bénéficient de Protection arrière quel que soit leur rang. Chaque bénéficiaire subit 10 % de dégâts en moins pendant ses deux prochaines activations. La réduction ne se cumule pas avec celle de Protection arrière liée au rang.' },
  { id: 'talent-garde-solidaire', name: 'Garde solidaire', tone: 'violet', hint: '−25 % de dégâts au Porteur',
    prerequisite: 'talent-partage', path: 'M12 3 20 7v5c0 4-8 9-8 9s-8-5-8-9V7l8-4ZM8 10h8m-4-4v12m-5-3 5 3 5-3',
    detail: 'Si le Porteur reçoit des dégâts alors qu’au moins deux autres alliés sont sous Protection arrière, il subit 25 % de dégâts en moins sur les coups suivants, pendant ses deux prochaines activations. Les dégâts absorbés par sa garde peuvent déclencher ce bonus. Le coup qui le déclenche n’est pas réduit par ce bonus. Un nouveau déclenchement renouvelle la durée sans cumuler la réduction.' },
] as const;
const fifthRow = [
  { id: 'talent-bond-rang', name: 'Bond de rang', tone: 'amber', hint: 'Technique de zone · Tous les rangs',
    prerequisite: 'talent-hyper-attentif', path: 'M2 17c5-9 10-10 18-11m-5-3 5 3-3 5M6 17h15m-4-3v6',
    detail: porteurAdvancedSkillDetails[rankWideBondSkillKey] },
  { id: 'talent-rafale', name: 'Rafale', tone: 'mint', hint: 'Trois frappes · Déchaîné',
    prerequisite: 'talent-garde-collective', path: 'M3 9l8-5M4 15 18 5M8 20 21 9m-4 0h4v4',
    detail: porteurAdvancedSkillDetails[rafaleSkillKey] },
  { id: 'talent-dernier-rempart', name: 'Dernier rempart', tone: 'violet', hint: 'PV et défenses · Réduction des dégâts',
    prerequisite: 'talent-garde-solidaire', path: 'M4 10V4h4v3h3V4h3v3h3V4h3v6l-2 2v8H6v-8Zm5 10v-4h6v4',
    detail: porteurAdvancedSkillDetails[lastBastionSkillKey] },
] as const;
const capstone = {
  id: 'talent-frenesie', name: 'Frénésie',
  hint: 'Contre-garde annule le coup · Riposte immédiate doublée',
  path: 'M12 2c1 5 6 7 6 12 0 4-2 7-6 7s-7-2-7-6c0-3 2-5 4-7 0 3 1 4 2 4 3-2 3-6 1-10Z',
  detail: porteurAdvancedSkillDetails[frenzySkillKey],
} as const;
const innateDetail = 'Dépense une action pour intercepter, jusqu’au prochain tour du Porteur, le premier coup physique direct et monocible qui touche un autre allié. Le Balayage du mannequin fait exception : un seul allié est protégé, le reste du rang reste touché. Le Porteur encaisse à sa place et riposte si le coup est au corps à corps et qu’il reste debout.';
const rows = [firstRow, secondRow, thirdRow, fourthRow, fifthRow] as const;
type Talent = (typeof rows)[number][number];
const detailNamespace = useId();
type DetailId = Talent['id'] | typeof capstone.id | 'root';
const openDetail = ref<DetailId | null>(null);
const frenzyPresets = {
  'talent-bond-rang': 'talent-frenesie-bond',
  'talent-rafale': 'talent-frenesie-rafale',
  'talent-dernier-rempart': 'talent-frenesie-rempart',
} as const satisfies Record<(typeof fifthRow)[number]['id'], TalentPreset>;
const completedBranch = computed(() => fifthRow.find(talent =>
  model.value === talent.id || model.value === frenzyPresets[talent.id]));
const capstoneTrial = computed(() =>
  !!completedBranch.value && model.value === frenzyPresets[completedBranch.value.id]);
const selected = computed(() => completedBranch.value ?? rows.flat().find(talent => talent.id === model.value));
const title = computed(() => capstoneTrial.value && completedBranch.value
  ? `${completedBranch.value.name} + Frénésie`
  : selected.value?.name ?? 'Contre-garde seule');
defineExpose({ title });

function toggleFrenzy() {
  const branch = completedBranch.value;
  if (branch) choose(capstoneTrial.value ? branch.id : frenzyPresets[branch.id]);
}

const included = computed(() => {
  const ids = new Set<Talent['id']>();
  for (let talent: Talent | undefined = selected.value; talent && !ids.has(talent.id);) {
    ids.add(talent.id);
    const prerequisite: Talent['id'] | undefined = 'prerequisite' in talent ? talent.prerequisite : undefined;
    talent = prerequisite ? rows.flat().find(branch => branch.id === prerequisite) : undefined;
  }
  return ids;
});

function isIncluded(talent: Talent) {
  return included.value.has(talent.id);
}

function choose(preset: TalentPreset | null) {
  model.value = preset;
}

function detailId(id: DetailId) {
  return `${detailNamespace}-${id}`;
}

async function toggleDetail(id: DetailId) {
  openDetail.value = openDetail.value === id ? null : id;
  if (openDetail.value === id) {
    await nextTick();
    document.getElementById(detailId(id))?.scrollIntoView?.({ block: 'nearest' });
  }
}
</script>

<template>
  <div class="talent-atlas">
    <div class="atlas-map" aria-label="Arbre de talents de Contre-garde">
      <div class="map-folio" aria-hidden="true">FIG. 01 <span>✦</span> CONTRE-GARDE</div>
      <svg class="map-orbit" viewBox="0 0 360 200" aria-hidden="true">
        <circle v-for="radius in [39, 67, 94, 122]" :key="radius" cx="180" cy="67" :r="radius" />
        <path d="M22 67h316M180 0v180" />
        <path d="M180 0v12m-6-6h12M34 61v12m-6-6h12M326 61v12m-6-6h12M180 182v12m-6-6h12" />
      </svg>
      <div class="root-node">
        <button type="button" class="node-help root-help" aria-label="Description de Contre-garde"
          :aria-controls="detailId('root')" :aria-expanded="openDetail === 'root'" data-talent-help="root"
          @click="toggleDetail('root')">?</button>
        <div class="root-seal" aria-hidden="true">
          <svg viewBox="0 0 48 48" fill="none">
            <path d="M24 4 43 24 24 44 5 24 24 4Z" opacity=".48" />
            <path d="M24 11 34 15v9c0 5-10 12-10 12S14 29 14 24v-9l10-4Z" />
            <path d="m18.5 24 4 4 7.5-9" />
          </svg>
        </div>
        <span class="root-title">Contre-garde</span>
        <span class="root-kind">Protection réactive · Sort inné</span>
        <p v-show="openDetail === 'root'" :id="detailId('root')" class="node-detail root-detail">{{ innateDetail }} Ce talent inné est gratuit et n’ajoute pas de bonus de caractéristiques.</p>
      </div>
      <div v-for="(row, index) in rows" :key="index" class="constellation" :class="{ 'constellation-next': index > 0 }"
        role="group" :aria-label="`Talents de la ligne ${index + 1}`">
        <svg v-if="index === 0" class="branch-links" viewBox="0 0 600 57" preserveAspectRatio="none" aria-hidden="true">
          <path :class="{ lit: isIncluded(firstRow[0]) }" class="tone-amber" d="M300 0v9q0 12-18 12H118q-18 0-18 16v20" />
          <path :class="{ lit: isIncluded(firstRow[1]) }" class="tone-mint" d="M300 0v57" />
          <path :class="{ lit: isIncluded(firstRow[2]) }" class="tone-violet" d="M300 0v9q0 12 18 12h164q18 0 18 16v20" />
        </svg>
        <div v-for="talent in row" :key="talent.id" class="branch-card" :class="[`tone-${talent.tone}`, { included: isIncluded(talent) }]">
          <button type="button" class="branch-node" :data-talent-node="talent.id" :disabled="disabled"
            :aria-pressed="Boolean(isIncluded(talent))" @click="choose(talent.id)">
            <span class="branch-icon" aria-hidden="true"><svg viewBox="0 0 24 24"><path :d="talent.path" /></svg></span>
            <strong>{{ talent.name }}</strong>
            <EmotionalTypeBadge v-if="'register' in talent" class="talent-branch-register" :type="talent.register" />
            <span class="branch-hint">{{ talent.hint }}</span>
          </button>
          <button type="button" class="node-help" :aria-label="`Description : ${talent.name}`"
            :aria-controls="detailId(talent.id)" :aria-expanded="openDetail === talent.id" :data-talent-help="talent.id"
            @click="toggleDetail(talent.id)">?</button>
          <p v-show="openDetail === talent.id" :id="detailId(talent.id)" class="node-detail">{{ talent.detail }} Ce point de talent ajoute +10 % aux caractéristiques de base.</p>
        </div>
      </div>
      <div class="capstone" role="group" aria-label="Talent final commun">
        <svg class="branch-links capstone-links" viewBox="0 0 600 57" preserveAspectRatio="none" aria-hidden="true">
          <path :class="{ lit: capstoneTrial && completedBranch?.tone === 'amber' }" class="tone-amber" d="M100 0v9q0 12 18 12h164q18 0 18 16v20" />
          <path :class="{ lit: capstoneTrial && completedBranch?.tone === 'mint' }" class="tone-mint" d="M300 0v57" />
          <path :class="{ lit: capstoneTrial && completedBranch?.tone === 'violet' }" class="tone-violet" d="M500 0v9q0 12-18 12H318q-18 0-18 16v20" />
        </svg>
        <div class="branch-card capstone-card tone-scarlet" :class="{ included: capstoneTrial }">
          <button type="button" class="branch-node" :data-talent-node="capstone.id" :disabled="disabled || !completedBranch"
            :aria-pressed="capstoneTrial" @click="toggleFrenzy">
            <span class="branch-icon" aria-hidden="true"><svg viewBox="0 0 24 24"><path :d="capstone.path" /></svg></span>
            <strong>{{ capstone.name }}</strong>
            <span class="branch-hint">{{ completedBranch ? capstone.hint : "Requiert les cinq talents d’une branche" }}</span>
          </button>
          <button type="button" class="node-help" :aria-label="'Description : ' + capstone.name"
            :aria-controls="detailId(capstone.id)" :aria-expanded="openDetail === capstone.id" :data-talent-help="capstone.id"
            @click="toggleDetail(capstone.id)">?</button>
          <p v-show="openDetail === capstone.id" :id="detailId(capstone.id)" class="node-detail">{{ capstone.detail }} Ce point de talent ajoute +10 % aux caractéristiques de base.</p>
        </div>
      </div>
    </div>

    <div class="atlas-reading">
      <div aria-live="polite">
        <span class="reading-kicker">Configuration d’essai</span>
        <h2>{{ title }}</h2>
        <p v-if="capstoneTrial">Cet essai active Contre-garde, les cinq talents de la branche choisie et Frénésie.</p>
        <p v-else-if="selected && 'prerequisite' in selected">Inclut les talents précédents de cette branche.</p>
      </div>
      <div class="atlas-presets" role="group" aria-label="Configurations rapides">
        <button type="button" :disabled="disabled" :aria-pressed="model === null"
          data-talent-preset="none" @click="choose(null)">Contre-garde seule</button>
      </div>
    </div>
  </div>
</template>

<style scoped>
.talent-atlas { min-width: 0; }
.atlas-map { --atlas-gold: #f2cf92; isolation: isolate; position: relative; overflow: hidden;
  padding: 18px clamp(14px, 2.5vw, 26px) 20px; border: 1px solid #867549; border-radius: 12px;
  color: #fff3d4; color-scheme: dark;
  background: radial-gradient(ellipse at 50% 2%, #324e3c, transparent 70%),
    radial-gradient(ellipse at 5% 90%, #302d37 1%, transparent 58%), #142925;
  box-shadow: inset 0 0 0 4px #f4d39614, 0 8px 18px #3a291d30;
}
.map-folio { color: #f0d7a6; font: 700 .59rem/1.3 system-ui; letter-spacing: .16em; }
.map-folio span { margin-inline: 5px; }
.map-orbit { position: absolute; z-index: -1; width: min(390px, 72%); left: 50%; top: -50px;
  transform: translateX(-50%); fill: none; stroke: #f4dca3; stroke-width: .5; opacity: .31; pointer-events: none; }
.root-node { display: grid; justify-items: center; gap: 1px; }
.root-seal { display: grid; place-items: center; width: 65px; height: 65px; border-radius: 50%;
  border: 1px solid #d5b77b; background: radial-gradient(circle, #4a5942, #223b31); color: var(--atlas-gold);
  box-shadow: 0 0 0 5px #f4d99313, 0 0 28px #d5ba633b; margin-block: 0 8px; }
.root-seal svg { width: 44px; height: 44px; stroke: currentColor; stroke-width: 1.65; stroke-linejoin: round; }
.root-title { font: 600 clamp(1.42rem, 3vw, 1.84rem)/1.07 var(--font-display, Georgia, serif); }
.root-kind { font: 600 .77rem/1.4 system-ui; color: #e8d7b6; }
.constellation { position: relative; display: grid; grid-template-columns: repeat(3,minmax(0,1fr)); padding-top: 37px; }
.branch-links { position: absolute; inset: 0 0 auto; width: 100%; height: 38px; pointer-events: none; }
.branch-links path { fill: none; stroke: var(--branch); stroke-width: 1.25; opacity: .45; vector-effect: non-scaling-stroke; }
.branch-links path.lit { opacity: 1; stroke-width: 2; }
.tone-amber { --branch: #f1c57e; }
.tone-mint { --branch: #a7e5cd; }
.tone-violet { --branch: #e0c3f5; }
.tone-scarlet { --branch: #ffb99f; }
.capstone { position: relative; display: grid; justify-items: center; padding-top: 37px; }
.capstone-card { inline-size: min(390px, calc(100% - 14px)); }
.capstone-card .branch-node { padding-inline: 25px; }
.constellation-next { padding-top: 21px; align-items: start; }
.constellation-next .branch-card { min-block-size: 104px; }
.branch-card { min-width: 0; position: relative; display: flex; flex-direction: column; border-radius: 8px;
  margin-inline: clamp(4px, 1vw, 10px); background: #10251fe8;
  border: 1px solid color-mix(in srgb,var(--branch),transparent 58%);
  transition: background .16s ease, box-shadow .16s ease; }
.branch-card::before { content: ''; pointer-events: none; position: absolute; width: 6px; height: 6px; border-radius: 50%;
  background: var(--branch); top: -4px; left: calc(50% - 3px); }
.constellation-next .branch-card::after { content: ''; pointer-events: none; position: absolute; width: 1px; height: 18px;
  background: var(--branch); opacity: .46; bottom: calc(100% + 3px); left: calc(50% - .5px); }
.constellation-next .branch-card.included::after { opacity: 1; width: 2px; left: calc(50% - 1px); }
.branch-card.included { border-color: var(--branch); background: color-mix(in srgb, var(--branch) 18%, #122a23);
  box-shadow: inset 0 0 0 1px var(--branch), 0 0 14px color-mix(in srgb, var(--branch), transparent 78%); }
.branch-card:hover:not(:has(.branch-node:disabled)) { background: color-mix(in srgb,var(--branch) 18%,#132821); }
.branch-node { display: grid; justify-items: center; align-content: start; gap: 3px; width: 100%; padding: 6px 6px 9px;
  background: transparent; color: #fff3d4; font: inherit; text-align: center; border: 0; border-radius: 7px; cursor: pointer; }
.branch-node:focus-visible, .node-help:focus-visible { outline: 2px solid #fff4bc; outline-offset: 3px; }
.branch-node:disabled, .atlas-presets button:disabled { cursor: default; opacity: .7; }
.node-help { position: absolute; top: 5px; inset-inline-end: 5px; border-radius: 50%; width: 27px; height: 27px;
  background: #182b25; border: 1px solid currentColor; color: var(--branch, var(--atlas-gold));
  font: 700 .88rem/1 system-ui; display: grid; place-items: center; padding: 0; cursor: pointer; }
.node-help:hover, .node-help[aria-expanded=true] { color: #192c25; background: var(--branch, var(--atlas-gold)); }
.root-node { position: relative; }
.root-help { inset-inline-end: 0; }
.node-detail { border-top: 1px solid color-mix(in srgb,var(--branch, var(--atlas-gold)),transparent 62%);
  margin: 0 10px; padding: 8px 0 10px; max-width: 66ch; color: #f7e9ca; font: .82rem/1.45 system-ui; }
.root-detail { text-align: center; margin-top: 8px; padding-bottom: 4px; }
.branch-icon { display: grid; place-items: center; width: 35px; height: 35px; color: var(--branch); }
.branch-icon svg { width: 28px; height: 28px; fill: none; stroke: currentColor; stroke-width: 1.6;
  stroke-linecap: round; stroke-linejoin: round; }
.branch-node strong { font: 600 clamp(.93rem, 1.75vw, 1.22rem)/1.13 var(--font-display,Georgia,serif); }
.branch-hint { color: #e5d8bb; font: .72rem/1.24 system-ui; }
.atlas-reading { display: grid; grid-template-columns: minmax(0,1fr) max-content; align-items: center;
  gap: 10px 24px; padding: 15px 0 11px; border-bottom: 1px solid var(--line-soft); }
.reading-kicker { color: var(--gold); font: 750 .63rem/1.3 system-ui; letter-spacing: .14em; text-transform: uppercase; }
.atlas-reading h2 { font: 600 1.28rem/1.07 var(--font-display,Georgia,serif); margin: .25rem 0 .4rem; }
.atlas-reading p { margin: 0; max-width: 60ch; color: var(--ink-3); font-size: .83rem; }
.atlas-presets { display: grid; gap: 5px; }
.atlas-presets button { cursor: pointer; font: 650 .77rem system-ui; color: var(--ink);
  padding: 7px 10px; border: 1px solid var(--line); border-radius: 5px; background: #f8ebcc; }
.atlas-presets button[aria-pressed=true] { background: #283f31; color: #fff2ce; border-color: #283f31; }
.atlas-presets button:focus-visible { outline: 2px solid #263e30; outline-offset: 2px; }
@media (max-width: 650px) {
  .atlas-reading { grid-template-columns: 1fr; }
  .atlas-presets { display: flex; flex-wrap: wrap; }
  .branch-icon { margin-top: 13px; }
  .node-help { width: 25px; height: 25px; }
  .branch-node strong, .branch-hint, .node-detail { overflow-wrap: anywhere; }
}
@media (prefers-reduced-motion: reduce) { .branch-card { transition: none; } }
</style>
