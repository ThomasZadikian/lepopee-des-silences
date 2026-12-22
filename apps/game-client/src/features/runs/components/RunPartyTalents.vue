<script setup lang="ts">
import { companionName } from '../../../shared/config/palaceHeroNames';
import { computed, inject, nextTick, ref, watch } from 'vue';
import { runInspectionHero } from '../runInspectionHero';
import TalentAtlasSky from '../../../shared/components/TalentAtlasSky.vue';
import { heroPortraitForDefinition } from '../../side-battle/heroPortraits';
import { useRunStore } from '../stores/runStore';
import type { RunTalentNodeDto, RunTalentSlotDto } from '../types/runTypes';
import { heroicNodes, slotLock, validDraft } from './talentRings';
import { atlasColumn, atlasHeight, atlasHeroicOrigin, atlasLanes, atlasOrigin, atlasPositions, atlasWidth, atlasArrowTarget } from './talentAtlas';

type Focus = { node: RunTalentNodeDto; type: 'innate' | 'classic' | 'final' | 'heroic'; rank?: number; slot?: RunTalentSlotDto };
defineProps<{ motion: boolean }>();
const runStore = useRunStore();
const members = computed(() => runStore.currentRun?.party?.members ?? []);
const requestedMember = inject(runInspectionHero, null) ?? ref<string | null>(null);
const member = computed(() => members.value.find(candidate => candidate.id === requestedMember.value)
  ?? members.value.find(candidate => candidate.talentTree) ?? members.value[0]);
const tree = computed(() => member.value?.talentTree);
const portrait = computed(() => heroPortraitForDefinition(member.value?.definitionKey)?.face);
const drafts = defineModel<Record<string, string[]>>('drafts', { required: true });
const saved = computed(() => member.value?.talentKeys ?? []);
const initialSelection = computed(() => {
  const snapshot = saved.value;
  const definition = tree.value;
  const finalKey = definition?.capstone?.key;
  if (!definition || !finalKey || snapshot.includes(finalKey)) return snapshot;
  const completed = validDraft(definition, snapshot);
  return completed.includes(finalKey) && completed.length === snapshot.length + 1 ? completed : snapshot;
});
const selection = computed(() => member.value ? drafts.value[member.value.id] ?? initialSelection.value : []);
const selected = computed(() => new Set(selection.value));
const equipped = computed(() => new Set(saved.value));
const dirty = computed(() => selected.value.size !== equipped.value.size
  || selection.value.some(key => !equipped.value.has(key)));
const ended = computed(() => runStore.gameplayPhase !== 'Map' || runStore.currentRun?.status !== 'Active');
const disabled = computed(() => runStore.isLoading || submitting.value || ended.value);
const alert = ref<string | null>(null);
const notice = ref<string | null>(null);
const heroic = ref(false);
const hoveredRing = ref<number | null>(null);
const focus = ref<Focus | null>(null);
const inspections = new Map<string, Focus>();
const modes = new Map<string, boolean>();
const activeKey = ref<string | null>(null);
const detailHeading = ref<HTMLElement>();
let detailOpener: HTMLElement | null = null;
const zoom = ref(100);
const submitting = ref(false);
const scroll = ref<HTMLElement | null>(null);
const classicalAtlas = computed(() => !heroic.value);
const porteurTalents = computed(() => tree.value?.innate.key === 'skill.porteur.counter-guard');
const isMajor = (rank: number) => classicalAtlas.value && (rank === 4 || rank === 9);
const classicalColumns = [135, 243, 351, 459, 567, 632, 685, 738, 791, 846];
const column = (rank: number) => classicalAtlas.value ? classicalColumns[rank]! : atlasColumn(rank);
const roman = ['I', 'II', 'III', 'IV', 'V', 'VI', 'VII', 'VIII', 'IX', 'X'];
const inspectionKey = () => `${member.value?.id ?? ''}:${heroic.value}`;
const synergies: Record<string, string[]> = {
  'porteur.effroi.4': ['porteur.effroi.1'],
  'porteur.effroi.2': ['porteur.effroi.4'],
  'porteur.deni.4': ['porteur.deni.1'],
};
const symbols = ['◇', '✦', '◈', '✧', '✷', '✧'];
const detail = focus;
const currentRing = computed(() => hoveredRing.value ?? detail.value?.rank);
const rings = computed(() => tree.value?.rings ?? []);
const capstone = computed(() => tree.value?.capstone);
const heroicPath = computed(() => tree.value ? heroicNodes(tree.value) : []);
const draftsByMode = computed(() => {
  const heroicKeys = new Set(heroicPath.value.map(node => node.key));
  return [...new Set([...selected.value, ...equipped.value])]
    .filter(key => selected.value.has(key) !== equipped.value.has(key))
    .reduce((changes, key) => {
      changes[heroicKeys.has(key) ? 'heroic' : 'classic'] += 1;
      return changes;
    }, { classic: 0, heroic: 0 });
});
const classicCount = computed(() => rings.value.filter(ring => ring.some(slot => selected.value.has(slot.talent.key))).length);
const centerTalent = computed(() => heroic.value ? capstone.value : tree.value?.innate);
const activeRings = computed(() => heroic.value
  ? heroicPath.value.map((talent): RunTalentSlotDto[] => [{ talent, family: 'Héroïque', requires: [] }])
  : rings.value);
const hasFinal = computed(() => !!capstone.value && selected.value.has(capstone.value.key));

