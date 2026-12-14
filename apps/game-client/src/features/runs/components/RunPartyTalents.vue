<script setup lang="ts">
import { computed, ref, useId } from 'vue';
import { heroPortraitForDefinition } from '../../side-battle/heroPortraits';
import { useRunStore } from '../stores/runStore';
import type { RunTalentNodeDto, RunTalentSlotDto } from '../types/runTypes';
import { heroicNodes, slotLock, validDraft } from './talentRings';
import { atlasColumn, atlasFinal, atlasHeight, atlasHeroicOrigin, atlasLanes, atlasOrigin, atlasPositions, atlasWidth } from './talentAtlas';

type Focus = { node: RunTalentNodeDto; type: 'innate' | 'classic' | 'final' | 'heroic'; rank?: number; slot?: RunTalentSlotDto };
const runStore = useRunStore();
const members = computed(() => runStore.currentRun?.party?.members ?? []);
const requestedMember = ref<string | null>(null);
const member = computed(() => members.value.find(candidate => candidate.id === requestedMember.value)
  ?? members.value.find(candidate => candidate.talentTree) ?? members.value[0]);
const tree = computed(() => member.value?.talentTree);
const portrait = computed(() => heroPortraitForDefinition(member.value?.definitionKey)?.face);
const drafts = ref<Record<string, string[]>>({});
const saved = computed(() => member.value?.talentKeys ?? []);
const selection = computed(() => member.value ? drafts.value[member.value.id] ?? saved.value : []);
const selected = computed(() => new Set(selection.value));
const equipped = computed(() => new Set(saved.value));
const dirty = computed(() => selected.value.size !== equipped.value.size
  || selection.value.some(key => !equipped.value.has(key)));
const ended = computed(() => runStore.gameplayPhase !== 'Map' || runStore.currentRun?.status !== 'Active');
const disabled = computed(() => runStore.isLoading || ended.value);
const alert = ref<string | null>(null);
const notice = ref<string | null>(null);
const heroic = ref(false);
const hoveredRing = ref<number | null>(null);
const focus = ref<Focus | null>(null);
const emptyFocus = ref<{ rank: number; lane: string } | null>(null);
const zoom = ref(100);
const scroll = ref<HTMLElement | null>(null);
const atlasId = useId();
const porteurPrototype = computed(() => !heroic.value && tree.value?.innate.key === 'skill.porteur.counter-guard');
const isMajor = (rank: number) => porteurPrototype.value && (rank === 4 || rank === 9);
const porteurColumns = [125, 210, 295, 380, 478, 555, 623, 691, 759, 830];
const column = (rank: number) => porteurPrototype.value ? porteurColumns[rank]! : atlasColumn(rank);
const finalPosition = computed(() => porteurPrototype.value
  ? { x: column(Math.min(9, Math.max(0, rings.value.length - 1))), y: 366 } : atlasFinal);
const synergies: Record<string, string[]> = {
  'porteur.effroi.4': ['porteur.effroi.1'],
  'porteur.effroi.2': ['porteur.effroi.4'],
  'porteur.deni.4': ['porteur.deni.1'],
};
const symbols = ['◇', '✦', '◈', '✧', '✷', '✧'];
const detail = computed<Focus | null>(() => {
  if (emptyFocus.value) return null;
  if (focus.value) return focus.value;
  return tree.value && !heroic.value ? { node: tree.value.innate, type: 'innate' } : null;
});
const currentRing = computed(() => hoveredRing.value ?? emptyFocus.value?.rank ?? detail.value?.rank);
const rings = computed(() => tree.value?.rings ?? []);
const capstone = computed(() => tree.value?.capstone);
const heroicPath = computed(() => tree.value ? heroicNodes(tree.value) : []);
const classicCount = computed(() => rings.value.filter(ring => ring.some(slot => selected.value.has(slot.talent.key))).length);
const centerTalent = computed(() => heroic.value ? capstone.value : tree.value?.innate);
const activeRings = computed(() => heroic.value
  ? heroicPath.value.map((talent): RunTalentSlotDto[] => [{ talent, family: 'Héroïque', requires: [] }])
  : rings.value);
const hasFinal = computed(() => !!capstone.value && selected.value.has(capstone.value.key));

const lanes = computed(() => atlasLanes(rings.value));
const starPositions = computed(() => {
  const positions = atlasPositions(activeRings.value, heroic.value);
  return porteurPrototype.value ? positions.map((row, rank) =>
    row.map((point, lane) => ({ ...point, x: column(rank), y: 72 + lane * 60 }))) : positions;
});
const pointsByKey = computed(() => new Map(starPositions.value.flatMap(row =>
  row.flatMap(point => point.slot ? [[point.slot.talent.key, point] as const] : []))));
