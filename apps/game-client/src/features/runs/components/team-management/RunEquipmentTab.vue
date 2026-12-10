<script setup lang="ts">
import { itemRarityMeta } from '../../../../shared/theme/typeColors';
import { itemOriginLabel } from '../../../../shared/formatters/itemOrigin';
import { computed, onMounted, ref, watch } from 'vue';
import PalaceWardrobePortrait from './PalaceWardrobePortrait.vue';
import { itemsApi } from '../../../party/api/itemsApi';
import type { ItemDefinitionView } from '../../../party/types/itemTypes';
import { useRunStore } from '../../stores/runStore';
import type { RunItemDto, RunPartyMemberDto } from '../../types/runTypes';
import { allowedEquipmentPositions, equipmentPositions, useRunEquipmentMutation, type EquipmentPosition } from './runEquipment';

const props = defineProps<{ runId: string; member: RunPartyMemberDto; items: RunItemDto[] }>();
const store = useRunStore();
const { busy, error, change } = useRunEquipmentMutation();
const definitions = ref<ItemDefinitionView[]>([]);
const catalogError = ref(false);
const filter = ref('');
const selectedPosition = ref<EquipmentPosition>('Head');
const columns: EquipmentPosition[][] = [
  ['Head', 'Neck', 'Cape', 'Wrist', 'Hand'], ['Legs', 'Feet', 'Ring1', 'Relic', 'MainWeapon'],
];
const slotGlyph: Partial<Record<EquipmentPosition, string>> = {
  Head: 'M4 13v-2a8 8 0 0 1 16 0v7l-6 3v-6h-3l-2 4H4z M12 4v7h7',
  Neck: 'M3 5c0 6 3 10 9 10s9-4 9-10 M12 13l4 4-4 4-4-4z',
  Cape: 'M9 4h6l6 15-6-2-3 3-3-3-6 2z M9 4l3 5 3-5',
  Wrist: 'M3 10l5-6 13 9-5 7z M6 7l13 9 M9 14l4-5',
  Hand: 'M7 21l-4-7 2-2 3 3V6l2-1 1 8 1-10 2 1v9l2-8 2 1-1 8 2-5 2 1-2 8-3 3z',
  Legs: 'M5 4h14l2 17h-6l-3-9-3 9H3z M5 8h14',
  Feet: 'M6 4h7v8l4 4h4v4H3v-6l3-3z M3 17h12',
  Ring1: 'M7 9a7 7 0 1 0 10 0 M8 4h8l2 3-6 6-6-6z',
  Relic: 'M12 3l2 5 5 2-5 2-2 7-2-7-5-2 5-2z M4 17v4 M2 19h4',
  MainWeapon: 'M20 3l1 5-10 9-4-4L17 3z M5 11l8 8 M8 16l-5 5',
};

onMounted(async () => {
  try {
    definitions.value = (await itemsApi.listActive()).items;
  } catch {
    catalogError.value = true;
  }
});

const definitionsByKey = computed(() => new Map(definitions.value.map((item) => [item.key, item])));
const assignments = computed(() => [
  ...((store.currentRun?.id === props.runId
    ? store.currentRun.party?.members.find((member) => member.id === props.member.id)
    : props.member)?.equipmentLoadout ?? []),
]);
const extraSlots = computed(() => (Object.keys(equipmentPositions) as EquipmentPosition[]).filter(pos =>
  !columns.flat().includes(pos) && (assignments.value.some(entry => entry.position === pos)
    || options.value.some(option => option.positions.includes(pos)))));
const layout = computed(() => columns.map(side => side.map(pos => getSlot(pos))));
function getSlot(pos: EquipmentPosition) {
  const entry = assignments.value.find(item => item.position === pos);
  const definition = entry && definitionsByKey.value.get(entry.definitionKey);
  return { pos, entry, definition, rarity: itemRarityMeta(definition?.rarity) };
}
const shardCount = computed(() => props.items
  .filter(item => item.definitionKey === 'item.palace-forge-shard')
  .reduce((sum, item) => sum + item.quantity, 0));
