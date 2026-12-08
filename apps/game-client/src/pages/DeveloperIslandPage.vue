<script setup lang="ts">
import CarnetSpread from '../shared/components/CarnetSpread.vue';
import { computed, onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';

import LivingWalls from '../shared/components/LivingWalls.vue';
import SessionMenu from '../features/account/components/SessionMenu.vue';
import { getTraversalAvailability, type TraversalAvailability } from '../features/runs/api/traversalAvailability';
import type { DeveloperTrainingScenario } from '../features/runs/types/runTypes';
import { useRunStore } from '../features/runs/stores/runStore';

const router = useRouter();
const runStore = useRunStore();
const error = computed(() => runStore.runActionError || runStore.error);
const isChecking = ref(true);
const confirmingReset = ref(false);
const availability = ref<TraversalAvailability | null>(null);
const trainingMode = computed(() => availability.value?.enabled === false
  && availability.value.developerTrainingEnabled === true);
const developerAccess = computed(() => availability.value?.enabled === true || trainingMode.value);
const scenario = ref<DeveloperTrainingScenario>('melee');
const talents = [
  { id: 'talent-interposition', name: 'Interposition', description: 'Le Porteur prend le rang de l’allié protégé.' },
  { id: 'talent-designation', name: 'Garde désignée', description: 'Choisis l’allié : −5 % de dégâts subis, +5 % sur la riposte.' },
  { id: 'talent-repli', name: 'Repli couvert', description: 'L’allié protégé recule d’un rang après l’impact.' },
] as const;
const selectedTalents = ref<DeveloperTrainingScenario | null>(null);
const launching = ref(false);

onMounted(async () => {
  try {
    availability.value = await getTraversalAvailability();
    if (developerAccess.value) await runStore.findDeveloperSandbox();
  } catch {
    availability.value = { enabled: false, message: 'Impossible de vérifier si les traversées sont ouvertes.' };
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
  if (runStore.currentRun && !confirmingReset.value) {
    confirmingReset.value = true;
    return;
  }

  launching.value = true;
  try {
    if (trainingMode.value) await runStore.resetDeveloperSandbox(selectedTalents.value ?? scenario.value);
    else await runStore.resetDeveloperSandbox();
    await openSandbox();
  } finally { launching.value = false; }
}
</script>

<template>
  <main class="developer-island-entry carnet-page">
    <LivingWalls veins motes />
    <SessionMenu />
    <CarnetSpread class="developer-island-carnet" kicker="Carnet du Pèlerin" title="Tests">
      <template #index>
        <div class="carnet-index__links">
          <RouterLink class="es-btn" :to="{ name: 'threshold' }">Au seuil du Palais</RouterLink>
        </div>
      </template>
      <section class="developer-island-entry__panel">
      <span class="developer-island-entry__kicker">Zone hors canon</span>
      <h1>Île des développeurs</h1>
      <p v-if="trainingMode">Combat isolé, sans équipement ni objet. Ce test n’accorde ni butin ni progression au compte.</p>
      <p v-else>La terrasse d’essai : rencontres, équipement et dialogue sur un vrai parcours à embranchements.</p>
      <p v-if="isChecking && !error">Recherche d’un environnement de test existant…</p>
      <p v-else-if="availability && !developerAccess" role="status">{{ availability.message }}</p>
      <p v-else-if="error" class="developer-island-entry__error" role="alert">{{ error }}</p>
      <template v-if="!isChecking && developerAccess && !error">
        <p v-if="runStore.currentRun">Une traversée d’essai est disponible.</p>
        <p v-else>Aucune traversée d’essai active pour ce compte.</p>
        <label v-if="trainingMode" class="developer-island-entry__scenario">
          <span>Attaque à tester</span>
          <select v-model="scenario" :disabled="launching || confirmingReset || !!selectedTalents">
            <option value="melee">Mêlée · épée, griffe et poing</option>
            <option value="ranged">Distance · flèche</option>
            <option value="magic">Magie · projection</option>
            <option value="area">Zone · balayage</option>
          </select>
        </label>
        <fieldset v-if="trainingMode" class="talent-row" :disabled="launching || confirmingReset">
          <legend>Arbre du Porteur · première ligne</legend>
          <p>◆ Contre-garde innée</p>
          <div class="talent-row__branches">
            <label v-for="talent in talents" :key="talent.id">
              <input v-model="selectedTalents" type="radio" name="talent" :value="talent.id" />
              <strong>{{ talent.name }}</strong>
              <small>{{ talent.description }}</small>
            </label>
          </div>
          <div class="talent-row__options">
            <label><input v-model="selectedTalents" type="radio" name="talent" value="talents-first-row" /> Les trois ensemble</label>
            <label><input v-model="selectedTalents" type="radio" name="talent" :value="null" /> Sans talent</label>
          </div>
          <small v-if="selectedTalents">Test en mêlée, sans déblocage sur le compte.</small>
        </fieldset>
        <div class="developer-island-entry__actions">
          <button
            v-if="runStore.currentRun"
            :disabled="launching"
            data-testid="resume-sandbox"
            type="button"
            @click="openSandbox"
          >
            Reprendre
          </button>
          <button data-testid="reset-sandbox" type="button" :disabled="launching" @click="resetSandbox">
            {{ launching ? 'Préparation…' : runStore.currentRun
              ? (confirmingReset ? 'Confirmer la réinitialisation' : trainingMode ? 'Remplacer le combat de test' : 'Réinitialiser')
              : trainingMode ? 'Démarrer un combat de test' : 'Créer l’environnement' }}
          </button>
          <button
            v-if="confirmingReset"
            type="button"
            class="developer-island-entry__cancel"
            @click="confirmingReset = false"
          >
            Annuler
          </button>
        </div>
      </template>
      </section>
    </CarnetSpread>
  </main>
</template>

<style scoped>
.developer-island-entry {
  min-height: 100vh;
  display: grid;
  place-items: center;
  position: relative;
  overflow: hidden;
  background: #080d12;
  color: var(--ink, #e7edf0);
}

.developer-island-entry__panel {
  position: relative;
  z-index: 1;
  width: min(560px, calc(100vw - 48px));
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

.developer-island-entry__scenario {
  display: grid;
  gap: 7px;
  max-width: 22rem;
  margin: 20px auto 0;
  text-align: left;
}
.developer-island-entry__scenario select {
  min-height: 42px;
  padding: 8px;
  font: inherit;
  color: inherit;
  background: #102324;
  border: 1px solid rgba(117, 220, 204, .4);
}
.developer-island-entry__scenario select:focus-visible {
  outline: 2px solid #75dccc;
  outline-offset: 3px;
}

.talent-row { margin: 20px 0 0; padding: 10px; border: 1px solid #75dcccc0; }
.talent-row legend, .talent-row p { color: #b6eee4; font-weight: 700; }
.talent-row p { margin: 0 0 12px; }
.talent-row__branches { display: grid; grid-template-columns: repeat(3, 1fr); gap: 7px; }
.talent-row__branches label { display: grid; gap: 4px; justify-items: center; padding: 6px; border: 1px solid #75dccc70; cursor: pointer; }
.talent-row__branches label:has(:checked) { background: #193937; border-color: #75dccc; }
.talent-row__options { display: flex; flex-wrap: wrap; justify-content: center; gap: 10px; margin: 8px 0; }
.talent-row small { line-height: 1.3; }
.developer-island-entry__actions {
  display: flex;
  flex-wrap: wrap;
  justify-content: center;
  gap: 12px;
  margin-top: 28px;
}

.developer-island-entry__actions button {
  padding: 10px 18px;
  border: 1px solid rgba(117, 220, 204, .55);
  background: rgba(117, 220, 204, .12);
  color: inherit;
  cursor: pointer;
  text-decoration: none;
}

.developer-island-entry__actions .developer-island-entry__cancel {
  border-color: rgba(231, 237, 240, .28);
  background: transparent;
}
</style>