const atlasAnchor = computed(() => heroic.value ? atlasHeroicOrigin : atlasOrigin);
const litPoints = computed(() => [atlasAnchor.value, ...starPositions.value.flatMap(row =>
  row.filter(point => point.slot && selected.value.has(point.slot.talent.key))
)]);
const litPath = computed(() => litPoints.value.map(point => `${point.x},${point.y}`).join(' '));
const finalLink = computed(() => {
  if (!porteurPrototype.value || !hasFinal.value) return '';
  const from = litPoints.value.at(-1)!;
  const to = finalPosition.value;
  // Bend around the other nodes at this tier, rather than threading through unselected talents.
  const bend = to.x + (to.x > atlasWidth - 80 ? -43 : 43);
  return `M${from.x} ${from.y} H${bend} V${to.y} H${to.x}`;
});
const prerequisiteLinks = computed(() => {
  const item = detail.value;
  if (!item || item.type !== 'classic') return [];
  const to = pointsByKey.value.get(item.node.key);
  return !to ? [] : (item.slot?.requires ?? []).flatMap(key => {
    const from = pointsByKey.value.get(key);
    return from ? [{ key, from, to }] : [];
  });
});
const synergyLinks = computed(() => {
  const item = detail.value;
  if (!porteurPrototype.value || !item) return [];
  const to = pointsByKey.value.get(item.node.key);
  return to ? (synergies[item.node.key] ?? []).flatMap(key => {
    const from = pointsByKey.value.get(key);
    return from ? [{ key, from, to }] : [];
  }) : [];
});
const laneLines = computed(() => {
  const rowCount = heroic.value ? 1 : lanes.value.length;
  return Array.from({ length: rowCount }, (_, lane) => starPositions.value.map(row => {
    const point = row[lane]!;
    return `${point.x},${point.y}`;
  }).join(' '));
});
const authoredCount = computed(() => activeRings.value.reduce((sum, rank) => sum + rank.length, 0));
const reservedCount = computed(() => starPositions.value.flat().filter(point => !point.slot).length);
const sky = Array.from({ length: 75 }, (_, i) => ({
  x: (133 * i + 17 * i * i + 32) % 895,
  y: (37 * i + 9 * i * i + 21) % 410,
  r: i % 8 === 0 ? 1.1 : .55,
  opacity: .14 + (i % 5) * .085,
}));

function position(point: { x: number; y: number }) {
  return { left: `${point.x / atlasWidth * 100}%`, top: `${point.y / atlasHeight * 100}%` };
}

function slotReason(slot: RunTalentSlotDto, rank: number) {
  if (selected.value.has(slot.talent.key)) return null;
  if (!heroic.value) return slotLock(rings.value, selected.value, rank, slot);
  if (!hasFinal.value) return `Requiert le talent final : ${capstone.value?.name ?? 'non disponible'}.`;
  const previous = heroicPath.value[rank - 1];
  return previous && !selected.value.has(previous.key) ? `Requiert ${previous.name}.` : null;
}

function adjustZoom(delta: number) {
  zoom.value = delta === 0 ? 100 : Math.min(175, Math.max(100, zoom.value + delta));
}

function resetAtlas() {
  emptyFocus.value = null;
  hoveredRing.value = null;
  adjustZoom(0);
  if (scroll.value) scroll.value.scrollLeft = 0;
}
const block = computed(() => {
  const item = detail.value;
  if (!item || item.type === 'innate' || selected.value.has(item.node.key)) return null;
  if (item.type === 'final') return classicCount.value === rings.value.length
    ? null : `Équipe un talent à chacun des ${rings.value.length} rangs classiques jouables.`;
  return item.slot ? slotReason(item.slot, item.rank ?? 0) : null;
});
const detailLabel = computed(() => {
  const item = detail.value;
  if (!item) return '';
  if (item.type === 'innate') return 'Talent inné · Toujours actif';
  if (item.type === 'final') return 'Talent final';
  const rank = `Rang ${(item.rank ?? 0) + 1}`;
  if (porteurPrototype.value) return rank;
  return `${item.type === 'heroic' ? 'Héroïque' : 'Classique'} · ${rank}`;
});
const detailDescription = computed(() => {
  const item = detail.value;
  if (item?.node.key !== 'porteur.heroic.5') return item?.node.description;
  if (selected.value.has('porteur.effroi.5')) return 'Quand Bond de rang met un ennemi K.-O., le Porteur ne devient pas Exposé.';
  if (selected.value.has('porteur.rupture.5')) return 'Le troisième impact de Rafale retire jusqu’à 5 points de garde supplémentaires.';
  if (selected.value.has('porteur.deni.5')) return 'Dernier rempart bloque le premier déplacement forcé pendant son effet.';
  return item.node.description;
});
const chosenOnRing = computed(() => detail.value?.type === 'classic' && detail.value.rank !== undefined
  && rings.value[detail.value.rank]?.some(slot => selected.value.has(slot.talent.key)));