const tierSuffixes = ['', '.uncommon', '.rare', '.epic', '.legendary'];
const tiers = ['Common', 'Uncommon', 'Rare', 'Epic', 'Legendary'];
const upgrades = computed(() => new Map(assignments.value.flatMap(entry => {
  const definition = definitionsByKey.value.get(entry.definitionKey);
  if (!definition || entry.isProfileItem || entry.origin?.kind !== 'Starter'
    || !definition.key.startsWith('item.palace-starter.')) return [];
  const tier = tiers.indexOf(definition.rarity ?? '');
  if (tier < 0 || tier >= tiers.length - 1) return [];
  const suffix = tierSuffixes[tier]!;
  if (suffix && !definition.key.endsWith(suffix)) return [];
  const family = suffix ? definition.key.slice(0, -suffix.length) : definition.key;
  const next = definitionsByKey.value.get(family + tierSuffixes[tier + 1]);
  return next ? [[entry.itemId, next] as const] : [];
})));
const options = computed(() => props.items.flatMap((item) => {
  const positions = allowedEquipmentPositions(definitionsByKey.value.get(item.definitionKey)?.allowedSlots);
  return positions.length ? [{ item, positions }] : [];
}));
const compatibleOptions = computed(() => options.value.filter(option => option.positions.includes(selectedPosition.value)));
const selected = computed(() => compatibleOptions.value.find(option => option.item.id === filter.value));
const locked = computed(() => store.shouldShowCombatScene);
const equipped = computed(() => getSlot(selectedPosition.value));
const nextTier = computed(() => equipped.value.entry && upgrades.value.get(equipped.value.entry.itemId));
watch(selectedPosition, () => { filter.value = ''; });

async function equip() {
  if (!selected.value || locked.value) return;
  if (await change(props.runId, props.member.id, selectedPosition.value, selected.value.item.id))
    filter.value = '';
}
</script>

