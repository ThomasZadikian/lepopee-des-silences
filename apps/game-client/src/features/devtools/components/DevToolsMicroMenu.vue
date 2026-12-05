<script setup lang="ts">
import { ref } from 'vue';
import type { PlayerCharacterView } from '../../party/types/playerTypes';
import type { SkillDefinitionView } from '../../party/types/skillTypes';
import type { ItemDefinitionView } from '../../party/types/itemTypes';
import type { PalaceLawDefinitionView } from '../../palace-laws/types/lawTypes';
import type { CurseDefinitionView } from '../../palace-laws/types/curseTypes';
import type { TacticalCombatRuntimeDto } from '../../combat/types/combatContracts';
import type { DevToolsCombatRiskTier, DevToolsRunPsycheResponse, PalaceRoomStateKey, RoomClimateKey } from '../types/devToolsTypes';
import SkillsDevToolsWindow from '../windows/SkillsDevToolsWindow.vue';
import ItemsDevToolsWindow from '../windows/ItemsDevToolsWindow.vue';
import RunDevToolsWindow from '../windows/RunDevToolsWindow.vue';
import PartyDevToolsWindow from '../windows/PartyDevToolsWindow.vue';
import RoomDevToolsWindow from '../windows/RoomDevToolsWindow.vue';
import LawsDevToolsWindow from '../windows/LawsDevToolsWindow.vue';
import CursesDevToolsWindow from '../windows/CursesDevToolsWindow.vue';
import PsycheDevToolsWindow from '../windows/PsycheDevToolsWindow.vue';
import CombatDevToolsWindow from '../windows/CombatDevToolsWindow.vue';

const props = defineProps<{
  disabled: boolean;
  isLoading: boolean;
  characters: PlayerCharacterView[];
  allSkills: SkillDefinitionView[];
  allItems: ItemDefinitionView[];
  allLaws: PalaceLawDefinitionView[];
  allCurses: CurseDefinitionView[];
  psyche: DevToolsRunPsycheResponse | null;
  combat: TacticalCombatRuntimeDto | null;
}>();

const emit = defineEmits<{
  startCombatScenario: [riskTier: DevToolsCombatRiskTier];
  advanceRoom: [];
  advanceRooms: [count: number];
  forcePalaceState: [state: PalaceRoomStateKey];
  forceClimate: [climate: RoomClimateKey];
  activateLaw: [lawKey: string];
  clearLaws: [];
  activateCurse: [curseKey: string];
  clearCurses: [];
  addAlly: [companionNpcKey: string];
  removeAlly: [];
  addItem: [itemDefinitionKey: string, quantity: number];
  unlockSkill: [characterId: string, skillKey: string];
  refreshPsyche: [];
  killEnemies: [];
  killEnemy: [combatantId: string];
  setVitals: [combatantId: string, vitality: number, guard: number];
  applyStatus: [combatantId: string, statusKey: string, stacks: number, duration: number];
}>();

type WindowKey =
  | 'sorts' | 'objets' | 'run' | 'compagnons'
  | 'salle' | 'lois' | 'malediction' | 'psyche' | 'combat';

const entries: { key: WindowKey; label: string; code: string }[] = [
  { key: 'sorts', label: 'Sorts', code: 'SO' },
  { key: 'objets', label: 'Objets', code: 'OB' },
  { key: 'run', label: 'Run', code: 'RN' },
  { key: 'compagnons', label: 'Compagnons', code: 'CP' },
  { key: 'salle', label: 'Salle', code: 'SA' },
  { key: 'lois', label: 'Lois', code: 'LO' },
  { key: 'malediction', label: 'Malédictions', code: 'MA' },
  { key: 'psyche', label: 'Psyché', code: 'PS' },
  { key: 'combat', label: 'Combat', code: 'CO' },
];

const activeWindow = ref<WindowKey | null>(null);
</script>