const pointsAfterEdit = computed(() => {
  const item = detail.value;
  if (!item || item.type === 'innate' || !tree.value || block.value) return null;
  return editedDraft(item).length;
});
const displacedCount = computed(() => {
  const item = detail.value;
  if (!item || item.type === 'innate' || !tree.value || block.value) return 0;
  const next = new Set(editedDraft(item));
  const alternatives = item.type === 'classic' ? rings.value[item.rank!]?.map(slot => slot.talent.key) ?? [] : [item.node.key];
  return selection.value.filter(key => !next.has(key) && !alternatives.includes(key)).length;
});

function talentState(key: string) {
  if (selected.value.has(key)) return equipped.value.has(key) ? 'equipped' : 'draft';
  return equipped.value.has(key) ? 'removed' : 'available';
}

function talentLabel(slot: RunTalentSlotDto, rank: number) {
  const state = talentState(slot.talent.key);
  const label = { equipped: 'équipé', draft: 'à appliquer', removed: 'à retirer', available: 'pas équipé' }[state];
  const locked = slotReason(slot, rank) ? ', prérequis manquant' : '';
  return `Rang ${rank + 1} : ${slot.talent.name}, ${label}${locked}`;
}

function selectMember(id: string) {
  requestedMember.value = id;
  heroic.value = false;
  resetAtlas();
  focus.value = null;
  alert.value = null;
  notice.value = null;
}

function switchMode(value: boolean) {
  if (heroic.value === value) return;
  heroic.value = value;
  resetAtlas();
  const first = activeRings.value[0]?.[0];
  focus.value = value && first ? { node: first.talent, slot: first, type: 'heroic', rank: 0 } : null;
}

function inspectCenter() {
  emptyFocus.value = null;
  focus.value = heroic.value && capstone.value ? { node: capstone.value, type: 'final' } : null;
}

function inspectSlot(slot: RunTalentSlotDto, rank: number) {
  emptyFocus.value = null;
  focus.value = { node: slot.talent, slot, rank, type: heroic.value ? 'heroic' : 'classic' };
}

function inspectFinal() {
  emptyFocus.value = null;
  if (capstone.value) focus.value = { node: capstone.value, type: 'final' };
}

function inspectEmpty(rank: number, lane: string) {
  focus.value = null;
  emptyFocus.value = { rank, lane };
}

function setSelection(keys: string[]) {
  if (!member.value || disabled.value) return;
  if (keys.length === equipped.value.size && keys.every(key => equipped.value.has(key))) {
    delete drafts.value[member.value.id];
  } else {
    drafts.value[member.value.id] = keys;
  }
  alert.value = null;
  notice.value = null;
}

function editedDraft(item: Focus) {
  if (!tree.value) return [];
  const keys = new Set(selection.value);
  const remove = keys.delete(item.node.key);
  if (item.type === 'classic')
    for (const slot of rings.value[item.rank!] ?? []) keys.delete(slot.talent.key);
  if (!remove) keys.add(item.node.key);
  return validDraft(tree.value, keys);
}

function equip() {
  if (detail.value && detail.value.type !== 'innate' && !block.value) setSelection(editedDraft(detail.value));
}

