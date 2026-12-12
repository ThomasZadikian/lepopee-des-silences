<script setup lang="ts">
import CarnetSpread from '../shared/components/CarnetSpread.vue';
import { computed, onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';

import LivingWalls from '../shared/components/LivingWalls.vue';
import PorteurTalentTree from '../features/porteur-talents/PorteurTalentTree.vue';
import { isDevToolsEnabled } from '../features/devtools/utils/isDevToolsEnabled';
import { runApi } from '../features/runs/api/runApi';
import { getAccessToken } from '../features/account/authSession';
import { playerApi } from '../shared/api/playerApi';
import SessionMenu from '../features/account/components/SessionMenu.vue';
import { getTraversalAvailability, type TraversalAvailability } from '../features/runs/api/traversalAvailability';
import { unwrapRunResponse } from '../features/runs/types/runTypes';
import type { DeveloperTrainingEnemy, DeveloperTrainingSetup, DummyLevel, TrainingRarity, WorkshopEnemyKind, WorkshopEnemyBranch } from '../features/runs/types/runTypes';
import { useRunStore } from '../features/runs/stores/runStore';

const props = defineProps<{ sourceRunId?: string }>();
const router = useRouter();
const runStore = useRunStore();
const error = computed(() => runStore.runActionError || runStore.error);
const isChecking = ref(true);
const confirmingReset = ref(false);
const availability = ref<TraversalAvailability | null>(null);
const sourceReady = ref(false);
const sourceError = ref<string | null>(null);
const linked = computed(() => props.sourceRunId !== undefined);
const existingSandbox = computed(() => linked.value ? null : runStore.currentRun);
const trainingMode = computed(() => availability.value?.developerTrainingEnabled === true);
const developerAccess = computed(() => linked.value ? sourceReady.value : availability.value?.enabled === true || trainingMode.value);
const selectedTalents = ref<DeveloperTrainingSetup['heroTalent']>(null);
const heroicRank = ref(1);
const talentTree = ref<InstanceType<typeof PorteurTalentTree> | null>(null);
const launching = ref(false);
const editingLocked = computed(() => launching.value || confirmingReset.value);
const reinforcedParty = ref(false);
const enemyCount = ref(1);
const dummyLevels: DummyLevel[] = [1, 2, 3, 4, 5, 6, 7];
const rarities: Array<{ value: TrainingRarity; label: string }> = [
  { value: 'Common', label: 'Commun' }, { value: 'Uncommon', label: 'Non commun' },
  { value: 'Rare', label: 'Rare' }, { value: 'Epic', label: 'Épique' },
  { value: 'Legendary', label: 'Légendaire' }, { value: 'Chromatic', label: 'Chromatique' },
];
const branches: Record<WorkshopEnemyKind, Array<{ value: WorkshopEnemyBranch; label: string }>> = {
  dummy: [{ value: 'effroi', label: 'Effroi' }, { value: 'rupture', label: 'Rupture' }, { value: 'deni', label: 'Déni' }],
  plateau: [{ value: 'service', label: 'Service en salle' }, { value: 'casse', label: 'Casse-service' },
    { value: 'interrompu', label: 'Service interrompu' }],
  sentinel: [{ value: 'bastion', label: 'Bastion' }, { value: 'sommation', label: 'Sommation' },
    { value: 'verdict', label: 'Verdict' }],
  boss: [],
};
const opponents = ref(Array.from({ length: 3 }, (): DeveloperTrainingEnemy =>
  ({ kind: 'dummy', level: 1, rarity: 'Common', branch: 'effroi' })));
function branchFor(enemy: DeveloperTrainingEnemy) {
  const choices = branches[enemy.kind];
  return choices.some(choice => choice.value === enemy.branch) ? enemy.branch : choices[0]?.value;
}
function setEnemyKind(enemy: DeveloperTrainingEnemy, kind: WorkshopEnemyKind) {
  enemy.kind = kind;
  enemy.branch = branchFor(enemy);
}
const activeOpponents = computed(() => opponents.value.slice(0, enemyCount.value));
const setup = computed<DeveloperTrainingSetup>(() => ({
  heroTalent: linked.value ? null : selectedTalents.value,
  ...(!linked.value && selectedTalents.value?.startsWith('talent-serment-') && heroicRank.value > 1 ? { heroicRank: heroicRank.value } : {}),
  reinforcedParty: !linked.value && reinforcedParty.value,
  enemies: activeOpponents.value.map(enemy => ({
    kind: enemy.kind, level: enemy.level, rarity: enemy.rarity,
    ...(enemy.kind !== 'boss' && enemy.level > 1 ? { branch: branchFor(enemy) } : {}),
  })),
}));
const resetLabel = computed(() => launching.value ? 'Préparation…' : existingSandbox.value
  ? (confirmingReset.value ? 'Confirmer la réinitialisation' : trainingMode.value ? 'Remplacer le combat de test' : 'Réinitialiser')
  : trainingMode.value ? 'Lancer le combat' : 'Créer l’environnement');

function setEnemyCount(count: number) {
  // Start newly added slots as dummies; a hidden boss must not reappear beside another boss.
  if (count < enemyCount.value)
    for (const opponent of opponents.value.slice(count)) setEnemyKind(opponent, 'dummy');
  enemyCount.value = count;
}

onMounted(async () => {
  try {
    availability.value = await getTraversalAvailability();
    if (linked.value) {
      const token = isDevToolsEnabled() ? getAccessToken() : null;
      if (!token || !trainingMode.value || !props.sourceRunId) {
        sourceError.value = 'Les DevTools doivent être actifs pour ouvrir l’atelier.';
        return;
      }
      const { role } = await playerApi.getAccount(token);
      if (token !== getAccessToken() || (role !== 'Developer' && role !== 'Administrator')) {
        sourceError.value = 'L’atelier est réservé aux développeurs.';
        return;
      }
      const current = runStore.currentRun?.id === props.sourceRunId ? runStore.currentRun
        : unwrapRunResponse(await runApi.getRun(props.sourceRunId));
      sourceReady.value = current.mode === 'Normal' && current.status === 'Active'
        && current.currentRoom.catalogRoomKey === 'room.halldentree' && current.currentRoom.state === 'Active'
        && !current.activeCombatId && !current.pendingRewardOfferId
        && !!current.party?.members[0] && !current.party.members[0].isDefeated;
      if (!sourceReady.value) sourceError.value = 'Ouvre l’atelier depuis le Hall, hors combat et hors événement.';
    } else if (developerAccess.value) await runStore.findDeveloperSandbox();
  } catch {
    availability.value = { enabled: false, message: 'Impossible de vérifier l’accès à l’atelier.' };
  } finally {
    isChecking.value = false;
  }
});

async function openSandbox() {
  if (!developerAccess.value) return;
  const runId = runStore.currentRun?.id;
  if (runId) await router.replace(`/run/${runId}`);
}

async function resetSandbox() {
  if (!developerAccess.value || launching.value) return;
  if (existingSandbox.value && !confirmingReset.value) {
    confirmingReset.value = true;
    return;
  }

  launching.value = true;
  try {
    if (props.sourceRunId) {
      const id = await runStore.startHallTraining(props.sourceRunId, setup.value);
      if (id) await router.replace({ name: 'run', params: { runId: id } });
      return;
    }
    if (trainingMode.value) await runStore.resetDeveloperSandbox(setup.value);
    else await runStore.resetDeveloperSandbox();
    if (!error.value) await openSandbox();
  } finally { launching.value = false; }
}
</script>

<template>
  <main class="developer-island-entry carnet-page">
    <LivingWalls veins motes />
    <SessionMenu />
    <CarnetSpread class="developer-island-carnet" kicker="Carnet du Pèlerin" title="Atelier de l’Île"
      description="Hors canon">
      <template #index>
        <nav class="carnet-index__links" aria-label="Île des développeurs">
          <RouterLink v-if="linked && sourceReady" class="es-btn"
            :to="{ name: 'run', params: { runId: sourceRunId } }">Retour au Hall</RouterLink>
          <RouterLink v-else class="es-btn" :to="{ name: 'threshold' }">Au seuil du Palais</RouterLink>
        </nav>
      </template>
      <section :class="{ 'developer-island-entry__panel': !trainingMode }">
        <header class="workshop-heading">
          <span class="developer-island-entry__kicker">Île des développeurs</span>
          <h1>{{ trainingMode ? 'Configurer un combat d’essai' : 'Île des développeurs' }}</h1>
          <p v-if="linked">Le combat reprend l’équipe du Hall telle qu’elle est : équipement, talents, PV et mana. Il ne rapporte rien et ne change pas la traversée.</p>
          <p v-else-if="trainingMode">Combat isolé, sans équipement, butin ni progression du compte.</p>
          <p v-else>La terrasse d’essai : rencontres, équipement et dialogue sur un vrai parcours à embranchements.</p>
        </header>
        <p v-if="isChecking && !error">Recherche d’un environnement de test existant…</p>
        <p v-else-if="availability && !developerAccess" role="status">{{ sourceError || availability.message }}</p>
        <p v-if="error" class="developer-island-entry__error" role="alert">{{ error }}</p>

        <template v-if="!isChecking && developerAccess">
          <form v-if="trainingMode" id="workshop-fight" class="workshop-form" @submit.prevent="resetSandbox">
            <section v-if="!linked" class="workshop-section" aria-labelledby="workshop-hero">
              <h2 id="workshop-hero">1. Le Porteur</h2>
              <details class="workshop-talents">
                <summary>Talents · {{ talentTree?.title ?? 'Contre-garde seule' }}</summary>
                <PorteurTalentTree ref="talentTree" v-model="selectedTalents" v-model:heroic-rank="heroicRank" :disabled="editingLocked" />
              </details>
              <label class="workshop-party">
                <input v-model="reinforcedParty" type="checkbox" :disabled="editingLocked" />
                Équipe renforcée <span>(Porteur : 220 PV de base au lieu de 100)</span>
              </label>
            </section>

            <section class="workshop-section" aria-labelledby="workshop-enemies">
              <div class="workshop-section-heading">
                <h2 id="workshop-enemies">{{ linked ? 'Les adversaires' : '2. Les ennemis' }}</h2>
                <label>Nombre
                  <select data-enemy-count :value="enemyCount" :disabled="editingLocked"
                    @change="setEnemyCount(Number(($event.target as HTMLSelectElement).value))">
                    <option v-for="count in 3" :key="count" :value="count">{{ count }}</option>
                  </select>
                </label>
              </div>
              <fieldset v-for="(enemy, index) in activeOpponents" :key="index" class="workshop-opponent"
                data-enemy-slot :disabled="editingLocked">
                <legend>Ennemi {{ index + 1 }}</legend>
                <label>Type
                  <select :value="enemy.kind" data-enemy-kind
                    @change="setEnemyKind(enemy, ($event.target as HTMLSelectElement).value as WorkshopEnemyKind)">
                    <option value="dummy">Mannequin</option>
                    <option value="plateau">Porteur de Plateau</option>
                    <option value="sentinel">Sentinelle du Seuil</option>
                    <option value="boss" :disabled="activeOpponents.some((unit, i) => i !== index && unit.kind === 'boss')">Grand mannequin (boss)</option>
                  </select>
                </label>
                <label>Niveau
                  <select v-model="enemy.level" data-enemy-level>
                    <option v-for="level in dummyLevels" :key="level" :value="level">{{ level }}</option>
                  </select>
                </label>
                <label>Rareté
                  <select v-model="enemy.rarity" data-enemy-rarity>
                    <option v-for="rarity in rarities" :key="rarity.value" :value="rarity.value">{{ rarity.label }}</option>
                  </select>
                </label>
                <label v-if="enemy.kind !== 'boss' && enemy.level > 1">Branche
                  <select v-model="enemy.branch" data-enemy-branch>
                    <option v-for="branch in branches[enemy.kind]" :key="branch.value" :value="branch.value">{{ branch.label }}</option>
                  </select>
                </label>
                <p v-else-if="enemy.kind === 'boss'" class="workshop-hint">Branche du boss</p>
              </fieldset>
              <p class="workshop-hint">Un boss maximum. Niveau 1 : inné seul. Niveau 7 : branche complète et talent final.</p>
            </section>
          </form>
          <p v-else-if="existingSandbox">Une traversée d’essai est disponible.</p>
          <p v-else>Aucune traversée d’essai active pour ce compte.</p>
          <footer class="developer-island-entry__actions">
            <p v-if="confirmingReset && trainingMode" class="workshop-hint">Seul le combat d’essai en cours sera remplacé.</p>
            <div class="island-actions">
              <button v-if="existingSandbox" :disabled="editingLocked"
                data-testid="resume-sandbox" type="button" @click="openSandbox">Reprendre</button>
              <button data-testid="reset-sandbox" class="island-primary" :disabled="launching"
                :type="trainingMode ? 'submit' : 'button'" :form="trainingMode ? 'workshop-fight' : undefined"
                @click.prevent="resetSandbox">{{ resetLabel }}</button>
              <button v-if="confirmingReset" :disabled="launching" type="button"
                @click="confirmingReset = false">Annuler</button>
            </div>
          </footer>
        </template>
      </section>
    </CarnetSpread>
  </main>
</template>

<style scoped>
.developer-island-entry {
  height: 100dvh;
  display: grid;
  align-items: safe center;
  justify-items: center;
  position: relative;
  overflow: hidden auto;
  background: #080d12;
  color: var(--ink, #e7edf0);
}

.developer-island-entry__panel {
  position: relative;
  z-index: 1;
  max-width: 38rem;
  margin-inline: auto;
  padding: 48px;
  text-align: center;
  border: 1px solid rgba(117, 220, 204, .35);
  background: rgba(9, 18, 24, .9);
  box-shadow: 0 24px 80px rgba(0, 0, 0, .45);
}

.developer-island-entry__kicker {
  color: #75dccc;
  font-size: .75rem;
  letter-spacing: .22em;
  text-transform: uppercase;
}

.developer-island-entry h1 { margin: 12px 0 18px; }
.developer-island-entry__error { color: #ff9b91; }

.developer-island-entry .developer-island-carnet { width: min(1120px, calc(100% - 4.5rem)); margin-block: 3.75rem 1.5rem;
  grid-template-columns: minmax(12rem, 21%) minmax(0, 1fr); align-self: center; position: relative; z-index: 1; }
.workshop-heading p, .workshop-hint { color: var(--ink-3); font-size: .84rem; }
.workshop-heading .developer-island-entry__kicker { color: var(--gold); }
.workshop-section { border-top: 1px solid var(--line); padding-block: .8rem; }
.workshop-section h2 { font-size: 1.08rem; margin: 0 0 .45rem; }
.workshop-talents { border: 1px solid var(--line); border-radius: 6px; padding: .5rem .65rem; }
.workshop-talents summary { cursor: pointer; font-weight: 650; }
.workshop-party { display: flex; flex-wrap: wrap; align-items: center; gap: .4rem; margin-top: .6rem; font-size: .82rem; }
.workshop-party span { color: var(--ink-3); }
.workshop-section-heading { display: flex; align-items: baseline; justify-content: space-between; gap: .7rem; }
.workshop-opponent { display: grid; grid-template-columns: minmax(8rem, 1.6fr) repeat(3, minmax(4.5rem, 1fr)); gap: .55rem;
  border: 1px solid var(--line); border-radius: 6px; padding: .45rem .65rem .65rem; margin: .4rem 0 0; min-width: 0; }
.workshop-opponent legend { font-size: .78rem; font-weight: 750; padding-inline: .35rem; }
.workshop-opponent label { display: grid; gap: .25rem; font-size: .79rem; min-width: 0; }
.workshop-form select { min-height: 34px; max-width: 100%; padding: .35rem; font: inherit; color: #302f25;
  background: #f9edcf; border: 1px solid var(--line); border-radius: 4px; }
.workshop-form :is(select, summary):focus-visible { outline: 2px solid #a68c54; outline-offset: 2px; }
.workshop-opponent p { align-self: end; margin: 0 0 .4rem; }
.workshop-hint { margin: .6rem 0 0; }
.island-actions { display: flex; flex-wrap: wrap; gap: 8px; }
.developer-island-entry__actions { display: flex; justify-content: flex-end; align-items: center; gap: .8rem; flex-wrap: wrap; margin-top: 14px; }
.island-actions button { padding: 9px 13px; font: 650 .82rem system-ui; border: 1px solid var(--line); border-radius: 6px;
  background: #f9edcf; color: #302f25; cursor: pointer; }
.island-actions .island-primary { background: #294536; color: #fff4dc; border-color: #294536; }
.island-actions button:focus-visible { outline: 2px solid #a68c54; outline-offset: 2px; }
.island-actions button:disabled { cursor: default; opacity: .65; }
@media (max-width: 760px) {
  .developer-island-entry .developer-island-carnet { width: calc(100% - 2rem); grid-template-columns: 1fr; }
  .developer-island-entry__panel { padding: 22px; }
  .workshop-opponent { grid-template-columns: repeat(2, minmax(0, 1fr)); }
}
</style>