<template>
  <section class="run-equipment" aria-label="Tenue permanente">
    <header class="run-equipment__header">
      <div><small>Vestiaire du Palais</small><h3>Tenue permanente</h3></div>
      <span class="run-equipment__reserve">◆ {{ shardCount }} éclat{{ shardCount === 1 ? '' : 's' }} de forge</span>
    </header>
    <div class="run-equipment__layout">
      <div class="run-equipment__stage">
        <svg class="run-equipment__hall" viewBox="0 0 640 410" preserveAspectRatio="xMidYMid slice" aria-hidden="true">
          <path d="M0 0H640V410H0Z" fill="#222739" />
          <path d="M0 0 227 91v172L0 336ZM640 0 413 91v172l227 73Z" fill="#3c3540" />
          <path d="M227 91H413V263H227Z" fill="#2a2a3d" />
          <path d="M276 264V157a44 44 0 0 1 88 0v107Z" fill="#202539" stroke="#a1855c" stroke-width="4" />
          <path d="M320 125v133m-35-100h70" stroke="#776142" opacity=".8" />
          <path d="M0 410V334l227-71h186l227 71v76Z" fill="#3f4856" />
          <path d="M292 263h56l138 147H154Z" fill="#743b52" stroke="#a78262" stroke-width="2" />
          <path d="M272 263h96m-113 6h130m-148 9h166m-192 13h218" stroke="#b09a81" opacity=".58" />
          <g v-for="(x, index) in [84, 199, 422, 536]" :key="x" :transform="`translate(${x} 0)`">
            <path :d="index === 0 || index === 3 ? 'M0 21h20v309H0Z' : 'M0 65h20v221H0Z'" fill="#b9a58b" />
            <path :d="index === 0 || index === 3 ? 'M4 23h3v302H4Z' : 'M4 65h3v213H4Z'" fill="#decaac" />
            <path :d="index === 0 || index === 3 ? 'M-6 309h32v22H-6Z' : 'M-5 273h30v14H-5Z'" fill="#897765" />
          </g>
          <g fill="#f3bf85" opacity=".8">
            <ellipse cx="149" cy="174" rx="3" ry="7" /><ellipse cx="491" cy="174" rx="3" ry="7" />
          </g>
        </svg>
        <div v-for="(side, index) in layout" :key="index" class="run-equipment__slots"
          :class="index === 0 ? 'run-equipment__slots--left' : 'run-equipment__slots--right'">
          <button v-for="slot in side" :key="slot.pos" type="button" class="run-equipment__slot"
            :data-equipment-slot="slot.pos" :aria-pressed="selectedPosition === slot.pos"
            :style="{ '--rarity': slot.entry ? slot.rarity.color : '#73655a' }"
            @click="selectedPosition = slot.pos">
            <svg class="run-equipment__icon" viewBox="0 0 24 24" aria-hidden="true">
              <path :d="slotGlyph[slot.pos]" fill="none" stroke="currentColor" stroke-width="1.5" stroke-linecap="round" stroke-linejoin="round" />
            </svg>
            <span><small>{{ equipmentPositions[slot.pos] }}</small>
              <strong>{{ slot.definition?.displayName ?? slot.entry?.definitionKey ?? 'Vide' }}</strong>
            </span>
          </button>
        </div>
        <div class="run-equipment__hero">
          <PalaceWardrobePortrait :definition-key="member.definitionKey" />
          <span>{{ member.displayName }}</span>
        </div>
        <nav v-if="extraSlots.length" aria-label="Autres emplacements" class="run-equipment__extras">
          <button v-for="pos in extraSlots" :key="pos" type="button" :aria-pressed="selectedPosition === pos"
            @click="selectedPosition = pos">{{ equipmentPositions[pos] }}</button>
        </nav>
      </div>
      <aside class="run-equipment__details" aria-label="Détail de l’emplacement">
        <small>{{ equipmentPositions[selectedPosition] }}</small>
        <h4>{{ equipped.definition?.displayName ?? equipped.entry?.definitionKey ?? 'Emplacement vide' }}</h4>
        <template v-if="equipped.entry">
          <div class="run-equipment__compare">
            <div class="run-equipment__tier" :style="{ '--rarity': equipped.rarity.color }">
              <small>Actuel · {{ equipped.rarity.label }}</small>
              <strong>{{ equipped.definition?.description ?? 'Caractéristiques indisponibles' }}</strong>
            </div>
            <div v-if="nextTier" class="run-equipment__tier" :style="{ '--rarity': itemRarityMeta(nextTier.rarity).color }">
              <small>Après · {{ itemRarityMeta(nextTier.rarity).label }}</small>
              <strong>{{ nextTier.description }}</strong>
            </div>
          </div>
          <small v-if="equipped.entry.isProfileItem">Équipement du profil</small>
          <small>Provenance : {{ itemOriginLabel(equipped.entry.origin) }}</small>
          <div class="run-equipment__actions">
            <button v-if="nextTier" type="button" class="run-equipment__upgrade" :disabled="busy || locked || !shardCount"
              @click="change(runId, member.id, equipped.entry.position, equipped.entry.itemId, equipped.entry.definitionKey)">Améliorer</button>
            <span v-if="nextTier">1 éclat</span>
            <button v-if="!equipped.entry.isProfileItem" type="button" :disabled="busy || locked"
              @click="change(runId, member.id, selectedPosition, null)">Retirer</button>
          </div>
        </template>
        <form class="run-equipment__form" @submit.prevent="equip">
          <h5>Équiper depuis la besace</h5>
          <p v-if="catalogError">Le catalogue est indisponible. Rouvre cet écran pour réessayer.</p>
          <p v-else-if="!compatibleOptions.length">Aucun objet compatible.</p>
          <template v-else>
            <label>Objet
              <select v-model="filter" :disabled="busy || locked">
                <option value="">Choisir un objet</option>
                <option v-for="option in compatibleOptions" :key="option.item.id" :value="option.item.id">{{ option.item.displayName }}</option>
              </select>
            </label>
            <p v-if="selected">{{ itemRarityMeta(selected.item.rarity).label }} · {{ selected.item.description }}</p>
            <small v-if="selected">Provenance : {{ itemOriginLabel(selected.item.origin) }}</small>
            <button type="submit" :disabled="!selected || busy || locked">Équiper</button>
          </template>
        </form>
        <p v-if="locked">L’équipement se change entre les combats.</p>
        <p v-if="error" role="alert">{{ error }}</p>
      </aside>
    </div>
  </section>
</template>

<style scoped>
.run-equipment { display:grid; gap:.9rem; color:#f8e9cd; background:#141822; border:1px solid #947249;
  border-radius: .65rem; padding: clamp(.6rem, 1.5vw, 1.15rem); font-size:.9rem; line-height:1.35; }
