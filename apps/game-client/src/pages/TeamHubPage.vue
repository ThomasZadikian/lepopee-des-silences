<script setup lang="ts">
import { computed, onMounted, ref, watch } from 'vue';
import { useRouter } from 'vue-router';

import LivingWalls from '../shared/components/LivingWalls.vue';
import CharacterPicker from '../features/party/components/CharacterPicker.vue';
import TeamOverviewTab from '../features/runs/components/team-management/TeamOverviewTab.vue';
import CharacterStatsTab from '../features/runs/components/team-management/CharacterStatsTab.vue';
import RunAllyLoadout from '../features/runs/components/team-management/RunAllyLoadout.vue';
import TestGrimoire from '../features/runs/components/team-management/TestGrimoire.vue';
import GrimoireTab from '../features/runs/components/team-management/GrimoireTab.vue';
import ItemManagementTab from '../features/runs/components/team-management/ItemManagementTab.vue';
import PalaceWardrobePortrait from '../features/runs/components/team-management/PalaceWardrobePortrait.vue';
import RunEquipmentTab from '../features/runs/components/team-management/RunEquipmentTab.vue';
import BesacePanel from '../shared/components/BesacePanel.vue';
import { usePlayerStore } from '../features/party/stores/playerStore';
import { useRunStore } from '../features/runs/stores/runStore';
import type { RunItemDto } from '../features/runs/types/runTypes';

type TabKey = 'equipe' | 'statistiques' | 'grimoire' | 'equipement' | 'besace';

const props = defineProps<{
  embedded?: boolean;
  hideNavigation?: boolean;
  initialTab?: TabKey;
  allowTestSkills?: boolean;
}>();

const tabs: { key: TabKey; label: string }[] = [
  { key: 'equipe', label: 'Équipe' },
  { key: 'statistiques', label: 'Statistiques' },
  { key: 'grimoire', label: 'Grimoire' },
  { key: 'equipement', label: 'Équipement' },
  { key: 'besace', label: 'Besace' },
];

const router = useRouter();
const playerStore = usePlayerStore();
const runStore = useRunStore();

const activeTab = ref<TabKey>(props.initialTab ?? 'equipe');
watch(() => props.initialTab, (tab) => { if (tab) activeTab.value = tab; });

const characters = computed(() => {
  const roster = playerStore.profile?.characters ?? [];
  const party = runStore.currentRun?.party?.members;
  if (!party?.length) return roster;

  // Un compte peut posséder plusieurs personnages jouables, mais une run n'en engage
  // qu'un seul avec ses compagnons. Le snapshot de la run est la source de vérité : utiliser
  // le roster complet ici mélangeait les autres personnages du compte avec l'équipe active.
  const rosterById = new Map(roster.map((character) => [character.id, character]));
  return party
    .map((member) => rosterById.get(member.id))
    .filter((character): character is NonNullable<typeof character> => Boolean(character));
});
const needsCharacter = computed(() => activeTab.value === 'statistiques' || activeTab.value === 'grimoire' || activeTab.value === 'equipement');

const selectedCharacterId = ref<string | null>(null);
const runParty = computed(() => runStore.currentRun?.party?.members ?? []);
const selectedRunMember = computed(() =>
  runParty.value.find((member) => member.id === selectedCharacterId.value) ?? runParty.value[0] ?? null,
);
const selectedCharacter = computed(() => selectedRunMember.value
  ? characters.value.find((character) => character.id === selectedRunMember.value?.id) ?? null
  : characters.value.find((character) => character.id === selectedCharacterId.value) ?? characters.value[0] ?? null,
);

const runItems = computed<RunItemDto[]>(() => runStore.currentRun?.inventoryItems ?? []);
const runCapacity = computed(() => runStore.currentRun?.runItemCapacity ?? null);
const grimoireMode = ref<'permanent' | 'test'>('permanent');
const hasTestGrimoire = computed(() => Boolean(props.allowTestSkills && selectedRunMember.value));
watch(hasTestGrimoire, (available) => {
  if (!available) grimoireMode.value = 'permanent';
});
watch(activeTab, (tab) => {
  if (tab !== 'grimoire') grimoireMode.value = 'permanent';
});

onMounted(async () => {
  // Toujours rafraîchi à l'ouverture : un profil déjà en cache (visite précédente, autre
  // page) peut dater d'avant qu'un compagnon n'ait été recruté en cours de run — s'arrêter
  // au premier chargement laissait la liste des personnages figée sur son état d'alors.
  await playerStore.loadProfile();
  selectedCharacterId.value ??= characters.value[0]?.id ?? null;
});
</script>

