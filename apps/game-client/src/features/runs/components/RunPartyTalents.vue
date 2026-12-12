<script setup lang="ts">
import { computed, ref } from 'vue';
import { heroPortraitForDefinition } from '../../side-battle/heroPortraits';
import { useRunStore } from '../stores/runStore';
import type { RunTalentNodeDto, RunTalentSlotDto } from '../types/runTypes';
import { heroicNodes, ringCenter, ringPoint, ringRadius, slotLock, validDraft, visibleRings } from './talentRings';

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
const detail = computed<Focus | null>(() => {
  if (focus.value) return focus.value;
  return tree.value && !heroic.value ? { node: tree.value.innate, type: 'innate' } : null;
});
const currentRing = computed(() => hoveredRing.value ?? detail.value?.rank);
const rings = computed(() => tree.value?.rings ?? []);
const capstone = computed(() => tree.value?.capstone);
const heroicPath = computed(() => tree.value ? heroicNodes(tree.value) : []);
const classicCount = computed(() => rings.value.filter(ring => ring.some(slot => selected.value.has(slot.talent.key))).length);
const centerTalent = computed(() => heroic.value ? capstone.value : tree.value?.innate);
const activeRings = computed(() => heroic.value
  ? heroicPath.value.map((talent): RunTalentSlotDto[] => [{ talent, family: 'Héroïque', requires: [] }])
  : rings.value);
const hasFinal = computed(() => !!capstone.value && selected.value.has(capstone.value.key));

