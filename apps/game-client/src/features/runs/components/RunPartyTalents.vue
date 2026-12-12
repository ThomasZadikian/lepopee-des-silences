<script setup lang="ts">
import { computed, ref, useId } from 'vue';

import { useRunStore } from '../stores/runStore';
import type { RunTalentNodeDto } from '../types/runTypes';

const runStore = useRunStore();
const members = computed(() => runStore.currentRun?.party?.members ?? []);
const requestedMember = ref<string | null>(null);
const member = computed(() =>
  members.value.find(candidate => candidate.id === requestedMember.value)
    ?? members.value.find(candidate => candidate.talentTree)
    ?? members.value[0],
);
const tree = computed(() => member.value?.talentTree);
const drafts = ref<Record<string, string[]>>({});
const saved = computed(() => member.value?.talentKeys ?? []);
const selection = computed(() => member.value ? drafts.value[member.value.id] ?? saved.value : []);
const selected = computed(() => new Set(selection.value));
const equipped = computed(() => new Set(saved.value));
const dirty = computed(() => selected.value.size !== equipped.value.size
  || selection.value.some(key => !equipped.value.has(key)));
const ended = computed(() => runStore.gameplayPhase !== 'Map' || runStore.currentRun?.status !== 'Active');
const disabled = computed(() => runStore.isLoading || ended.value);

const capstoneReady = computed(() => tree.value?.branches.some(branch =>
  branch.talents.length > 0 && branch.talents.every(talent => selected.value.has(talent.key))) ?? false);
const heroicPath = computed(() => tree.value?.heroic
  ? [tree.value.heroic, ...(tree.value.heroicContinuation ?? [])] : []);
const openDetail = ref<string | null>(null);
const namespace = useId();
const alert = ref<string | null>(null);
const notice = ref<string | null>(null);

function selectMember(id: string) {
  requestedMember.value = id;
  openDetail.value = null;
  alert.value = null;
  notice.value = null;
}

function setSelection(keys: string[]) {
  if (!member.value || disabled.value) return;
  const savedSet = equipped.value;
  if (keys.length === savedSet.size && keys.every(key => savedSet.has(key))) {
    delete drafts.value[member.value.id];
  } else {
    drafts.value[member.value.id] = keys;
  }
  alert.value = null;
  notice.value = null;
}

function toggleTalent(talent: RunTalentNodeDto, row: number, branch: number) {
  const branchTalents = tree.value?.branches[branch]?.talents;
  if (!branchTalents) return;
  setSelection(branchTalents.slice(0, selected.value.has(talent.key) ? row : row + 1).map(node => node.key));
}

function toggleCapstone() {
  const capstone = tree.value?.capstone;
  if (!capstone || !capstoneReady.value) return;
  setSelection(selected.value.has(capstone.key)
    ? selection.value.filter(key => key !== capstone.key && !heroicPath.value.some(node => node.key === key))
    : [...selection.value, capstone.key]);
}

function heroicReady(rank: number) {
  const capstone = tree.value?.capstone;
  return !!capstone && selected.value.has(capstone.key) && (rank === 0 || selected.value.has(heroicPath.value[rank - 1]!.key));
}
function toggleHeroic(node: RunTalentNodeDto, rank: number) {
  if (!heroicReady(rank)) return;
  const regular = selection.value.filter(key => !heroicPath.value.some(talent => talent.key === key));
  setSelection([...regular, ...heroicPath.value.slice(0, selected.value.has(node.key) ? rank : rank + 1).map(talent => talent.key)]);
}

function restore() {
  if (!member.value || disabled.value) return;
  delete drafts.value[member.value.id];
  alert.value = null;
  notice.value = null;
}

function detailId(key: string) { return `${namespace}-talent-${key}`; }
function toggleDetail(key: string) { openDetail.value = openDetail.value === key ? null : key; }

async function save() {
  if (disabled.value || !dirty.value || !member.value) return;
  const { id } = member.value;
  alert.value = null;
  notice.value = null;
  if (await runStore.applyPartyTalents(id, [...selection.value])) {
    delete drafts.value[id];
    notice.value = 'Talents mis à jour pour cette traversée.';
  } else {
    alert.value = runStore.error ?? 'Les talents ne peuvent pas être modifiés maintenant.';
  }
}
</script>