<template>
  <main class="team-hub" :class="{ 'team-hub--embedded': props.embedded, 'carnet-page': !props.embedded }">
    <LivingWalls v-if="!props.embedded" />

    <div class="team-hub__content" :class="{ 'carnet-paper carnet-standalone': !props.embedded }">
      <button v-if="!props.embedded" class="team-hub__back" @click="router.back()">← sommaire</button>

      <h1 v-if="!hideNavigation" class="team-hub__title">Équipe</h1>

      <nav v-if="!hideNavigation" class="team-hub__tabs" aria-label="Sections de l'équipe">
        <button
          v-for="tab in tabs"
          :key="tab.key"
          type="button"
          class="team-hub__tab"
          :class="{ 'team-hub__tab--active': activeTab === tab.key }"
          :aria-current="activeTab === tab.key ? 'page' : undefined"
          @click="activeTab = tab.key"
        >
          {{ tab.label }}
        </button>
      </nav>

      <div v-if="needsCharacter && (selectedRunMember || characters.length > 1)" class="team-hub__context">
        <nav v-if="activeTab === 'equipement' && selectedRunMember" class="wardrobe-party" aria-label="Héros du vestiaire">
          <button v-for="member in runParty" :key="member.id" type="button"
            :aria-pressed="selectedRunMember.id === member.id" @click="selectedCharacterId = member.id">
            <PalaceWardrobePortrait :definition-key="member.definitionKey" compact />
            {{ member.displayName }}
          </button>
        </nav>
        <label v-else-if="selectedRunMember" class="team-hub__picker team-hub__picker--run">
          <span>Personnage de la traversée</span>
          <select class="grimoire-target" :value="selectedRunMember.id"
            @change="selectedCharacterId = ($event.target as HTMLSelectElement).value">
            <option v-for="member in runParty" :key="member.id" :value="member.id">{{ member.displayName }}</option>
          </select>
        </label>
        <CharacterPicker
          v-else
          v-model="selectedCharacterId"
          :characters="characters"
          class="team-hub__picker"
        />
        <nav v-if="activeTab === 'grimoire' && hasTestGrimoire" class="team-hub__scope-switch" aria-label="Mode du grimoire">
          <button type="button" :aria-pressed="grimoireMode === 'permanent'" @click="grimoireMode = 'permanent'">Sorts permanents</button>
          <button type="button" :aria-pressed="grimoireMode === 'test'" @click="grimoireMode = 'test'">Atelier de test</button>
        </nav>
      </div>

      <TestGrimoire v-if="activeTab === 'grimoire' && hasTestGrimoire && grimoireMode === 'test' && selectedRunMember"
        :key="selectedRunMember.id" :member="selectedRunMember" />
      <RunEquipmentTab v-else-if="activeTab === 'equipement' && selectedRunMember && runStore.currentRun"
        :key="selectedRunMember.id" :member="selectedRunMember" :run-id="runStore.currentRun.id" :items="runItems" />
      <RunAllyLoadout v-else-if="activeTab === 'statistiques' && selectedRunMember"
        :key="selectedRunMember.id" :member="selectedRunMember" section="statistiques" />
      <p v-else-if="playerStore.isLoading && !playerStore.profile && activeTab !== 'besace'" class="team-hub__status">Chargement…</p>
      <RunAllyLoadout v-else-if="needsCharacter && selectedRunMember && !selectedCharacter"
        :key="selectedRunMember.id" :member="selectedRunMember"
        :section="activeTab === 'grimoire' ? activeTab : 'statistiques'" />
      <p v-else-if="needsCharacter && !selectedCharacter" class="team-hub__status">Aucun personnage disponible.</p>
      <p v-else-if="activeTab === 'equipe' && !characters.length" class="team-hub__status">Aucun personnage disponible.</p>

      <TeamOverviewTab v-else-if="activeTab === 'equipe'" :characters="characters" />
      <CharacterStatsTab v-else-if="activeTab === 'statistiques'" :character="selectedCharacter!" :key="selectedCharacter!.id" />
      <GrimoireTab v-else-if="activeTab === 'grimoire'" :character="selectedCharacter!" :key="selectedCharacter!.id" />
      <ItemManagementTab v-else-if="activeTab === 'equipement'" :character="selectedCharacter!" :key="selectedCharacter!.id" />

      <template v-else-if="activeTab === 'besace'">
        <p v-if="!runStore.currentRun" class="team-hub__status">Aucune run active.</p>
        <BesacePanel v-else :items="runItems" :run-id="runStore.currentRun.id" :capacity="runCapacity" />
      </template>
    </div>
  </main>