.run-equipment :is(h3,h4,h5,p) { margin:0; }
.run-equipment :is(h3,h4) { font-family:Georgia,serif; }
.run-equipment h3 { font-size:clamp(1.25rem,2vw,1.8rem); }
.run-equipment h4 { font-size:1.25rem; }
.run-equipment__header { display:flex; flex-wrap:wrap; gap:.5rem; justify-content:space-between; align-items:center;
  padding-bottom:.75rem; border-bottom:1px solid #725636; }
.run-equipment__header small { text-transform:uppercase; letter-spacing:.12em; color:#e4bd7d; }
.run-equipment__reserve { border:1px solid #8a6743; padding:.35rem .65rem; border-radius:.3rem; color:#b5e7ff; }
.run-equipment__layout { display:grid; grid-template-columns:minmax(0, 1.7fr) minmax(17rem, 1fr); gap:.8rem; }
.run-equipment__stage { display:grid; position:relative; isolation:isolate; min-width:0;
  grid-template-columns:minmax(0,1fr) minmax(5rem,1.05fr) minmax(0,1fr); gap:.35rem; padding:.55rem;
  background:linear-gradient(180deg,#10152399,#47273add),repeating-linear-gradient(90deg,#1d202c 0 11%,#685957 12% 15%,#292833 17% 23%);
  border:1px solid #6d5542; border-radius:.5rem; }
.run-equipment__hall { position:absolute; inset:0; z-index:-1; width:100%; height:100%; opacity:.78; border-radius:inherit; }
.run-equipment__hero { grid-column:2; grid-row:1; display:grid; align-content:center; text-align:center; min-width:0; font-family:Georgia,serif; }
.run-equipment__hero span { color:#ffe0a2; font-size:1rem; text-shadow:0 2px 6px #000; }
.run-equipment__slots { display:grid; gap:.4rem; align-content:center; grid-row:1; min-width:0; }
.run-equipment__slots--left { grid-column:1; } .run-equipment__slots--right { grid-column:3; }
.run-equipment__slot { display:flex; gap:.4rem; align-items:center; text-align:left; min-height:3.3rem; width:100%; min-width:0; }
.run-equipment button.run-equipment__slot { border-width:3px; }
.run-equipment__icon { color:#ecd3a5; flex:0 0 1.53rem; width:1.53rem; padding:.15rem; background:#282535; border-radius:.23rem; } .run-equipment__slot span { min-width:0; overflow-wrap:anywhere; }
.run-equipment__slot :is(strong,small) { display:block; } .run-equipment__slot small { color:#e0cba9; }
.run-equipment__slot[aria-pressed=true], .run-equipment__extras [aria-pressed=true] { outline:2px solid #f3cb83; outline-offset:1px; }
.run-equipment__details { min-width:0; border:1px solid #806242; padding:.85rem; border-radius:.5rem;
  display:grid; gap:.6rem; align-content:start; background:#1b202c; overflow-wrap:anywhere; }
.run-equipment__details > small { color:#ead3ac; }
.run-equipment__compare { display:grid; grid-template-columns:repeat(auto-fit,minmax(min(100%,7.3rem),1fr)); gap:.45rem; }
.run-equipment__tier { border:2px solid var(--rarity); border-radius:.3rem; padding:.45rem; display:grid; gap:.25rem; }
.run-equipment__tier small { color:var(--rarity); }
.run-equipment__actions, .run-equipment__extras { display:flex; flex-wrap:wrap; align-items:center; gap:.5rem; }
.run-equipment__extras { grid-column:1/-1; }
.run-equipment__form, .run-equipment__form label { display:grid; gap:.4rem; align-content:start; }
.run-equipment__form { border-top:1px solid #604b39; padding-top:.55rem; }
.run-equipment :is(select,button) { border-radius:.3rem; padding:.4rem; font:inherit; }
.run-equipment button { color:#fff0d6; background:#171a24; border:1px solid var(--rarity,#97764e); }
.run-equipment button:not(:disabled) { cursor:pointer; }
.run-equipment button:disabled { opacity:.55; }
.run-equipment :is(button,select):focus-visible { outline:2px solid #fbda8e; outline-offset:2px; }
.run-equipment button.run-equipment__upgrade { color:#241b0e; background:#eac484; font-weight:700; }
.run-equipment select { color:#fff0d6; background:#252a37; width:100%; }
@media (max-width: 860px) { .run-equipment__layout { grid-template-columns:1fr; } }
</style>