function restore() {
  if (!member.value || disabled.value) return;
  delete drafts.value[member.value.id];
  alert.value = null;
  notice.value = null;
}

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
    <div v-if="members.length" class="talent-members" role="group" aria-label="Membres de l’équipe">
      <button v-for="candidate in members" :key="candidate.id" class="es-btn" type="button"
        :data-talent-member="candidate.id" :aria-pressed="candidate.id === member?.id"
        :disabled="runStore.isLoading" @click="selectMember(candidate.id)">
        {{ candidate.displayName }}<span v-if="drafts[candidate.id]" aria-label="Sélection non appliquée"> ·</span>
      </button>
    </div>
    <p v-if="!tree" class="talent-empty">{{ member
      ? 'Aucun arbre de talents n’est disponible pour ce personnage.'
      : 'Aucun membre n’est disponible dans cette traversée.' }}</p>

    <form v-else class="talent-loadout" :aria-label="`Talents de ${member?.displayName}`" @submit.prevent="save">
      <div class="rings-shell" :class="{ 'rings-shell--heroic': heroic, 'rings-shell--porteur': porteurPrototype }">
        <header class="rings-header">
          <div><p class="rings-eyebrow">Constellation · {{ member?.displayName }}</p><h3>L’Atlas des Veilles</h3></div>
          <div class="rings-tabs" role="group" aria-label="Constellation">
            <button type="button" :aria-pressed="!heroic" @click="switchMode(false)">Classique</button>
            <button type="button" :aria-pressed="heroic" @click="switchMode(true)">Héroïque</button>
          </div>
        </header>

        <div class="rings-index">
          <span class="rings-eyebrow">{{ heroic ? 'Progression héroïque' : 'Rangs équipés' }}</span>
          <strong>{{ heroic ? heroicPath.filter(node => selected.has(node.key)).length : classicCount }}
            / {{ heroic ? heroicPath.length : rings.length }}</strong>
          <div class="atlas-zoom" role="group" aria-label="Zoom de l’atlas">
            <button type="button" aria-label="Dézoomer" :disabled="zoom === 100" @click="adjustZoom(-25)">−</button>
            <button type="button" aria-label="Réinitialiser le zoom" @click="adjustZoom(0)">{{ zoom }} %</button>
            <button type="button" aria-label="Zoomer" :disabled="zoom === 175" @click="adjustZoom(25)">+</button>
          </div>
        </div>

        <div class="rings-main">
          <div ref="scroll" class="atlas-scroll" tabindex="0" role="region" aria-label="Carte des talents, défilement horizontal">
            <div class="rings-stage" :style="{ width: `${zoom}%`, '--atlas-scale': zoom / 100, '--atlas-min-width': `${720 * zoom / 100}px` }">
              <svg :viewBox="`0 0 ${atlasWidth} ${atlasHeight}`" preserveAspectRatio="none" aria-hidden="true">
                <defs><pattern :id="`atlas-grid-${atlasId}`" width="32" height="32" patternUnits="userSpaceOnUse">
                  <path d="M32 0H0V32" class="atlas-grid" />
                </pattern></defs>
                <rect :width="atlasWidth" :height="atlasHeight" :fill="`url(#atlas-grid-${atlasId})`" />
                <circle v-for="(dot, i) in sky" :key="i" :cx="dot.x" :cy="dot.y" :r="dot.r" :opacity="dot.opacity" class="atlas-dot" />
                <ellipse class="rings-orbit" cx="452" cy="209" rx="415" ry="156" />
                <ellipse class="rings-orbit" cx="452" cy="209" rx="324" ry="125" />
                <template v-if="!porteurPrototype && !heroic && rings.length < starPositions.length">
                  <rect :x="atlasColumn(rings.length)-34" y="46" :width="atlasColumn(9)-atlasColumn(rings.length)+68"
                    height="300" rx="12" class="atlas-reserved" />
                  <text :x="(atlasColumn(rings.length)+atlasColumn(9))/2" y="64" class="atlas-reserved-label">EXTENSION</text>
                </template>
                <g v-if="porteurPrototype">
                  <rect v-for="rank in [4, 9]" :key="rank" :x="column(rank) - 30" y="40"
                    width="60" height="292" rx="12" class="atlas-major-zone"
                    :class="{ 'atlas-major-zone--reserved': rank >= rings.length }" />
                </g>
                <template v-for="(_, rank) in starPositions" :key="rank">
                  <path :d="`M${column(rank)} 38V332`" class="rings-axis" :class="{ 'rings-orbit--current': rank === currentRing }" />
                  <text :x="column(rank)" y="27" class="atlas-rank" data-talent-column
                    :class="{ 'atlas-rank--active': rank === currentRing, 'atlas-rank--major': isMajor(rank) }">
                    {{ heroic ? 'H' : 'R' }} {{ String(rank+1).padStart(2, '0') }}
                  </text>
                </template>
                <template v-if="!heroic">
                  <text v-for="(lane, index) in lanes" :key="index" x="8" :y="(starPositions[0]?.[index]?.y ?? 0)-12"
                    class="atlas-lane" data-talent-lane>{{ lane }}</text>
                </template>
                <polyline v-for="(line,index) in laneLines" :key="index" :points="line" class="atlas-family-line" :class="`atlas-family-line--${index}`" />
                <polyline :points="litPath" class="rings-path" />
                <path v-if="finalLink" :d="finalLink" class="rings-path atlas-final-link" />
                <line v-for="line in prerequisiteLinks" :key="line.key" :x1="line.from.x" :y1="line.from.y"
                  :x2="line.to.x" :y2="line.to.y" class="atlas-prerequisite" data-atlas-prerequisite />
                <line v-for="line in synergyLinks" :key="line.key" :x1="line.from.x" :y1="line.from.y"
                  :x2="line.to.x" :y2="line.to.y" class="atlas-synergy" />
              </svg>
              <button v-if="centerTalent" type="button" class="rings-center" :class="{ 'rings-center--final': heroic }"
                :style="position(atlasAnchor)" :data-talent-innate="!heroic ? '' : undefined"
                :aria-label="`${heroic ? 'Talent final' : 'Talent inné'} : ${centerTalent.name}`" @click="inspectCenter">
                <img v-if="portrait && !heroic" :src="portrait" alt="" /><span v-else aria-hidden="true">✦</span>
                <span class="atlas-node-name">{{ centerTalent.name }}</span>
              </button>
              <template v-for="(row, rank) in starPositions" :key="rank">
                <template v-for="point in row" :key="point.lane">
                  <button v-if="point.slot" type="button" class="rings-star" :class="[`rings-star--${point.color}`, { 'atlas-major-node': isMajor(rank) }]"
                    :style="position(point)" :data-talent-star="point.slot.talent.key" :data-locked="!!slotReason(point.slot, rank)"
                    :data-state="talentState(point.slot.talent.key)" :aria-pressed="detail?.node.key === point.slot.talent.key"
                    :aria-label="talentLabel(point.slot, rank)" :title="point.slot.talent.name"
                    @mouseenter="hoveredRing = rank" @mouseleave="hoveredRing = null" @click="inspectSlot(point.slot, rank)">
                    <span aria-hidden="true">{{ isMajor(rank) ? "✶" : symbols[point.color] }}</span><span class="atlas-node-name">{{ point.slot.talent.name }}</span>
                  </button>
                  <span v-else-if="porteurPrototype" class="rings-slot atlas-reserved-dot" data-talent-empty-slot
                    :data-major="isMajor(rank) ? '' : undefined" :style="position(point)" aria-hidden="true" />
                  <button v-else type="button" class="rings-slot" data-talent-empty-slot :style="position(point)"
                    :aria-label="`Place réservée : ${point.laneName} · Rang ${rank + 1}`"
                    :aria-pressed="emptyFocus?.rank === rank && emptyFocus?.lane === point.laneName"
                    @click="inspectEmpty(rank, point.laneName)" />
                </template>
              </template>
              <button v-if="capstone && !heroic" type="button" class="rings-star atlas-final"
                :style="position(finalPosition)" :data-talent-star="capstone.key" :data-state="talentState(capstone.key)"
                :aria-label="`Talent final : ${capstone.name}`" :data-locked="classicCount !== rings.length"
                :aria-pressed="detail?.node.key === capstone.key" @click="inspectFinal">
                <span class="atlas-node-title" aria-hidden="true">Final</span><span aria-hidden="true">✦</span>
                <span class="atlas-node-name">{{ capstone.name }}<small>Après R{{ String(rings.length).padStart(2, '0') }}</small></span>
              </button>
            </div>
          </div>

          <aside class="rings-detail" aria-label="Détail du talent" aria-live="polite">
            <template v-if="detail">
              <p class="rings-eyebrow">{{ detailLabel }}</p>
              <h4>{{ detail.node.name }}</h4>
              <p class="rings-effect">{{ detailDescription }}</p>
              <template v-if="detail.type !== 'innate'">
                <p class="rings-stat">+10 % de caractéristiques par talent équipé, en exploration et au combat.</p>
                <p v-if="block" class="rings-lock">{{ block }}</p>
                <p v-else-if="displacedCount" class="rings-lock">Ce changement retire aussi {{ displacedCount }}
                  {{ porteurPrototype ? (displacedCount === 1 ? 'talent d’un palier supérieur.' : 'talents de paliers supérieurs.')
                    : displacedCount === 1 ? 'talent dépendant ou situé au-delà d’un rang vide.' : 'talents dépendants ou situés au-delà d’un rang vide.' }}</p>
                <p v-if="selected.has(detail.node.key)" class="rings-eyebrow">
                  {{ equipped.has(detail.node.key) ? 'Équipé' : 'À appliquer' }}
                </p>
                <p v-else-if="equipped.has(detail.node.key)" class="rings-eyebrow">À retirer</p>
                <button type="button" class="rings-equip" data-talent-equip :disabled="disabled || !!block" @click="equip">
                  {{ selected.has(detail.node.key) ? 'Retirer ce talent' : chosenOnRing ? 'Remplacer à ce rang' : 'Équiper ce talent' }}
                </button>
                <p v-if="pointsAfterEdit !== null && pointsAfterEdit !== selection.length" class="rings-preview">
                  Niveau prévu : {{ pointsAfterEdit + 1 }} · +{{ pointsAfterEdit * 10 }} % aux caractéristiques
                </p>
              </template>
            </template>
            <template v-else-if="emptyFocus"><p class="rings-eyebrow">Emplacement réservé</p>
              <h4>{{ emptyFocus.lane }} · Rang {{ emptyFocus.rank + 1 }}</h4>
              <p class="rings-effect">Aucun talent ici. Cet emplacement ne donne ni niveau ni bonus et ne bloque pas la progression actuelle.</p>
            </template>
            <template v-else><p class="rings-eyebrow">Héroïque</p><h4>Aucun talent héroïque</h4>
              <p class="rings-effect">Ce personnage ne dispose pas encore de talents héroïques.</p></template>
          </aside>
        </div>

        <footer class="rings-footer">
          <span><b>●</b> Équipé <b class="atlas-legend-inactive">●</b> Non équipé <i aria-hidden="true" /> Réservé <em aria-hidden="true">┈</em> {{ porteurPrototype ? 'Synergie facultative' : 'Prérequis' }}</span>
          <span>{{ authoredCount }} talents · {{ reservedCount }} places libres</span>
        </footer>
      </div>

      <div class="talent-actions">
        <p v-if="ended">La modification des talents est réservée à l’exploration.</p>
        <div class="talent-buttons">
          <button class="es-btn es-btn--mint" type="submit" data-talent-save :disabled="disabled || !dirty">
            {{ runStore.isLoading ? 'Enregistrement…' : 'Appliquer les talents' }}
          </button>
          <button class="es-btn" type="button" data-talent-clear :disabled="disabled || selected.size === 0" @click="setSelection([])">
            Retirer tous les talents
          </button>
          <button v-if="dirty" class="es-btn" type="button" :disabled="disabled" @click="restore">Annuler les modifications</button>
          <span class="talent-total">Niveau {{ 1 + selection.length }} · +{{ 10 * selection.length }} % aux caractéristiques</span>
        </div>
        <p v-if="alert" role="alert" data-talent-alert>{{ alert }}</p>
        <p v-else-if="notice" role="status">{{ notice }}</p>
        <p v-else-if="dirty" role="status">La sélection n’est pas encore appliquée.</p>
      </div>
    </form>
  </div>