<template>
  <div class="run-talents">
    <p class="carnet-subtitle">Choisis un membre, puis une seule branche. La sélection est propre à cette traversée.</p>
    <div v-if="members.length" class="talent-members" role="group" aria-label="Membres de l’équipe">
      <button v-for="candidate in members" :key="candidate.id" class="es-btn" type="button"
        :data-talent-member="candidate.id" :aria-pressed="candidate.id === member?.id"
        :disabled="runStore.isLoading" @click="selectMember(candidate.id)">
        {{ candidate.displayName }}
        <span v-if="drafts[candidate.id]" class="draft-marker" aria-label="Sélection non appliquée">•</span>
      </button>
    </div>

    <p v-if="!tree" class="talent-empty">{{ member
      ? 'Aucun arbre de talents n’est disponible pour ce personnage.'
      : 'Aucun membre n’est disponible dans cette traversée.' }}</p>

    <template v-else>
      <p class="talent-guidance">Choisir un rang équipe aussi les rangs précédents. Retirer un talent retire ceux qui en dépendent.</p>
      <form class="talent-loadout" :aria-label="`Talents de ${member?.displayName}`" @submit.prevent="save">
        <div class="talent-atlas">
          <div class="atlas-card atlas-innate" data-talent-innate>
            <span class="atlas-kicker">Sort inné · Toujours actif</span>
            <strong>{{ tree.innate.name }}</strong>
            <button type="button" class="atlas-help" :aria-label="`Description : ${tree.innate.name}`"
              :data-run-talent-help="tree.innate.key" :aria-controls="detailId(tree.innate.key)"
              :aria-expanded="openDetail === tree.innate.key" @click="toggleDetail(tree.innate.key)">?</button>
            <p v-show="openDetail === tree.innate.key" :id="detailId(tree.innate.key)" class="atlas-description">
              {{ tree.innate.description }}
            </p>
          </div>

          <div class="atlas-branches" :style="{ '--branch-count': tree.branches.length }">
            <section v-for="(branch, branchIndex) in tree.branches" :key="branch.name" class="atlas-branch"
              :class="`atlas-branch--${branchIndex}`" :aria-label="branch.name">
              <h3>{{ branch.name }}</h3>
              <ol>
                <li v-for="(talent, row) in branch.talents" :key="talent.key"
                  class="atlas-card" :class="{ 'atlas-card--selected': selected.has(talent.key) }">
                  <button type="button" class="atlas-select" :data-run-talent="talent.key" :disabled="disabled"
                    :aria-pressed="selected.has(talent.key)" @click="toggleTalent(talent, row, branchIndex)">
                    <span class="atlas-kicker">Rang {{ row + 1 }}
                      <template v-if="selected.has(talent.key)"> · {{ equipped.has(talent.key) ? 'Équipé' : 'Sélectionné' }}</template>
                      <template v-else-if="equipped.has(talent.key)"> · À retirer</template>
                    </span>
                    <strong>{{ talent.name }}</strong>
                  </button>
                  <button type="button" class="atlas-help" :aria-label="`Description : ${talent.name}`"
                    :data-run-talent-help="talent.key" :aria-controls="detailId(talent.key)"
                    :aria-expanded="openDetail === talent.key" @click="toggleDetail(talent.key)">?</button>
                  <p v-show="openDetail === talent.key" :id="detailId(talent.key)" class="atlas-description">
                    {{ talent.description }} Une fois équipé : +10 % aux caractéristiques de base, en combat comme en exploration.
                  </p>
                </li>
              </ol>
            </section>
          </div>

          <div v-if="tree.capstone" class="atlas-card atlas-final" :class="{ 'atlas-card--selected': selected.has(tree.capstone.key) }">
            <button type="button" class="atlas-select" :data-run-talent="tree.capstone.key"
              :disabled="disabled || !capstoneReady" :aria-pressed="selected.has(tree.capstone.key)"
              @click="toggleCapstone">
              <span class="atlas-kicker">Talent final
                <template v-if="selected.has(tree.capstone.key)"> · {{ equipped.has(tree.capstone.key) ? 'Équipé' : 'Sélectionné' }}</template>
                <template v-else-if="equipped.has(tree.capstone.key)"> · À retirer</template>
              </span>
              <strong>{{ tree.capstone.name }}</strong>
              <span v-if="!capstoneReady" class="atlas-required">Requiert une branche complète.</span>
            </button>
            <button type="button" class="atlas-help" :aria-label="`Description : ${tree.capstone.name}`"
              :data-run-talent-help="tree.capstone.key" :aria-controls="detailId(tree.capstone.key)"
              :aria-expanded="openDetail === tree.capstone.key" @click="toggleDetail(tree.capstone.key)">?</button>
            <p v-show="openDetail === tree.capstone.key" :id="detailId(tree.capstone.key)" class="atlas-description">
              {{ tree.capstone.description }} Une fois équipé : +10 % aux caractéristiques de base, en combat comme en exploration.
            </p>
          </div>
          <div v-for="(node, rank) in heroicPath" :key="node.key" class="atlas-card atlas-final atlas-heroic"
            :class="{ 'atlas-card--selected': selected.has(node.key) }">
            <button type="button" class="atlas-select" :data-run-talent="node.key"
              :disabled="disabled || !heroicReady(rank)" :aria-pressed="selected.has(node.key)" @click="toggleHeroic(node, rank)">
              <span class="atlas-kicker">Héroïque · Niveau {{ 8 + rank }}</span>
              <strong>{{ node.name }}</strong>
              <span v-if="!heroicReady(rank)" class="atlas-required">Requiert {{ rank === 0 ? tree.capstone?.name : heroicPath[rank - 1]?.name }}.</span>
            </button>
            <button type="button" class="atlas-help" :aria-label="`Description : ${node.name}`"
              :data-run-talent-help="node.key" :aria-controls="detailId(node.key)"
              :aria-expanded="openDetail === node.key" @click="toggleDetail(node.key)">?</button>
            <p v-show="openDetail === node.key" :id="detailId(node.key)" class="atlas-description">
              {{ node.description }} Une fois équipé : +10 % aux caractéristiques de base, en combat comme en exploration.
            </p>
          </div>
        </div>

        <div class="talent-actions" :class="{ 'talent-actions--pending': dirty }">
          <p v-if="ended">La modification des talents est réservée à l’exploration.</p>
          <div class="talent-buttons">
            <button class="es-btn es-btn--mint" type="submit" data-talent-save :disabled="disabled || !dirty">
              {{ runStore.isLoading ? 'Enregistrement…' : 'Appliquer les talents' }}
            </button>
            <button class="es-btn" type="button" data-talent-clear :disabled="disabled || selected.size === 0" @click="setSelection([])">
              Retirer tous les talents
            </button>
            <button v-if="dirty" class="es-btn" type="button" :disabled="disabled" @click="restore">Annuler les modifications</button>
          </div>
          <p v-if="alert" role="alert" data-talent-alert>{{ alert }}</p>
          <p v-else-if="notice" role="status">{{ notice }}</p>
          <p v-else-if="dirty" role="status">La sélection n’est pas encore appliquée.</p>
        </div>
      </form>
    </template>
  </div>