const lanes = computed(() => atlasLanes(rings.value));
const starPositions = computed(() => {
  const positions = atlasPositions(activeRings.value, heroic.value);
  return positions.map((row, rank) => row.map((point, lane) => classicalAtlas.value
    ? { ...point, x: column(rank), y: [84, 162, 240, 296, 343][lane]! + [[8, 0, -6, 2, 6], [0, -6, 4, -4, 0], [-4, 2, -2, 4, -4]][lane % 3]![rank % 5]! }
    : { ...point, x: 150 + (rank < 5 ? rank : 9 - rank) * 157,
      y: rank < 5 ? [118, 149, 122, 147, 125][rank]! : [290, 266, 285, 268, 291][rank - 5]! }));
});
const pointsByKey = computed(() => new Map(starPositions.value.flatMap(row =>
  row.flatMap(point => point.slot ? [[point.slot.talent.key, point] as const] : []))));
const rovingKey = computed(() => activeKey.value && pointsByKey.value.has(activeKey.value)
  ? activeKey.value : pointsByKey.value.keys().next().value);
const atlasAnchor = computed(() => heroic.value ? atlasHeroicOrigin : atlasOrigin);
const litPoints = computed(() => [atlasAnchor.value, ...starPositions.value.flatMap(row =>
  row.filter(point => point.slot && selected.value.has(point.slot.talent.key))
)]);
const trace = (points: {x: number; y: number}[]) => points.map(point => `${point.x},${point.y}`).join(' ');
const litPath = computed(() => trace(litPoints.value));
const previewPath = computed(() => {
  const item = detail.value;
  if (!item || (item.type !== 'classic' && item.type !== 'heroic') || block.value || selected.value.has(item.node.key)) return '';
  const proposed = new Set(editedDraft(item));
  return trace([atlasAnchor.value, ...starPositions.value.flat().filter(point => point.slot && proposed.has(point.slot.talent.key))]);
});
const guideLinks = computed(() => {
  if (heroic.value) return [];
  return starPositions.value.slice(0, -1).flatMap((row, rank) => row.flatMap(from =>
    [-1, 1].flatMap(offset => {
      const to = starPositions.value[rank + 1]?.[from.lane + offset];
      return from.slot && to?.slot ? [{ from, to, key: `${rank}:${from.lane}:${offset}` }] : [];
    })));
});
const dust = Array.from({ length: 225 }, (_, index) => ({
  x: (index * 313.87 + index * index * 7.54) % atlasWidth,
  y: (index * 127.1 + index * index * 5.22) % atlasHeight,
  radius: index % 15 === 0 ? 1.4 : .7, opacity: .13 + .09 * (index % 5),
}));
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
  if (!classicalAtlas.value || !porteurTalents.value || !item) return [];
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
  hoveredRing.value = null;
  adjustZoom(0);
  if (scroll.value) scroll.value.scrollLeft = 0;
}
const block = computed(() => {
  const item = detail.value;
  if (!item || item.type === 'innate' || selected.value.has(item.node.key)) return null;
  if (item.type === 'final') return null;
  return item.slot ? slotReason(item.slot, item.rank ?? 0) : null;
});
const detailLabel = computed(() => {
  const item = detail.value;
  if (!item) return '';
  if (item.type === 'innate') return 'Talent inné · Toujours actif';
  if (item.type === 'final') return 'Talent final';
  const rank = `Rang ${(item.rank ?? 0) + 1}`;
  if (classicalAtlas.value) return rank;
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
const currentChoice = computed(() => detail.value?.type === 'classic' && detail.value.rank !== undefined
  ? rings.value[detail.value.rank]?.find(slot => selected.value.has(slot.talent.key)) : undefined);
const savedChoice = computed(() => detail.value?.type === 'classic' && detail.value.rank !== undefined
  ? rings.value[detail.value.rank]?.find(slot => equipped.value.has(slot.talent.key)) : undefined);
const comparison = computed(() => {
  const item = detail.value;
  if (!item || item.type !== 'classic') return undefined;
  const choice = currentChoice.value;
  if (choice?.talent.key && choice.talent.key !== item.node.key)
    return { label: 'Remplace', talent: choice.talent };
  const existing = savedChoice.value;
  return existing && existing.talent.key !== item.node.key ? { label: 'Choix appliqué', talent: existing.talent } : undefined;
});
const statusLabel = computed(() => {
  const item = detail.value;
  if (!item || (item.type !== 'classic' && item.type !== 'heroic')) return '';
  return { equipped: 'Équipé', draft: 'Choix en attente', removed: 'Retrait en attente', available: 'Non équipé' }[talentState(item.node.key)];
});
const pointsAfterEdit = computed(() => {
  const item = detail.value;
  if (!item || (item.type !== 'classic' && item.type !== 'heroic') || !tree.value || block.value) return null;
  return editedDraft(item).length;
});
const displacedCount = computed(() => {
  const item = detail.value;
  if (!item || (item.type !== 'classic' && item.type !== 'heroic') || !tree.value || block.value) return 0;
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

function restoreInspection() {
  const previous = inspections.get(inspectionKey());
  focus.value = previous ?? null;
  activeKey.value = previous && pointsByKey.value.has(previous.node.key) ? previous.node.key
    : starPositions.value.flat().find(point => !!point.slot)?.slot?.talent.key ?? null;
  detailOpener = null;
}

watch(() => member.value?.id, id => {
  heroic.value = id ? modes.get(id) ?? false : false;
  resetAtlas();
  restoreInspection();
  alert.value = null;
  notice.value = null;
}, { immediate: true });

function selectMember(id: string) {
  requestedMember.value = id;
}

function switchMode(value: boolean) {
  if (heroic.value === value) return;
  if (member.value) modes.set(member.value.id, value);
  heroic.value = value;
  resetAtlas();
  restoreInspection();
}

function inspectCenter(event: MouseEvent) {
  const node = centerTalent.value;
  if (node) void inspect(event, { node, type: heroic.value ? 'final' : 'innate' });
}

function focusTalent(item: Focus) {
  focus.value = item;
  inspections.set(inspectionKey(), item);
  if (item.type === 'classic' || item.type === 'heroic') activeKey.value = item.node.key;
}

async function inspect(event: MouseEvent, item: Focus) {
  detailOpener = event.currentTarget instanceof HTMLElement ? event.currentTarget : null;
  focusTalent(item);
  if (event.detail === 0) {
    await nextTick();
    detailHeading.value?.focus({ preventScroll: true });
  }
}

async function navigateAtlas(event: KeyboardEvent) {
  if (event.altKey || event.ctrlKey || event.metaKey || event.shiftKey) return;
  const source = event.target instanceof HTMLElement ? event.target.closest<HTMLElement>('[data-talent-star]') : null;
  const key = source?.dataset.talentStar;
  const origin = key ? pointsByKey.value.get(key) : undefined;
  if (!origin || !event.key.startsWith('Arrow')) return;
  event.preventDefault();
  const destination = atlasArrowTarget([...pointsByKey.value.values()], origin, event.key, heroic.value);
  const slot = destination?.slot;
  if (!destination || !slot) return;
  focusTalent({ node: slot.talent, slot, rank: destination.rank, type: heroic.value ? 'heroic' : 'classic' });
  await nextTick();
  const target = Array.from(scroll.value?.querySelectorAll<HTMLElement>('[data-talent-star]') ?? [])
    .find(button => button.dataset.talentStar === slot.talent.key);
  detailOpener = target ?? null;
  target?.focus({ preventScroll: true });
  if (target && scroll.value) {
    const box = target.getBoundingClientRect();
    const viewport = scroll.value.getBoundingClientRect();
    if (box.left < viewport.left + 24) scroll.value.scrollLeft -= viewport.left + 24 - box.left;
    if (box.right > viewport.right - 24) scroll.value.scrollLeft += box.right - (viewport.right - 24);
  }
}

async function closeDetail() {
  focus.value = null;
  inspections.delete(inspectionKey());
  await nextTick();
  const opener = detailOpener ?? Array.from(scroll.value?.querySelectorAll<HTMLElement>('[data-talent-star]') ?? [])
    .find(button => button.dataset.talentStar === activeKey.value);
  if (opener?.isConnected) opener.focus({ preventScroll: true });
  detailOpener = null;
}

function setSelection(keys: string[]) {
  if (!member.value || disabled.value) return;
  if (keys.length === equipped.value.size && keys.every(key => equipped.value.has(key))) {
    discardDraft(member.value.id);
  } else {
    drafts.value = { ...drafts.value, [member.value.id]: keys };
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
  const item = detail.value;
  if (item && (item.type === 'classic' || item.type === 'heroic') && !block.value) setSelection(editedDraft(item));
}

function discardDraft(id: string) {
  const next = { ...drafts.value };
  delete next[id];
  drafts.value = next;
}

function restore() {
  if (!member.value || disabled.value) return;
  discardDraft(member.value.id);
  alert.value = null;
  notice.value = null;
}

async function save() {
  if (disabled.value || !dirty.value || !member.value) return;
  const { id } = member.value;
  alert.value = null;
  notice.value = null;
  submitting.value = true;
  try {
    if (await runStore.applyPartyTalents(id, [...selection.value])) {
      discardDraft(id);
      notice.value = 'Talents mis à jour pour cette traversée.';
    } else {
      alert.value = runStore.error ?? 'Les talents ne peuvent pas être modifiés maintenant.';
    }
  } finally {
    submitting.value = false;
  }
}
</script>

<template>
  <div class="run-talents">
    <div v-if="members.length" class="talent-members" role="group" aria-label="Membres de l’équipe">
      <button v-for="candidate in members" :key="candidate.id" class="es-btn" type="button"
        :data-talent-member="candidate.id" :aria-pressed="candidate.id === member?.id"
        :disabled="submitting" @click="selectMember(candidate.id)">
        <img v-if="heroPortraitForDefinition(candidate.definitionKey)?.face"
          :src="heroPortraitForDefinition(candidate.definitionKey)?.face" alt="" />
        {{ companionName(candidate.definitionKey, candidate.displayName) }}<span v-if="drafts[candidate.id]" aria-label="Sélection non appliquée"> ·</span>
      </button>
    </div>
    <p v-if="!tree" class="talent-empty">{{ member
      ? 'Aucun arbre de talents n’est disponible pour ce personnage.'
      : 'Aucun membre n’est disponible dans cette traversée.' }}</p>

    <form v-else class="talent-loadout" :aria-label="`Talents de ${member?.displayName}`" @submit.prevent="save">
      <div class="rings-shell" :class="{ 'rings-shell--heroic': heroic, 'rings-shell--classical': classicalAtlas }">
        <header class="rings-toolbar">
          <div class="rings-tabs" role="group" aria-label="Constellation">
            <button type="button" :aria-pressed="!heroic" @click="switchMode(false)">
              Classique<span v-if="draftsByMode.classic" class="mode-pending" aria-label="Modifications en attente"> ·</span>
            </button>
            <button type="button" :aria-pressed="heroic" @click="switchMode(true)">
              Héroïque<span v-if="draftsByMode.heroic" class="mode-pending" aria-label="Modifications en attente"> ·</span>
            </button>
          </div>
          <div class="rings-index">
            <span class="rings-eyebrow">{{ heroic ? 'Progression héroïque' : 'Rangs équipés' }}</span>
            <strong>{{ heroic ? heroicPath.filter(node => selected.has(node.key)).length : classicCount }}
              / {{ heroic ? heroicPath.length : rings.length }}</strong>
          </div>
          <button v-if="capstone" class="atlas-final-badge" type="button" data-talent-final :data-state="talentState(capstone.key)"
            :aria-current="detail?.node.key === capstone.key ? 'true' : undefined"
            @click="inspect($event, { node: capstone, type: 'final' })">
            <span aria-hidden="true">✦</span> Final : {{ capstone.name }}
            <small>{{ hasFinal ? (equipped.has(capstone.key) ? 'Actif' : 'À appliquer') : `Auto au rang ${rings.length}` }}</small>
          </button>
          <div class="atlas-zoom" role="group" aria-label="Zoom de l’atlas">
            <button type="button" aria-label="Dézoomer" :disabled="zoom === 100" @click="adjustZoom(-25)">−</button>
            <button type="button" aria-label="Réinitialiser le zoom" @click="adjustZoom(0)">{{ zoom }} %</button>
            <button type="button" aria-label="Zoomer" :disabled="zoom === 175" @click="adjustZoom(25)">+</button>
          </div>
        </header>

        <div class="rings-main">
          <div ref="scroll" class="atlas-scroll" tabindex="0" role="region" aria-label="Carte des talents, navigable avec les flèches" @keydown="navigateAtlas">
            <div class="rings-stage" :style="{ width: `${zoom}%`, '--atlas-scale': zoom / 100, '--atlas-min-width': `${810 * zoom / 100}px` }">
              <TalentAtlasSky :motion="motion" :heroic="heroic" />
              <p v-if="heroic && !heroicPath.length" class="atlas-no-heroics">Aucun talent héroïque n’est disponible pour ce personnage.</p>
              <svg class="atlas-chart" :viewBox="`0 0 ${atlasWidth} ${atlasHeight}`" preserveAspectRatio="none" aria-hidden="true">
                <circle v-for="(dot, index) in dust" :key="index" class="atlas-dust" :cx="dot.x" :cy="dot.y"
                  :r="dot.radius" :opacity="dot.opacity" />
                <g class="rings-orbit">
                  <ellipse cx="450" cy="210" rx="445" ry="172" />
                  <ellipse cx="450" cy="210" rx="441" ry="164" />
                  <circle cx="450" cy="210" r="182" /><circle cx="450" cy="210" r="178" />
                  <path d="M450 16V398M7 210H893M81 43L819 377M81 377L819 43" />
                </g>
                <g v-if="classicalAtlas">
                  <rect v-for="rank in [4, 9]" :key="rank" :x="column(rank) - 30" y="40"
                    width="60" height="322" rx="12" class="atlas-major-zone"
                    :class="{ 'atlas-major-zone--reserved': rank >= rings.length }" />
                </g>
                <template v-for="(_, rank) in starPositions" :key="rank">
                  <path v-if="!heroic" :d="`M${column(rank)} 51V360`" class="rings-axis"
                    :class="{ 'rings-orbit--current': rank === currentRing }" />
                  <text :x="heroic ? starPositions[rank]?.[0]?.x : column(rank)"
                    :y="heroic ? (starPositions[rank]?.[0]?.y ?? 0) - 25 : 49"
                    class="atlas-rank" data-talent-column
                    :class="{ 'atlas-rank--active': rank === currentRing, 'atlas-rank--major': isMajor(rank) }">
                    {{ roman[rank] }}
                  </text>
                </template>
                <template v-if="!heroic">
                  <text v-for="(lane, index) in lanes" :key="index" x="13" :y="(starPositions[0]?.[index]?.y ?? 0) - (index === 4 ? 18 : 1)"
                    class="atlas-lane" data-talent-lane>{{ lane }}</text>
                </template>
                <polyline v-for="(line,index) in laneLines" :key="index" :points="line" class="atlas-family-line" :class="`atlas-family-line--${index}`" />
                <line v-for="link in guideLinks" :key="link.key" :x1="link.from.x" :y1="link.from.y"
                  :x2="link.to.x" :y2="link.to.y" class="atlas-guide" />
                <polyline :points="litPath" class="rings-path" />
                <polyline v-if="previewPath" :points="previewPath" class="rings-path rings-path--preview" />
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
                    :data-state="talentState(point.slot.talent.key)" :aria-current="detail?.node.key === point.slot.talent.key ? 'true' : undefined"
                    :tabindex="rovingKey === point.slot.talent.key ? 0 : -1"
                    :aria-label="talentLabel(point.slot, rank)" :title="point.slot.talent.name"
                    @mouseenter="hoveredRing = rank" @mouseleave="hoveredRing = null" @click="inspect($event, { node: point.slot.talent, slot: point.slot, rank, type: heroic ? 'heroic' : 'classic' })">
                    <span aria-hidden="true">{{ isMajor(rank) ? "✶" : symbols[point.color] }}</span><span class="atlas-node-name">{{ point.slot.talent.name }}</span>
                  </button>
                  <span v-else class="rings-slot atlas-reserved-dot" data-talent-empty-slot
                    :data-major="isMajor(rank) ? '' : undefined" :style="position(point)" aria-hidden="true" />
                </template>
              </template>
            </div>
          </div>

          <aside class="rings-detail" aria-label="Détail du talent">
            <template v-if="detail">
              <button type="button" class="atlas-close" aria-label="Fermer le détail du talent" @click="closeDetail">×</button>
              <div class="detail-body" aria-live="polite">
                <div class="atlas-insignia" aria-hidden="true">{{ detail.type === 'classic' && detail.rank !== undefined && !isMajor(detail.rank)
                  ? symbols[pointsByKey.get(detail.node.key)?.color ?? 0] : '✦' }}</div>
                <p class="rings-eyebrow">{{ detail.slot?.family && !heroic ? `${detail.slot.family} · ` : '' }}{{ detailLabel }}</p>
                <h4 ref="detailHeading" tabindex="-1">{{ detail.node.name }}</h4>
                <p class="rings-effect">{{ detailDescription }}</p>
                <p v-if="detail.type === 'final'" class="rings-stat">
                  Débloqué automatiquement en équipant un talent au rang {{ rings.length }}.
                </p>
                <template v-else-if="detail.type !== 'innate'">
                  <div class="rings-comparison">
                    <template v-if="comparison">
                      <p class="rings-eyebrow">{{ comparison.label }}</p>
                      <strong>{{ comparison.talent.name }}</strong>
                      <p class="rings-effect">{{ comparison.talent.description }}</p>
                    </template>
                    <p v-else class="rings-eyebrow">{{ statusLabel }}</p>
                  </div>
                  <p v-if="block" class="rings-lock">{{ block }}</p>
                  <p v-else-if="displacedCount" class="rings-lock">Ce changement retire aussi {{ displacedCount }}
                    {{ classicalAtlas && porteurTalents ? (displacedCount === 1 ? 'talent d’un palier supérieur.' : 'talents de paliers supérieurs.')
                      : displacedCount === 1 ? 'talent dépendant ou situé au-delà d’un rang vide.' : 'talents dépendants ou situés au-delà d’un rang vide.' }}</p>
                  <button type="button" class="rings-equip es-btn es-btn--mint" data-talent-equip :disabled="disabled || !!block" @click="equip">
                    {{ selected.has(detail.node.key) ? 'Retirer ce talent' : currentChoice ? 'Remplacer à ce rang' : 'Sélectionner ce talent' }}
                  </button>
                  <p v-if="pointsAfterEdit !== null && pointsAfterEdit !== selection.length" class="rings-preview">
                    Niveau prévu : {{ pointsAfterEdit + 1 }} · +{{ pointsAfterEdit * 10 }} % aux caractéristiques
                  </p>
                </template>
              </div>
            </template>
            <div v-else class="detail-body detail-body--empty">
              <div class="atlas-insignia" aria-hidden="true">✦</div>
              <p class="rings-eyebrow">{{ heroic ? 'Héroïque' : 'Classique' }}</p>
              <h4>Choisir un astre</h4>
              <p class="rings-effect">Consulte un talent pour découvrir son effet et le comparer à ton choix à ce rang.</p>
            </div>
          </aside>
        </div>

        <footer class="rings-footer">
          <span><b>●</b> Équipé <b class="atlas-legend-draft">◉</b> À appliquer <b class="atlas-legend-inactive">●</b> Non équipé <i aria-hidden="true" /> Réservé <em aria-hidden="true">┈</em> {{ classicalAtlas && porteurTalents ? 'Synergie facultative' : 'Prérequis' }}</span>
          <span>{{ authoredCount }} talents · {{ reservedCount }} places libres</span>
        </footer>
      </div>

      <div class="talent-actions">
        <p v-if="ended">La modification des talents est réservée à l’exploration.</p>
        <div class="talent-buttons">
          <button class="es-btn es-btn--mint" type="submit" data-talent-save :disabled="disabled || !dirty">
            {{ submitting ? 'Enregistrement…' : 'Appliquer les talents' }}
          </button>
          <button class="es-btn" type="button" data-talent-clear :disabled="disabled || selected.size === 0" @click="setSelection([])">
            Retirer tous les talents
          </button>
          <button v-if="dirty" class="es-btn talent-cancel" type="button" :disabled="disabled" @click="restore">Annuler les modifications</button>
          <span class="talent-total">Niveau {{ 1 + selection.length }} · +{{ 10 * selection.length }} % aux caractéristiques</span>
        </div>
        <p v-if="alert" role="alert" data-talent-alert>{{ alert }}</p>
        <p v-else-if="notice" role="status">{{ notice }}</p>
        <p v-else-if="dirty" role="status">Sélection en attente · Appliquer enregistre le classique et l’héroïque pour ce personnage.</p>
      </div>
    </form>
  </div>
</template>

<style scoped>
.run-talents { min-width: 0; display: flex; flex-direction: column; flex: 1; }
.talent-members, .talent-buttons { display: flex; flex-wrap: wrap; gap: .45rem; align-items: center; }
.talent-members { margin-bottom: .65rem; }
.talent-members .es-btn { display: inline-flex; gap: .55rem; min-width: 7rem; min-height: 2.45rem; align-items: center;
  background: var(--panel); color: var(--ink); border: 1px solid var(--line); }
.talent-members img { width: 1.8rem; height: 1.8rem; object-fit: cover; border-radius: 50%; background: var(--carnet-forest); }
.talent-members [aria-pressed=true] { background: var(--carnet-forest); color: #fff3d4; border-color: var(--carnet-edge); }
.talent-empty, .talent-total { color: var(--ink-3); font-size: .85rem; }
.talent-loadout { flex: 1; display: flex; flex-direction: column; min-width: 0; }
.rings-shell { flex: 1; display: flex; flex-direction: column; color: var(--ink); background: var(--panel); border: 1px solid var(--carnet-edge); border-radius: 12px; box-shadow: inset 0 0 0 3px #f4d39614; overflow: hidden; }
.rings-toolbar { display: flex; flex-wrap: wrap; align-items: center; gap: .45rem .9rem; padding: .38rem .65rem;
  border-bottom: 1px solid var(--line-soft); background: var(--panel-2); }
.rings-eyebrow { margin: 0; color: var(--gold); font: 700 .66rem/1.35 var(--caps, sans-serif); letter-spacing: .10em; text-transform: uppercase; }
.rings-tabs { display: flex; gap: .3rem; }
.rings-tabs button, .atlas-zoom button, .atlas-final-badge {
  color: var(--ink); background: var(--panel); border: 1px solid var(--line); border-radius: 6px;
  cursor: pointer; font: 650 .77rem/1.25 system-ui; padding: .4rem .59rem;
}
.atlas-final-badge { color: var(--gold); }
.atlas-final-badge small { margin-inline-start: .35rem; color: var(--ink-3); font-size: .68rem; }
.atlas-final-badge[data-state=equipped], .atlas-final-badge[data-state=draft] { border-color: var(--gold); }
.rings-tabs [aria-pressed=true] { background: var(--carnet-forest); color: #fff3d4; border-color: var(--carnet-edge); }
.rings-index { display: flex; flex-wrap: wrap; align-items: center; gap: .45rem; }
.rings-index > strong { color: var(--ink); font: 650 .81rem/1.3 var(--font); }
.atlas-zoom { display: flex; gap: .3rem; margin-inline-start: auto; }
.atlas-zoom button { padding: .23rem .52rem; min-width: 32px; }
.atlas-zoom button:disabled { opacity: .46; cursor: default; }
.rings-main { flex: 1; display: grid; grid-template-columns: minmax(0, 1fr); min-width: 0; position: relative; isolation: isolate; }
.atlas-major-zone { fill: #f0c77c13; stroke: #e2bd688e; }
.atlas-major-zone--reserved { fill: #f0c77c08; stroke: #e2bd6868; stroke-dasharray: 4 5; }
.rings-star.atlas-major-node { width: calc(38px * var(--atlas-scale, 1)); border-width: 2px; box-shadow: 0 0 0 2px #f4cb8626; }
.atlas-reserved-dot.rings-slot { width: 15px; height: 15px; border: 1px solid #9dbbb58c; background: transparent; pointer-events: none; }
.atlas-reserved-dot.rings-slot[data-major] { width: 25px; height: 25px; border-color: #dbb977a3; box-shadow: inset 0 0 0 3px #d6b77c15; }
.atlas-synergy { stroke: #87e2cc; stroke-width: 1.5; stroke-dasharray: 4 5; }
.atlas-scroll { min-width: 0; display: grid; grid-template-columns: minmax(0, 1fr); overflow: auto; scrollbar-color: var(--carnet-edge) var(--carnet-deep); }
.atlas-scroll:focus-visible { outline: 2px solid #fff0ba; outline-offset: -2px; }
.rings-stage { width: 100%; min-width: var(--atlas-min-width, 720px); position: relative; isolation: isolate; container-type: inline-size;
  min-height: calc(var(--atlas-scale, 1) * max(430px, 58dvh));
  --chart-gold: var(--carnet-gold); --chart-ink: #fff0d4; --chart-muted: #d6dac1;
  background: var(--carnet-engraving); }
.atlas-no-heroics { position: absolute; z-index: 1; top: 72%; inset-inline: .5rem; text-align: center; color: var(--chart-muted); }
.rings-shell--heroic .rings-stage { --chart-gold: #ffcf82; background: var(--carnet-engraving-gold); }
.rings-stage > .atlas-chart { position: absolute; inset: 0; width: 100%; height: 100%; pointer-events: none; }
.atlas-grid { fill: none; stroke: #b3dbc8; stroke-width: .8; opacity: .115; }
.rings-axis, .rings-orbit { fill: none; stroke: #b9d1bc52; stroke-width: .8; }
.rings-axis { stroke-dasharray: 1 5; opacity: .68; }
.rings-orbit--current { stroke: var(--chart-gold); stroke-width: 1.15; opacity: .78; }
.atlas-rank, .atlas-lane {
  fill: var(--chart-muted); font: 700 10px system-ui; letter-spacing: .13em; text-anchor: middle;
}
.atlas-rank--major { fill: #e8c994; }
.atlas-rank--active { fill: #ffe2a9; }
.atlas-lane { text-anchor: start; font-size: 8px; letter-spacing: .05em; }
.atlas-family-line { fill: none; stroke: #dcbfff53; stroke-width: .85; }
.atlas-family-line--1 { stroke: #f6d28e4b; }
.atlas-family-line--2 { stroke: #9bdbc44b; }
.atlas-family-line--3, .atlas-family-line--4 { stroke: #b3cab344; stroke-dasharray: 2 6; }
.rings-path { fill: none; stroke: var(--chart-gold); stroke-width: 2; stroke-linecap: round; opacity: .92; }
.atlas-prerequisite { stroke: #ffc09bcf; stroke-width: 1.45; stroke-dasharray: 4 5; }
.rings-center, .rings-star, .rings-slot { position: absolute; transform: translate(-50%, -50%);
  border-radius: 50%; display: grid; place-items: center; padding: 0; cursor: pointer; }
.rings-center { width: calc(46px * var(--atlas-scale, 1)); aspect-ratio: 1; color: var(--chart-gold); border: 1px solid currentColor; background: #263b30; }
.rings-center--final { background: #463128; }
.rings-center img { width: 100%; height: 100%; object-fit: cover; border-radius: 50%; }
.rings-star { --star: #dcbfff; width: calc(30px * var(--atlas-scale, 1)); aspect-ratio: 1; border: 1px solid #839592; color: #bdc5b6;
  background: #27392f; font: 650 calc(.97rem * var(--atlas-scale, 1))/1 system-ui; }
.rings-star--1 { --star: #ecd295; }
.rings-star--2 { --star: #b6edca; }
.rings-star--3 { --star: #9ec6e0; }
.rings-star--4 { --star: #fac6a5; }
.rings-star--5 { --star: #ffc78f; }
.rings-star[data-state=equipped] { background: var(--star); border-color: #fae7bc; color: #142220;
  box-shadow: 0 0 .45rem color-mix(in srgb, var(--star) 48%, transparent); }
.rings-star[data-state=draft] { background: #344735; color: var(--star); border-color: var(--star); box-shadow: 0 0 0 1px var(--star); }
.rings-star[data-state=removed], .rings-star[data-locked=true] { border-style: dashed; }
.rings-star:hover, .rings-star[aria-current=true], .rings-slot:hover, .rings-slot[aria-pressed=true] {
  outline: 1px solid #fff4d5; outline-offset: 3px; z-index: 1;
}
.rings-footer i { border: 1px dashed var(--line); }
.atlas-node-name {
  color: var(--chart-ink); position: absolute; left: 50%; transform: translateX(-50%);
  top: calc(100% + 2px); width: max-content; max-width: calc(72px * var(--atlas-scale, 1)); pointer-events: none;
  text-shadow: 0 1px 3px #142820; font: 650 calc(.72rem * var(--atlas-scale, 1))/1.12 system-ui; text-align: center;
  display: -webkit-box; -webkit-line-clamp: 2; -webkit-box-orient: vertical; overflow: hidden;
}
.rings-shell--classical .atlas-node-name { max-width: clamp(calc(72px * var(--atlas-scale, 1)), 8.15cqw, calc(125px * var(--atlas-scale, 1)));
  hyphens: auto; overflow-wrap: anywhere; }
.rings-shell--heroic .atlas-node-name { -webkit-line-clamp: 3; }
.rings-detail h4 { font: 500 clamp(1.12rem, 1.8vw, 1.55rem)/1.12 var(--font-display, Georgia), serif; margin: .3rem 0 .6rem; }
.rings-effect, .rings-stat, .rings-lock, .rings-preview { font: .9rem/1.5 system-ui; margin: .5rem 0; overflow-wrap: anywhere; }
.rings-stat, .rings-preview { color: var(--ink-3); }
.rings-lock { color: var(--ember); }
.rings-equip { width: 100%; margin-top: .6rem; }
.rings-equip:disabled { opacity: .60; cursor: not-allowed; }
.rings-stage button:focus-visible { outline: 2px solid #fff0ba; outline-offset: 2px; z-index: 2; }
.rings-footer { display: flex; flex-wrap: wrap; gap: .35rem 1rem; justify-content: space-between; padding: .55rem .8rem; color: var(--ink-3); background: var(--panel-2); border-top: 1px solid var(--line-soft); font: .72rem/1.35 system-ui; }
.rings-footer i { display: inline-block; border-radius: 50%; vertical-align: middle; margin: 0 .12rem 0 .36rem; width: 8px; height: 8px; }
.rings-footer b { color: var(--gold); margin-inline-end: .12rem; }
.rings-footer .atlas-legend-inactive { color: var(--ink-4); margin-inline-start: .36rem; }
.rings-footer em { color: var(--ember); font-style: normal; margin-inline-start: .36rem; }
.talent-actions { background: var(--panel); border: 1px solid var(--carnet-edge); border-radius: 8px; margin-top: .65rem; padding: .6rem; position: sticky; bottom: var(--dock-clearance, 0px); z-index: 3; }
.talent-actions p { margin: .4rem 0 0; font-size: .85rem; }
.talent-actions .es-btn:not(.es-btn--mint) { color: var(--ink); background: var(--panel-2); border-color: var(--line); }
.talent-actions [role=alert] { color: var(--danger); font-weight: 650; }

/* Nocturne: parchment-white lettering, aged brass and a subdued view of the sky. */
.run-talents {
  --atlas-ink: #e6decb;
  --atlas-dim: #b6ad9e;
  --atlas-brass: #d7ad69;
  --atlas-line: #b0a08839;
  --atlas-space: #0a0c12;
  color: var(--atlas-ink);
  background: radial-gradient(ellipse at 38% 50%, #151823a0 0, transparent 70%);
}
.talent-members { gap: .35rem; padding: 0 0 .65rem; border-bottom: 1px solid var(--atlas-line); }
.talent-members .es-btn {
  background: transparent; color: var(--atlas-dim); border: 0; border-bottom: 1px solid transparent;
  border-radius: 0; justify-content: center;
}
.talent-members [aria-pressed=true] {
  background: linear-gradient(0deg,#c59d5a12,transparent); color: var(--atlas-ink); border-color: var(--atlas-brass);
}
.talent-members img { background: #141622; border: 1px solid var(--atlas-line); }
.rings-shell { background: none; box-shadow: none; border: 0; border-radius: 0; color: var(--atlas-ink); }
.rings-toolbar { background: transparent; border-color: var(--atlas-line); padding: .5rem 0; }
.rings-tabs button, .atlas-zoom button, .atlas-final-badge {
  color: var(--atlas-dim); border-color: transparent; background: transparent;
}
.atlas-final-badge, .atlas-zoom button { border-color: var(--atlas-line); }
.atlas-final-badge small, .rings-stat, .rings-preview, .talent-empty, .talent-total { color: var(--atlas-dim); }
.rings-tabs [aria-pressed=true] {
  color: var(--atlas-brass); border: 1px solid transparent; border-bottom-color: var(--atlas-brass);
  border-radius: 0; background: transparent;
}
.rings-eyebrow { color: var(--atlas-brass); letter-spacing: .14em; }
.mode-pending { color: var(--atlas-brass); font-weight: 900; }
.rings-index > strong { color: var(--atlas-dim); }
.rings-main { grid-template-columns: minmax(0, 1fr) clamp(215px, 22vw, 345px); gap: clamp(.85rem, 2.4vw, 2.5rem); }
.atlas-scroll { scrollbar-color: #786143 var(--atlas-space); }
.rings-stage {
  min-height: calc(var(--atlas-scale, 1) * clamp(350px, 52dvh, 500px));
  --chart-gold: var(--atlas-brass);
  --chart-ink: var(--atlas-ink); --chart-muted: var(--atlas-dim);
  background: none;
}
.rings-shell--heroic .rings-stage { --chart-gold: #e3c089; background: none; }
.rings-stage :deep(.atlas-nebula) { background: radial-gradient(ellipse at 40% 40%, #5f6479aa, transparent 53%); opacity: .18; }
.rings-orbit { stroke: #b9a891; stroke-width: .8; opacity: .19; }
.atlas-dust { fill: #ddd7c3; }
.atlas-guide { stroke: #b1a184; stroke-width: .78; stroke-dasharray: 4 7; opacity: .33; }
.atlas-major-zone { fill: #d7ad6908; stroke: #d7ad6923; }
.atlas-major-zone--reserved { fill: none; stroke-dasharray: 3 6; }
.atlas-family-line { stroke: #aea291ab; }
.atlas-family-line--3, .atlas-family-line--4 { stroke: #aea29144; }
.rings-path--preview { stroke: #f5dfb9; stroke-width: 1.45; stroke-dasharray: 6 7; opacity: .82; }
.rings-axis { stroke: #b9a8914a; }
.atlas-rank { font: 13px Georgia, serif; }
.atlas-lane { font: 8px system-ui; }
.rings-center, .rings-center--final { background: #12151d; }
.rings-star { --star: #dcb987; background: #10131d; color: #b4a893; border-color: #827365; }
.rings-star--1, .rings-star--2, .rings-star--3, .rings-star--4, .rings-star--5 { --star: #d7ad69; }
.rings-star[data-state=equipped] { color: #fff0c8; background: #514028; border-color: #e3bd7f; }
.rings-star[data-state=draft] { background: #24211f; color: #f4dfb9; }
.rings-star[data-state=removed] { opacity: .7; }
.rings-star[aria-current=true] { border-color: #eedbc0; box-shadow: 0 0 .75rem #e3c18d59; }
.rings-star.atlas-major-node { width: calc(37px * var(--atlas-scale, 1)); border-radius: 30%; border-color: #ad9067; }
.rings-star[data-state="equipped"] .atlas-node-name, .rings-star[data-state="draft"] .atlas-node-name { color: #e9c88d; }
.atlas-reserved-dot.rings-slot { border-color: #a79b8759; }
.atlas-reserved-dot.rings-slot[data-major] { border-color: #b2946a75; }
.atlas-node-name { text-shadow: 0 1px 3px #010102; font: 500 calc(.8rem * var(--atlas-scale, 1))/1.12 Georgia, serif; }
.rings-detail {
  align-self: stretch; position: relative; min-width: 0; display: flex; flex-direction: column; justify-content: center;
  border-left: 1px solid var(--atlas-line); padding: 1.25rem 0 1.25rem clamp(.9rem, 2vw, 2rem);
}
.atlas-close {
  padding: .15rem .5rem; border: 1px solid var(--atlas-line); border-radius: 4px; background: transparent;
  position: absolute; top: .7rem; right: 0; color: var(--atlas-dim); cursor: pointer; font: 1.12rem/1.35 system-ui;
}
.atlas-insignia {
  display: grid; place-items: center; width: 3.2rem; aspect-ratio: 1; margin: 0 0 1rem .25rem;
  font: 1.5rem/1 Georgia, serif; color: var(--atlas-brass); background: #161622;
  border: 1px solid #977b54; outline: 1px solid #493d31; outline-offset: 3px; border-radius: 50%;
}
.rings-detail h4 { color: var(--atlas-ink); }
.rings-effect { color: var(--atlas-ink); }
.rings-comparison { padding-block: .6rem; margin-block: .7rem; border-block: 1px solid var(--atlas-line); }
.rings-comparison strong { display: block; color: var(--atlas-ink); margin-top: .3rem; }
.rings-comparison .rings-effect, .detail-body--empty .rings-effect { color: var(--atlas-dim); }
.rings-lock { color: #eeb68c; }
.rings-footer {
  color: var(--atlas-dim); background: transparent; border-color: var(--atlas-line); padding-inline: 0;
}
.rings-footer i { border-color: var(--atlas-dim); }
.rings-footer b, .rings-footer .atlas-legend-inactive { color: var(--atlas-brass); }
.rings-footer .atlas-legend-draft { margin-inline-start: .35rem; color: #f4dfb9; }
.rings-footer .atlas-legend-inactive { color: #a09684; }
.rings-footer em { color: #eeb68c; }
.talent-actions {
  position: static; background: transparent; padding: .65rem 0 0; border: 0; border-top: 1px solid var(--atlas-line); border-radius: 0;
}
.talent-actions .es-btn:not(.es-btn--mint) { color: var(--atlas-ink); background: transparent; border: 1px solid var(--atlas-line); }
.talent-actions [role=alert] { color: #ffc4af; }
.rings-equip.es-btn, .talent-actions .es-btn--mint {
  color: #f1e4ce; border: 1px solid #ad8b59; background: #594023;
}
.run-talents button:focus-visible { outline: 2px solid #f4dfb9; outline-offset: 2px; }
@media (max-width: 1100px) {
  .rings-main { grid-template-columns: minmax(0, 1fr) clamp(190px, 22vw, 245px); }
  .rings-stage { min-width: calc(740px * var(--atlas-scale, 1)); }
}
@media (max-height: 800px) {
  .talent-members { margin-bottom: .15rem; padding-bottom: .22rem; }
  .talent-members .es-btn { min-height: 2rem; }
  .rings-toolbar { padding-block: .22rem; }
  .rings-stage { min-height: calc(var(--atlas-scale, 1) * clamp(280px, 42dvh, 336px)); }
  .rings-detail { padding-block: .65rem; }
  .atlas-insignia { width: 2.3rem; margin-bottom: .65rem; font-size: 1.18rem; }
  .rings-effect, .rings-stat, .rings-lock, .rings-preview { margin-block: .35rem; font-size: .82rem; line-height: 1.43; }
  .rings-comparison { padding-block: .35rem; margin-block: .35rem; }
  .rings-detail h4 { margin-block: .25rem .4rem; }
  .rings-footer { padding-block: .32rem; }
  .talent-actions { margin-top: .3rem; padding-top: .4rem; }
}
@media (max-width: 850px) {
  .rings-main { grid-template-columns: 1fr; }
  .rings-detail { border-left: 0; border-top: 1px solid var(--atlas-line); padding-inline-start: 0; }
  .atlas-insignia { display: none; }
}
</style>