</template>

<style scoped>
.run-talents { min-width: 0; container-type: inline-size; }
.talent-members, .talent-buttons { display: flex; flex-wrap: wrap; gap: .45rem; align-items: center; }
.talent-members { margin-bottom: .65rem; }
.talent-members [aria-pressed=true] { background: #294235; color: #fff3d4; border-color: #294235; }
.talent-empty, .talent-total { color: #504834; font-size: .85rem; }
.talent-loadout { position: relative; }
.rings-shell { --gold: #eccd91; --quiet: #bbcfc6; --line: #c3ad7750; color: #fff1d8; background: #112021; border: 1px solid #6f684a; border-radius: 12px; box-shadow: inset 0 0 0 3px #f4d39614; overflow: hidden; }
.rings-shell--heroic { --gold: #ffd2a0; background: #231d24; }
.rings-header { display: flex; justify-content: space-between; gap: .7rem; flex-wrap: wrap; align-items: center; padding: .8rem 1rem; border-bottom: 1px solid var(--line); }
.rings-header h3 { margin: .22rem 0 0; font: 500 clamp(1.25rem, 2.4vw, 1.65rem)/1.1 Georgia, serif; }
.rings-eyebrow { margin: 0; color: var(--gold); font: 700 .66rem/1.35 system-ui; letter-spacing: .10em; text-transform: uppercase; }
.rings-tabs { display: flex; gap: .3rem; }
.rings-tabs button, .atlas-zoom button, .rings-equip {
  color: inherit; background: #182c2b; border: 1px solid var(--line); border-radius: 6px;
  cursor: pointer; font: 650 .77rem/1.25 system-ui; padding: .4rem .59rem;
}
.rings-tabs [aria-pressed=true] { background: #36493e; border-color: var(--gold); }
.rings-index { display: flex; align-items: center; gap: .45rem; padding: .35rem .7rem;
  border-bottom: 1px solid var(--line); background: #10191b73; }
.rings-index > strong { color: #e8dfcb; font: 500 .81rem/1.3 system-ui; }
.atlas-zoom { display: flex; gap: .3rem; margin-inline-start: auto; }
.atlas-zoom button { padding: .23rem .52rem; min-width: 32px; }
.atlas-zoom button:disabled { opacity: .46; cursor: default; }
.rings-main { display: grid; grid-template-columns: minmax(0, 1fr) minmax(185px, 24%); min-width: 0; align-items: stretch; }
.atlas-major-zone { fill: #f0c77c13; stroke: #e2bd688e; }
.atlas-major-zone--reserved { fill: #f0c77c08; stroke: #e2bd6868; stroke-dasharray: 4 5; }
.rings-star.atlas-major-node { width: 34px; border-width: 2px; box-shadow: 0 0 0 2px #f4cb8626; }
.atlas-reserved-dot.rings-slot { width: 15px; height: 15px; border: 1px solid #9dbbb58c; background: transparent; pointer-events: none; }
.atlas-reserved-dot.rings-slot[data-major] { width: 25px; height: 25px; border-color: #dbb977a3; box-shadow: inset 0 0 0 3px #d6b77c15; }
.atlas-synergy { stroke: #87e2cc; stroke-width: 1.5; stroke-dasharray: 4 5; }
.atlas-scroll { min-width: 0; overflow: auto; scrollbar-color: #b7ad87 #14282a; }
.atlas-scroll:focus-visible { outline: 2px solid #fff0ba; outline-offset: -2px; }
.rings-stage { width: 100%; min-width: var(--atlas-min-width, 720px); position: relative; isolation: isolate;
  height: calc(var(--atlas-scale, 1) * clamp(330px, 44vh, 430px));
  background: radial-gradient(ellipse at 42% 50%, #27473f, #152e34 54%, #101e22 100%); }
.rings-shell--porteur .rings-stage { height: calc(var(--atlas-scale, 1) * clamp(320px, 40vh, 394px)); }
.rings-shell--heroic .rings-stage { background: radial-gradient(ellipse at center, #5b3329, #32262e 49%, #1c1c23 89%); }
.rings-stage svg { position: absolute; inset: 0; width: 100%; height: 100%; pointer-events: none; }
.atlas-grid { fill: none; stroke: #b3dbc8; stroke-width: .8; opacity: .115; }
.atlas-dot { fill: #b7d9c6; }
.rings-axis, .rings-orbit { fill: none; stroke: #b9d1bc52; stroke-width: .8; }
.rings-axis { stroke-dasharray: 1 5; opacity: .68; }
.rings-orbit--current { stroke: var(--gold); stroke-width: 1.15; opacity: .78; }
.atlas-reserved { fill: #77948215; stroke: #a4baa476; stroke-dasharray: 2 6; }
.atlas-rank, .atlas-lane, .atlas-reserved-label {
  fill: #b9c9b9; font: 700 10px system-ui; letter-spacing: .13em; text-anchor: middle;
}
.atlas-rank--major { fill: #e8c994; }
.atlas-rank--active { fill: #ffe2a9; }
.atlas-lane { text-anchor: start; font-size: 8px; letter-spacing: .05em; }
.atlas-reserved-label { font-size: 8px; }
.atlas-family-line { fill: none; stroke: #dcbfff53; stroke-width: .85; }
.atlas-family-line--1 { stroke: #f6d28e4b; }
.atlas-family-line--2 { stroke: #9bdbc44b; }
.atlas-family-line--3, .atlas-family-line--4 { stroke: #b3cab344; stroke-dasharray: 2 6; }
.rings-path { fill: none; stroke: var(--gold); stroke-width: 2; stroke-linecap: round; opacity: .92; }
.atlas-final-link { stroke-linejoin: round; opacity: .63; }
.atlas-prerequisite { stroke: #ffc09bcf; stroke-width: 1.45; stroke-dasharray: 4 5; }
.rings-center, .rings-star, .rings-slot { position: absolute; transform: translate(-50%, -50%);
  border-radius: 50%; display: grid; place-items: center; padding: 0; cursor: pointer; }
.rings-center { width: 43px; aspect-ratio: 1; color: var(--gold); border: 1px solid currentColor; background: #1b3233; }
.rings-center--final { background: #463128; }
.rings-center img { width: 100%; height: 100%; object-fit: cover; border-radius: 50%; }
.rings-star { --star: #dcbfff; width: 26px; aspect-ratio: 1; border: 1px solid #839592; color: #abb9b8;
  background: #253639; font: 650 .97rem/1 system-ui; }
.rings-star--1, .atlas-final { --star: #ecd295; }
.rings-star--2 { --star: #b6edca; }
.rings-star--3 { --star: #9ec6e0; }
.rings-star--4 { --star: #fac6a5; }
.rings-star--5 { --star: #ffc78f; }
.rings-star[data-state=equipped] { background: var(--star); border-color: #fae7bc; color: #142220;
  box-shadow: 0 0 .45rem color-mix(in srgb, var(--star) 48%, transparent); }
.rings-star[data-state=draft] { background: #314643; color: var(--star); border-color: var(--star); box-shadow: 0 0 0 1px var(--star); }
.rings-star[data-state=removed], .rings-star[data-locked=true] { border-style: dashed; }
.rings-star:hover, .rings-star[aria-pressed=true], .rings-slot:hover, .rings-slot[aria-pressed=true] {
  outline: 1px solid #fff4d5; outline-offset: 3px; z-index: 1;
}
.rings-slot, .rings-footer i { width: 18px; height: 18px; border: 1px dashed #92a8a2a3; background: #162a2e; }
.atlas-node-name, .atlas-node-title {
  color: #f1e8d8; position: absolute; left: 50%; transform: translateX(-50%);
  top: calc(100% + 2px); width: max-content; max-width: 66px; pointer-events: none;
  text-shadow: 0 1px 3px #0e171c; font: 650 .60rem/1.05 system-ui; text-align: center;
  display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden;
}
.rings-shell--heroic .atlas-node-name { -webkit-line-clamp: 3; }
.atlas-node-name small { color: var(--quiet); font-size: .55rem; display: block; margin-top: .13rem; }
.atlas-final { width: 34px; }
.atlas-node-title { top: auto; bottom: calc(100% + 5px); color: var(--quiet); letter-spacing: .08em; text-transform: uppercase; }
.rings-detail { min-width: 0; border-left: 1px solid var(--line);
  padding: .75rem; background: radial-gradient(ellipse at 8% 0%, #2f493e80, transparent 70%), #10191b73; }
.rings-detail h4 { font: 500 clamp(1.12rem, 1.8vw, 1.55rem)/1.12 Georgia, serif; margin: .3rem 0 .6rem; }
.rings-effect, .rings-stat, .rings-lock, .rings-preview { font: .78rem/1.45 system-ui; margin: .5rem 0; overflow-wrap: anywhere; }
.rings-stat, .rings-preview { color: var(--quiet); }
.rings-lock { color: #ffd4aa; }
.rings-equip { width: 100%; color: #10251c; background: #c5e1b5; margin-top: .6rem; }
.rings-equip:disabled { opacity: .60; cursor: not-allowed; }
.rings-shell button:focus-visible { outline: 2px solid #fff0ba; outline-offset: 2px; z-index: 2; }
.rings-footer { display: flex; flex-wrap: wrap; gap: .35rem 1rem; justify-content: space-between; padding: .55rem .8rem; color: var(--quiet); border-top: 1px solid var(--line); font: .72rem/1.35 system-ui; }
.rings-footer i { display: inline-block; border-radius: 50%; vertical-align: middle; margin: 0 .12rem 0 .36rem; width: 8px; height: 8px; }
.rings-footer b { color: var(--gold); margin-inline-end: .12rem; }
.rings-footer .atlas-legend-inactive { color: #a2b3b0; margin-inline-start: .36rem; }
.rings-footer em { color: #ffc09b; font-style: normal; margin-inline-start: .36rem; }
.talent-actions { background: #efdfb9; border: 1px solid #b19665; border-radius: 8px; margin-top: .65rem; padding: .6rem; position: sticky; bottom: 0; z-index: 3; }
.talent-actions p { margin: .4rem 0 0; font-size: .85rem; }
.talent-actions [role=alert] { color: #812c30; font-weight: 650; }
@container (max-width: 720px) {
  .rings-main { grid-template-columns: minmax(0, 1fr); }
  .rings-detail { border-left: 0; border-top: 1px solid var(--line); }
}
</style>