<template>
  <nav class="devtools-micro-menu" aria-label="Menu devtools">
    <button
      v-for="entry in entries"
      :key="entry.key"
      type="button"
      class="devtools-micro-menu__btn"
      :class="{ 'devtools-micro-menu__btn--active': activeWindow === entry.key }"
      :title="entry.label"
      :aria-expanded="activeWindow === entry.key"
      @click="activeWindow = activeWindow === entry.key ? null : entry.key"
    >
      {{ entry.code }}
    </button>
  </nav>

  <section v-if="activeWindow" class="devtools-subpanel">
      <button class="devtools-subpanel__close" type="button" aria-label="Replier le panneau"
        @click="activeWindow = null">Replier</button>
      <SkillsDevToolsWindow
        v-if="activeWindow === 'sorts'"
        :disabled="props.disabled"
        :is-loading="props.isLoading"
        :characters="props.characters"
        :all-skills="props.allSkills"
        @unlock-skill="(characterId, skillKey) => emit('unlockSkill', characterId, skillKey)"
      />
      <ItemsDevToolsWindow
        v-else-if="activeWindow === 'objets'"
        :disabled="props.disabled"
        :is-loading="props.isLoading"
        :all-items="props.allItems"
        @add-item="(key, quantity) => emit('addItem', key, quantity)"
      />
      <RunDevToolsWindow
        v-else-if="activeWindow === 'run'"
        :disabled="props.disabled"
        :is-loading="props.isLoading"
        @advance-room="emit('advanceRoom')"
        @advance-rooms="(count) => emit('advanceRooms', count)"
      />
      <PartyDevToolsWindow
        v-else-if="activeWindow === 'compagnons'"
        :disabled="props.disabled"
        :is-loading="props.isLoading"
        @add-ally="(key) => emit('addAlly', key)"
        @remove-ally="emit('removeAlly')"
      />
      <RoomDevToolsWindow
        v-else-if="activeWindow === 'salle'"
        :disabled="props.disabled"
        :is-loading="props.isLoading"
        @force-palace-state="(state) => emit('forcePalaceState', state)"
        @force-climate="(climate) => emit('forceClimate', climate)"
      />
      <LawsDevToolsWindow
        v-else-if="activeWindow === 'lois'"
        :disabled="props.disabled"
        :is-loading="props.isLoading"
        :all-laws="props.allLaws"
        @activate-law="(key) => emit('activateLaw', key)"
        @clear-laws="emit('clearLaws')"
      />
      <CursesDevToolsWindow
        v-else-if="activeWindow === 'malediction'"
        :disabled="props.disabled"
        :is-loading="props.isLoading"
        :all-curses="props.allCurses"
        @activate-curse="(key) => emit('activateCurse', key)"
        @clear-curses="emit('clearCurses')"
      />
      <PsycheDevToolsWindow
        v-else-if="activeWindow === 'psyche'"
        :disabled="props.disabled"
        :is-loading="props.isLoading"
        :psyche="props.psyche"
        @refresh="emit('refreshPsyche')"
      />
      <CombatDevToolsWindow
        v-else-if="activeWindow === 'combat'"
        :disabled="props.disabled"
        :is-loading="props.isLoading"
        :combat="props.combat"
        @start-scenario="(riskTier) => emit('startCombatScenario', riskTier)"
        @kill-enemies="emit('killEnemies')"
        @kill-enemy="(combatantId) => emit('killEnemy', combatantId)"
        @set-vitals="(combatantId, vitality, guard) => emit('setVitals', combatantId, vitality, guard)"
        @apply-status="(combatantId, statusKey, stacks, duration) => emit('applyStatus', combatantId, statusKey, stacks, duration)"
      />
  </section>
</template>

<style scoped>
.devtools-micro-menu { display: flex; flex-wrap: wrap; gap: .3rem; }
.devtools-micro-menu__btn, .devtools-subpanel__close {
  border: 1px solid oklch(0.72 0.12 85 / .4);
  border-radius: 5px;
  padding: .4rem .5rem;
  background: #222331;
  color: #f3e7d2;
  cursor: pointer;
}
.devtools-micro-menu__btn--active { border-color: #ebbd7a; color: #ffdaab; }
.devtools-subpanel { padding: .75rem; border: 1px solid #49414b; border-radius: .5rem; }
.devtools-subpanel__close { margin-bottom: .5rem; }
.devtools-subpanel :deep(.devtools-inline-form) { display: flex; flex-wrap: wrap; align-items: end; gap: .45rem; }
.devtools-subpanel :deep(.devtools-catalog-grid) { display: grid; gap: .4rem; }
</style>