</template>

<style scoped>
.wardrobe-party { display:flex; flex-wrap:wrap; gap:.4rem; }
.wardrobe-party button { display:flex; align-items:center; gap:.35rem; text-align:left; padding:.22rem .55rem;
  border:1px solid #9a794f; border-radius:.35rem; color:#ffe6bb; background:#242637; font:inherit; cursor:pointer; }
.wardrobe-party button[aria-pressed=true] { background:#433141; border-color:#d6a959; box-shadow:inset 0 0 0 1px #d6a959; }

.team-hub__context {
  display: flex;
  justify-content: space-between;
  align-items: center;
  flex-wrap: wrap;
  gap: .75rem 1.25rem;
  padding: .8rem 1rem;
  margin-bottom: 1.05rem;
  border: 1px solid var(--line);
  border-radius: 7px;
  background: var(--panel-2);
}
.team-hub__picker--run { display: flex; align-items: center; gap: .45rem .85rem; flex-wrap: wrap; font-size: .9rem; font-weight: 650; color: var(--ink); }
.grimoire-target {
  width: clamp(10rem, 19vw, 16rem);
  max-width: 100%;
  min-height: 2.45rem;
  font: 600 1rem/1.2 var(--font);
  padding: .4rem .8rem;
  color: var(--ink);
  background: var(--panel);
  border: 1px solid var(--line);
  border-radius: .3rem;
}
.team-hub__scope-switch {
  display: flex;
  flex-wrap: wrap;
  gap: .45rem;
}
.team-hub__scope-switch button {
  min-height: 2.45rem;
  padding: .35rem .85rem;
  border: 1px solid var(--line);
  border-radius: 5px;
  background: var(--panel);
  color: var(--ink);
  font: 650 .9rem/1.2 var(--font);
  cursor: pointer;
}
.team-hub__scope-switch button[aria-pressed='true'] { background: #254c3e; border-color: #254c3e; color: #fff1cd; }
.team-hub__scope-switch button:not([aria-pressed='true']):hover { border-color: var(--mint-dim); }
.team-hub__context :deep(.character-picker__chip) {
  min-height: 2.45rem;
  font: 600 .95rem/1.2 var(--font);
  padding: .45rem .8rem;
  border-radius: 5px;
  background: var(--panel);
}
.team-hub {
  position: relative;
  min-height: 100dvh;
  background: var(--void);
  color: var(--ink);
  font-family: var(--font);
}

.team-hub--embedded { min-height: 0; background: transparent; }

.team-hub__content {
  position: relative;
  z-index: 2;
  max-width: 1320px;
  margin: 0 auto;
  padding: 48px 40px 96px;
}

.team-hub--embedded .team-hub__content {
  padding: 0;
  max-width: none;
}

.team-hub__back {
  all: unset;
  cursor: pointer;
  display: block;
  margin-bottom: 24px;
  font-family: var(--font-mono);
  font-size: 11px;
  letter-spacing: 0.08em;
  color: var(--ink-4);
  transition: color .3s;
}
.team-hub__back:hover { color: var(--mint-dim); }

.team-hub__title {
  margin: 0 0 20px;
  font-family: var(--font-display);
  font-style: italic;
  font-weight: 400;
  font-size: 38px;
  color: var(--ink);
}

.team-hub--embedded .team-hub__title { margin-top: 0; }

.team-hub__tabs {
  display: flex;
  gap: 4px;
  margin-bottom: 24px;
  border-bottom: 1px solid var(--line-soft);
}

.team-hub__tab {
  all: unset;
  cursor: pointer;
  padding: 8px 14px;
  font-family: var(--font-mono);
  font-size: 11px;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  color: var(--ink-4);
  border-bottom: 2px solid transparent;
  transition: color .15s, border-color .15s;
}

.team-hub__tab:hover { color: var(--ink-2); }

.team-hub__tab--active {
  color: var(--mint-dim);
  border-color: var(--mint-dim);
}

.team-hub__picker { margin: 0; }

.team-hub__status {
  margin-top: 24px;
  font: .95rem/1.45 var(--font);
  color: var(--ink-3);
}
</style>
