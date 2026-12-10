<script setup lang="ts">
import { itemRarityMeta } from '../../../../shared/theme/typeColors';
import { itemOriginLabel } from '../../../../shared/formatters/itemOrigin';
import { computed, onMounted, ref } from 'vue';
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
const selectedPosition = ref<EquipmentPosition | ''>('');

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
].sort((a, b) => Number(a.isProfileItem) - Number(b.isProfileItem)));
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
const selected = computed(() => options.value.find((option) => option.item.id === filter.value));
const position = computed(() => selected.value?.positions.includes(selectedPosition.value as EquipmentPosition)
  ? selectedPosition.value : selected.value?.positions[0] ?? '');
const locked = computed(() => store.shouldShowCombatScene);
const equipped = computed(() => assignments.value.find((item) => item.position === position.value));

async function equip() {
  if (!selected.value || !position.value || locked.value) return;
  if (await change(props.runId, props.member.id, position.value, selected.value.item.id))
    filter.value = '';
}
</script>

<template>
  <section class="run-equipment" aria-label="Tenue permanente">
    <div>
      <h3>Tenue permanente</h3>
      <p>Cette tenue détermine les caractéristiques et les actions en combat. Les objets de la traversée ne sont pas ajoutés à la collection du profil.</p>
      <p v-if="upgrades.size || shardCount"><strong>{{ shardCount }} éclat{{ shardCount === 1 ? '' : 's' }} de forge</strong>
        · 1 éclat améliore une pièce du Palais d’un cran.</p>
    </div>
    <div class="run-equipment__layout">
      <div>
        <h4>Objets portés</h4>
        <p v-if="!assignments.length">Aucun objet équipé pour cette traversée.</p>
        <ul v-else class="run-equipment__list">
          <li v-for="entry in assignments" :key="entry.itemId">
            <div>
              <small>{{ equipmentPositions[entry.position as EquipmentPosition] ?? entry.position }}</small>
              <strong>{{ definitionsByKey.get(entry.definitionKey)?.displayName ?? entry.definitionKey }}</strong>
              <small v-if="definitionsByKey.get(entry.definitionKey)?.rarity" class="run-equipment__rarity"
                :style="{ color: itemRarityMeta(definitionsByKey.get(entry.definitionKey)?.rarity).color }">
                {{ itemRarityMeta(definitionsByKey.get(entry.definitionKey)?.rarity).label }}
              </small>
              <small v-if="definitionsByKey.get(entry.definitionKey)?.description">{{ definitionsByKey.get(entry.definitionKey)?.description }}</small>
              <small v-if="entry.isProfileItem">Équipement du profil</small>
              <small>Provenance : {{ itemOriginLabel(entry.origin) }}</small>
            </div>
            <div class="run-equipment__actions">
              <template v-if="upgrades.get(entry.itemId)">
                <small>Palier suivant : {{ itemRarityMeta(upgrades.get(entry.itemId)?.rarity).label }}
                  · {{ upgrades.get(entry.itemId)?.description }}</small>
                <button type="button" :disabled="busy || locked || !shardCount"
                  @click="change(runId, member.id, entry.position, entry.itemId, entry.definitionKey)">Améliorer</button>
              </template>
              <button v-if="!entry.isProfileItem" type="button" :disabled="busy || locked"
                @click="change(runId, member.id, entry.position, null)">Retirer</button>
            </div>
          </li>
        </ul>
      </div>
      <form class="run-equipment__form" @submit.prevent="equip">
        <h4>Équiper depuis la besace</h4>
        <p v-if="catalogError">Le catalogue est indisponible. Rouvre cet écran pour réessayer.</p>
        <p v-else-if="!options.length">Aucun équipement disponible dans la besace.</p>
        <template v-else>
          <label>Objet
            <select v-model="filter" :disabled="busy || locked">
              <option value="">Choisir un objet</option>
              <option v-for="option in options" :key="option.item.id" :value="option.item.id">{{ option.item.displayName }}</option>
            </select>
          </label>
          <label v-if="selected">Emplacement
            <select :value="position" :disabled="busy || locked"
              @change="selectedPosition = ($event.target as HTMLSelectElement).value as EquipmentPosition">
              <option v-for="slot in selected.positions" :key="slot" :value="slot">{{ equipmentPositions[slot] }}</option>
            </select>
          </label>
          <small v-if="selected" class="run-equipment__rarity"
            :style="{ color: itemRarityMeta(selected.item.rarity).color }">{{ itemRarityMeta(selected.item.rarity).label }}</small>
          <p v-if="selected">{{ selected.item.description }}</p>
          <p v-if="selected">Provenance : {{ itemOriginLabel(selected.item.origin) }}</p>
          <p v-if="equipped">{{ definitionsByKey.get(equipped.definitionKey)?.displayName ?? equipped.definitionKey }} sera remplacé.</p>
          <button type="submit" :disabled="!position || !selected || busy || locked">Équiper</button>
        </template>
      </form>
    </div>
    <p v-if="locked">L’équipement se change entre les combats.</p>
    <p v-if="error" role="alert">{{ error }}</p>
  </section>
</template>

<style scoped>
.run-equipment { display: grid; gap: 1rem; color: #242a24; font-size: .95rem; line-height: 1.5; }
.run-equipment :is(h3, h4, p, ul) { margin: 0; }
.run-equipment h3 { font-size: 1.15rem; }
.run-equipment h4 { margin-bottom: .35rem; }
.run-equipment__layout { display: grid; grid-template-columns: repeat(auto-fit, minmax(min(100%, 16rem), 1fr)); gap: 1rem; }
.run-equipment__list { list-style: none; padding: 0; }
.run-equipment__list li { display: flex; justify-content: space-between; align-items: start; gap: .75rem; padding: .5rem 0; border-bottom: 1px solid #554b3433; }
.run-equipment__list :is(small, strong) { display: block; }
.run-equipment__list small { font-size: .875rem; }
.run-equipment__rarity { background: #222630; border-radius: .2rem; padding: .05rem .3rem; width: fit-content; }
.run-equipment__actions { display: grid; gap: .3rem; justify-items: end; text-align: right; }
.run-equipment__form, .run-equipment__form label { display: grid; gap: .45rem; align-content: start; }
.run-equipment select, .run-equipment button { border-radius: .4rem; border: 1px solid #425647; padding: .45rem .7rem; font: inherit; }
.run-equipment select { background: #fffaf0; color: #242a24; width: 100%; }
.run-equipment button { background: #254432; color: #fffaf0; width: fit-content; }
.run-equipment button:disabled { opacity: .6; }
</style>