const starPositions = computed(() => Array.from({ length: visibleRings }, (_, rank) => {
  const row = activeRings.value[rank] ?? [];
  const count = heroic.value ? Math.max(1, row.length) : Math.max(3, row.length);
  return Array.from({ length: count }, (_, index) => {
    const slot = row[index];
    const point = ringPoint(rank, index, count);
    return { ...point, slot, rank, index, color: heroic.value ? 3 : index % 3 };
  });
}));
const litPath = computed(() => [ringCenter, ...starPositions.value.flatMap(row =>
  row.filter(point => point.slot && selected.value.has(point.slot.talent.key)).map(({ x, y }) => ({ x, y }))
)].map(p => `${p.x},${p.y}`).join(' '));
const block = computed(() => {
  const item = detail.value;
  if (!item || item.type === 'innate' || selected.value.has(item.node.key)) return null;
  if (item.type === 'classic') return slotLock(rings.value, selected.value, item.rank!, item.slot!);
  if (item.type === 'final') return classicCount.value === rings.value.length
    ? null : `Équipe un talent sur chacun des ${rings.value.length} anneaux classiques jouables.`;
  if (!hasFinal.value) return `Requiert le talent final : ${capstone.value?.name ?? 'non disponible'}.`;
  const previous = heroicPath.value[(item.rank ?? 0) - 1];
  return previous && !selected.value.has(previous.key) ? `Requiert ${previous.name}.` : null;
});
const detailLabel = computed(() => {
  const item = detail.value;
  if (!item) return '';
  if (item.type === 'innate') return 'Talent inné · Toujours actif';
  if (item.type === 'final') return 'Talent final';
  return `${item.type === 'heroic' ? 'Héroïque' : 'Classique'} · Anneau ${(item.rank ?? 0) + 1}`;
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

function selectMember(id: string) {
  requestedMember.value = id;
  heroic.value = false;
  hoveredRing.value = null;
  focus.value = null;
  alert.value = null;
  notice.value = null;
}

function switchMode(value: boolean) {
  heroic.value = value;
  hoveredRing.value = null;
  const first = heroicPath.value[0];
  focus.value = value && first ? { node: first, type: 'heroic', rank: 0 } : null;
}

function inspectCenter() {
  focus.value = heroic.value && capstone.value ? { node: capstone.value, type: 'final' } : null;
}

function inspectSlot(slot: RunTalentSlotDto, rank: number) {
  focus.value = { node: slot.talent, slot, rank, type: heroic.value ? 'heroic' : 'classic' };
}

function inspectRing(rank: number) {
  const row = activeRings.value[rank];
  const slot = row?.find(entry => selected.value.has(entry.talent.key)) ?? row?.[0];
  if (slot) inspectSlot(slot, rank);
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
      <div class="rings-shell" :class="{ 'rings-shell--heroic': heroic }">
        <header class="rings-header">
          <div><p class="rings-eyebrow">Constellation · {{ member?.displayName }}</p><h3>Les Anneaux du Palais</h3></div>
          <div class="rings-tabs" role="group" aria-label="Constellation">
            <button type="button" :aria-pressed="!heroic" @click="switchMode(false)">Classique</button>
            <button type="button" :aria-pressed="heroic" @click="switchMode(true)">Héroïque</button>
          </div>
        </header>

        <div class="rings-main">
          <aside class="rings-index" aria-label="Anneaux">
            <p class="rings-eyebrow">{{ heroic ? 'Progression héroïque' : 'Anneaux équipés' }}</p>
            <strong>{{ heroic ? heroicPath.filter(node => selected.has(node.key)).length : classicCount }}
              / {{ heroic ? heroicPath.length : rings.length }}</strong>
            <div class="rings-index-list">
              <button v-for="(row, rank) in starPositions" :key="rank" type="button"
                :aria-label="`Anneau ${rank + 1}${activeRings[rank]?.length ? '' : ', emplacement libre'}`"
                :disabled="!activeRings[rank]?.length" :aria-pressed="currentRing === rank"
                :class="{ 'ring-filled': row.some(point => point.slot && selected.has(point.slot.talent.key)) }"
                @click="inspectRing(rank)" @mouseenter="hoveredRing = rank" @mouseleave="hoveredRing = null">
                {{ String(rank + 1).padStart(2, '0') }}
              </button>
            </div>
            <button v-if="capstone && !heroic" type="button" class="rings-final"
              :data-talent-star="capstone.key" :data-state="talentState(capstone.key)"
              :aria-pressed="detail?.node.key === capstone.key"
              @click="focus = { node: capstone, type: 'final' }">
              <span>Talent final</span>{{ capstone.name }}
            </button>
          </aside>

          <div class="rings-stage" aria-label="Carte des talents">
            <svg viewBox="0 0 600 500" aria-hidden="true">
              <path d="M66 250h468M300 16v468M134 84l332 332m0-332L134 416" class="rings-axis" />
              <circle v-for="(_, i) in starPositions" :key="i" :cx="ringCenter.x" :cy="ringCenter.y"
                :r="ringRadius(i)" class="rings-orbit" :class="{ 'rings-orbit--empty': !activeRings[i]?.length, 'rings-orbit--current': i === currentRing }" />
              <polyline :points="litPath" class="rings-path" />
            </svg>
            <button v-if="centerTalent" type="button" class="rings-center" :data-talent-innate="!heroic ? '' : undefined"
              :aria-label="`${heroic ? 'Talent final' : 'Talent inné'} : ${centerTalent.name}`" @click="inspectCenter">
              <img v-if="portrait" :src="portrait" alt="" /><span v-else aria-hidden="true">✦</span>
            </button>
            <template v-for="(row, rank) in starPositions" :key="rank">
              <template v-for="point in row" :key="point.index">
                <button v-if="point.slot" type="button" class="rings-star" :class="`rings-star--${point.color}`"
                  :style="{ left: `${point.x / 6}%`, top: `${point.y / 5}%` }" :data-talent-star="point.slot.talent.key"
                  :data-state="talentState(point.slot.talent.key)" :aria-pressed="detail?.node.key === point.slot.talent.key"
                  :aria-label="`Anneau ${rank + 1} : ${point.slot.talent.name}`" :title="point.slot.talent.name"
                  @mouseenter="hoveredRing = rank" @mouseleave="hoveredRing = null"
                  @click="inspectSlot(point.slot, rank)">
                  <span aria-hidden="true">{{ heroic ? '✦' : ['◇', '✧', '◈'][point.color] }}</span>
                </button>
                <span v-else class="rings-slot" data-talent-empty-slot aria-hidden="true"
                  :style="{ left: `${point.x / 6}%`, top: `${point.y / 5}%` }" />
              </template>
            </template>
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
                  {{ displacedCount === 1 ? 'talent dépendant ou situé au-delà d’un anneau vide.' : 'talents dépendants ou situés au-delà d’un anneau vide.' }}</p>
                <p v-if="selected.has(detail.node.key)" class="rings-eyebrow">
                  {{ equipped.has(detail.node.key) ? 'Équipé' : 'À appliquer' }}
                </p>
                <p v-else-if="equipped.has(detail.node.key)" class="rings-eyebrow">À retirer</p>
                <button type="button" class="rings-equip" data-talent-equip :disabled="disabled || !!block" @click="equip">
                  {{ selected.has(detail.node.key) ? 'Retirer ce talent' : chosenOnRing ? 'Remplacer sur cet anneau' : 'Équiper ce talent' }}
                </button>
                <p v-if="pointsAfterEdit !== null && pointsAfterEdit !== selection.length" class="rings-preview">
                  Niveau prévu : {{ pointsAfterEdit + 1 }} · +{{ pointsAfterEdit * 10 }} % aux caractéristiques
                </p>
              </template>
            </template>
            <template v-else><p class="rings-eyebrow">Héroïque</p><h4>Aucun talent héroïque</h4>
              <p class="rings-effect">Ce personnage ne dispose pas encore de talents héroïques.</p></template>
          </aside>
        </div>

        <footer class="rings-footer">
          <span>{{ heroic ? 'Le talent final ouvre la progression héroïque.' : 'Un talent par anneau. Mélange les effets, pas les prérequis.' }}</span>
          <span><i aria-hidden="true" /> Cercle vide : emplacement réservé</span>
        </footer>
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
.rings-tabs button, .rings-index button, .rings-equip { color: inherit; background: #182c2b; border: 1px solid var(--line); border-radius: 6px; cursor: pointer; font: 650 .77rem/1.25 system-ui; padding: .4rem .59rem; }
.rings-tabs [aria-pressed=true], .rings-index [aria-pressed=true] { background: #36493e; border-color: var(--gold); }
.rings-main { display: grid; grid-template-columns: minmax(94px, 13%) minmax(0, 1fr) minmax(175px, 26%); align-items: stretch; min-width: 0; }
.rings-index, .rings-detail { padding: .75rem; background: #10191b73; }
.rings-index { border-right: 1px solid var(--line); }
.rings-index > strong { display: block; margin: .25rem 0 .52rem; font: 400 1.25rem Georgia, serif; }
.rings-index-list { display: grid; grid-template-columns: repeat(2, 1fr); gap: .3rem; }
.rings-index-list button { padding: .28rem .12rem; }
.rings-index button:disabled { opacity: .46; cursor: default; border-style: dashed; }
.rings-index .ring-filled { color: #d3ffd9; }
.rings-index .rings-final { margin-top: .85rem; width: 100%; color: var(--gold); }
.rings-final span { display: block; color: var(--quiet); margin-bottom: .26rem; font-size: .65rem; }
.rings-final[data-state=equipped], .rings-final[data-state=draft] { border-color: var(--gold); }
.rings-stage { width: min(100%, 56vh); aspect-ratio: 6 / 5; align-self: center; justify-self: center; position: relative; isolation: isolate;
  background: radial-gradient(ellipse at center, #284b43 0%, #142d32 48%, #122023 78%, #101a1c 100%); }
.rings-shell--heroic .rings-stage { background: radial-gradient(ellipse at center, #5b3329 0%, #32262e 49%, #1c1c23 89%); }
.rings-stage svg { position: absolute; inset: 0; width: 100%; height: 100%; }
.rings-axis, .rings-orbit { fill: none; stroke: #ceb88767; stroke-width: .8; }
.rings-axis { stroke-dasharray: 2 7; opacity: .58; }
.rings-orbit--empty { stroke-dasharray: 2 5; opacity: .62; }
.rings-orbit--current { stroke: var(--gold); stroke-width: 1.3; opacity: 1; }
.rings-path { fill: none; stroke: var(--gold); stroke-width: 1.7; stroke-linecap: round; opacity: .85; }
.rings-center, .rings-star, .rings-slot { position: absolute; transform: translate(-50%, -50%); border-radius: 50%; display: grid; place-items: center; padding: 0; }
.rings-center { left: 50%; top: 50%; width: 16%; aspect-ratio: 1; color: var(--gold); border: 2px solid currentColor; background: #1b3233; cursor: pointer; overflow: hidden; }
.rings-center img { width: 100%; height: 100%; object-fit: cover; }
.rings-star { --star: #b6edca; width: clamp(19px, 3.8%, 37px); aspect-ratio: 1; border: 1px solid var(--star); color: var(--star); background: #153135; font: 700 clamp(.70rem, 1.25vw, 1.04rem)/1 system-ui; cursor: pointer; }
.rings-star--1 { --star: #ecd295; }
.rings-star--2 { --star: #dcc2f7; }
.rings-star--3 { --star: #ffc78f; background: #392829; }
.rings-star[data-state=equipped] { background: var(--star); color: #142220; }
.rings-star[data-state=draft] { background: #294442; box-shadow: 0 0 0 2px var(--star), 0 0 12px var(--star); }
.rings-star[data-state=removed] { border-style: dashed; }
.rings-star:hover, .rings-star[aria-pressed=true] { outline: 1px solid #fff4d5; outline-offset: 3px; z-index: 1; }
.rings-slot, .rings-footer i { width: 10px; height: 10px; border: 1px dashed #c5bb96ba; background: #17292c; pointer-events: none; }
.rings-detail { min-width: 0; border-left: 1px solid var(--line); }
.rings-detail h4 { font: 500 clamp(1.12rem, 1.8vw, 1.55rem)/1.12 Georgia, serif; margin: .3rem 0 .6rem; }
.rings-effect, .rings-stat, .rings-lock, .rings-preview { font: .78rem/1.45 system-ui; margin: .5rem 0; overflow-wrap: anywhere; }
.rings-stat, .rings-preview { color: var(--quiet); }
.rings-lock { color: #ffd4aa; }
.rings-equip { width: 100%; color: #10251c; background: #c5e1b5; margin-top: .6rem; }
.rings-equip:disabled { opacity: .60; cursor: not-allowed; }
.rings-shell button:focus-visible { outline: 2px solid #fff0ba; outline-offset: 2px; z-index: 2; }
.rings-footer { display: flex; flex-wrap: wrap; gap: .35rem 1rem; justify-content: space-between; padding: .55rem .8rem; color: var(--quiet); border-top: 1px solid var(--line); font: .72rem/1.35 system-ui; }
.rings-footer i { display: inline-block; border-radius: 50%; vertical-align: middle; margin-right: .25rem; }
.talent-actions { background: #efdfb9; border: 1px solid #b19665; border-radius: 8px; margin-top: .65rem; padding: .6rem; }
.talent-actions--pending { position: sticky; bottom: 0; z-index: 3; }
.talent-actions p { margin: .4rem 0 0; font-size: .85rem; }
.talent-actions [role=alert] { color: #812c30; font-weight: 650; }
@container (max-width: 660px) {
  .rings-main { grid-template-columns: minmax(0, 1fr) minmax(155px, 34%); }
  .rings-index { grid-column: 1 / -1; display: flex; flex-wrap: wrap; align-items: center; gap: .45rem; border-right: 0; border-bottom: 1px solid var(--line); }
  .rings-index > strong { margin: 0; }
  .rings-index-list { display: flex; flex-wrap: wrap; }
  .rings-index-list button { min-width: 23px; }
  .rings-index .rings-final { width: auto; margin: 0; }
}
@container (max-width: 420px) {
  .rings-main { grid-template-columns: 1fr; }
  .rings-detail { border-left: 0; border-top: 1px solid var(--line); }
}
</style>