</template>

<style scoped>
.run-talents { min-width: 0; }
.atlas-card.atlas-heroic { --branch: #fbbf83; box-shadow: inset 0 0 1.2rem #f7a44424; }
.talent-members, .talent-buttons { display: flex; flex-wrap: wrap; gap: .45rem; }
.talent-members [aria-pressed=true] { background: #294235; color: #fff3d4; border-color: #294235; }
.draft-marker { margin-left: .25em; }
.talent-guidance, .talent-empty { color: var(--ink-3); font-size: .88rem; margin-block: .75rem; }
.talent-loadout { position: relative; }
.talent-atlas {
  color: #fff2d6;
  padding: clamp(.55rem, 1.6vw, 1.25rem);
  border: 1px solid #816e4a;
  border-radius: 12px;
  background: radial-gradient(ellipse at 50% 0, #354b37, transparent 70%), #142925;
  box-shadow: inset 0 0 0 3px #f4d39614;
}
.atlas-card {
  --branch: #f0c98a;
  position: relative;
  min-width: 0;
  background: #132821;
  border: 1px solid color-mix(in srgb, var(--branch), transparent 60%);
  border-radius: 8px;
}
.atlas-card--selected {
  border-color: var(--branch);
  background: color-mix(in srgb, var(--branch) 16%, #132821);
  box-shadow: 0 0 10px color-mix(in srgb, var(--branch), transparent 80%);
}
.atlas-innate, .atlas-final { width: min(390px, 100%); margin-inline: auto; }
.atlas-innate { display: grid; padding: .6rem 2.45rem .6rem .8rem; }
.atlas-final { --branch: #ffc2a3; }
.atlas-kicker { color: var(--branch); font: 650 .67rem/1.35 system-ui; }
.atlas-branches {
  display: grid;
  grid-template-columns: repeat(var(--branch-count, 3), minmax(0, 1fr));
  gap: clamp(.36rem, 1.1vw, .8rem);
  margin-block: .9rem;
}
.atlas-branch { min-width: 0; }
.atlas-branch .atlas-card { --branch: #f0c98a; }
.atlas-branch--1 .atlas-card { --branch: #a7e5cd; }
.atlas-branch--2 .atlas-card { --branch: #e0c3f5; }
.atlas-branch h3 { margin: 0 0 .45rem; color: #f5e1b5; font: 600 1rem/1.15 var(--font-display, Georgia, serif); }
.atlas-branch ol { margin: 0; padding: 0; list-style: none; display: grid; gap: .42rem; }
.atlas-select {
  display: grid;
  justify-items: start;
  align-content: center;
  gap: .22em;
  width: 100%;
  min-height: 2.85rem;
  padding: .38rem 2rem .38rem .6rem;
  text-align: left;
  background: transparent;
  color: inherit;
  border: 0;
  border-radius: inherit;
  cursor: pointer;
}
.atlas-card strong { font: 650 clamp(.87rem, 1.35vw, 1.12rem)/1.12 var(--font-display, Georgia, serif); overflow-wrap: anywhere; }
.atlas-select:hover:not(:disabled) { background: #fae1aa13; }
.atlas-select:disabled { cursor: default; opacity: .76; }
.atlas-select:focus-visible, .atlas-help:focus-visible { outline: 2px solid #fff4bc; outline-offset: 2px; }
.atlas-help {
  position: absolute;
  top: .36rem;
  right: .37rem;
  display: grid;
  place-items: center;
  width: 1.48rem;
  height: 1.48rem;
  border: 1px solid currentColor;
  border-radius: 50%;
  color: var(--branch);
  background: #172e26;
  padding: 0;
  font: 700 .85rem/1 system-ui;
  cursor: pointer;
}
.atlas-help[aria-expanded=true], .atlas-help:hover { color: #162921; background: var(--branch); }
.talent-loadout:has(.talent-actions--pending) .atlas-card { scroll-margin-block-end: 5.5rem; }
.atlas-description {
  margin: 0 .55rem;
  border-top: 1px solid #f5dfb354;
  padding: .4rem 0;
  color: #f7eadd;
  font: .81rem/1.4 system-ui;
  overflow-wrap: anywhere;
}
.atlas-innate .atlas-description { margin: .4rem 0 0; }
.atlas-required { color: #f7eadd; font: .74rem/1.3 system-ui; }
.talent-actions {
  background: #efdfb9;
  color: #302d22;
  border: 1px solid #b19665;
  border-radius: 8px;
  margin-top: .75rem;
  padding: .6rem;
}
.talent-actions--pending { position: sticky; bottom: 0; z-index: 1; }
.talent-actions p { margin: .4rem 0 0; font-size: .85rem; }
.talent-actions [role=alert] { color: #812c30; font-weight: 650; }
</style>
