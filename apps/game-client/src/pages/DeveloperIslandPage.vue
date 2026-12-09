<script setup lang="ts">
import CarnetSpread from '../shared/components/CarnetSpread.vue';
import { computed, nextTick, onMounted, ref } from 'vue';
import { useRouter } from 'vue-router';

import LivingWalls from '../shared/components/LivingWalls.vue';
import PorteurTalentTree from '../features/porteur-talents/PorteurTalentTree.vue';
import SessionMenu from '../features/account/components/SessionMenu.vue';
import { getTraversalAvailability, type TraversalAvailability } from '../features/runs/api/traversalAvailability';
import type { DeveloperTrainingScenario, DummyBranch, DummyLevel } from '../features/runs/types/runTypes';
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
const scenario = ref<Extract<DeveloperTrainingScenario, 'melee' | 'ranged' | 'magic' | 'area' | 'grand-mannequin' | 'dummy-epic-deni-7'> | 'dummy'>('melee');
const dummyLevels = [1, 2, 3, 4, 5, 6, 7] as const;
const dummyLevel = ref<DummyLevel>(1);
const dummyBranch = ref<DummyBranch>('effroi');
const combatScenario = computed<DeveloperTrainingScenario>(() => scenario.value !== 'dummy'
  ? scenario.value
  : dummyLevel.value === 1 ? 'dummy-1' : `dummy-${dummyBranch.value}-${dummyLevel.value}`);

type IslandPage = 'combat' | 'talents';
const page = ref<IslandPage>('combat');
const heading = ref<HTMLHeadingElement | null>(null);
const islandPage = ref<HTMLElement | null>(null);
const selectedTalents = ref<Extract<DeveloperTrainingScenario, `talent-${string}`> | null>(null);
const launching = ref(false);

const showingTalents = computed(() => trainingMode.value && page.value === 'talents');
const resetLabel = computed(() => launching.value ? 'Préparation…' : runStore.currentRun
  ? (confirmingReset.value ? 'Confirmer la réinitialisation' : trainingMode.value ? 'Remplacer le combat de test' : 'Réinitialiser')
  : showingTalents.value ? 'Tester cette configuration' : trainingMode.value ? 'Démarrer un combat de test' : 'Créer l’environnement');

async function changePage(next: IslandPage) {
  if (launching.value || (next === 'talents' && !trainingMode.value) || page.value === next) return;
  confirmingReset.value = false;
  page.value = next;
  await nextTick();
  if (islandPage.value) islandPage.value.scrollTop = 0;
  heading.value?.focus({ preventScroll: true });
}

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
    if (trainingMode.value) await runStore.resetDeveloperSandbox(showingTalents.value ? selectedTalents.value ?? 'melee' : combatScenario.value);
    else await runStore.resetDeveloperSandbox();
    await openSandbox();
  } finally { launching.value = false; }
}
</script>

<template>
  <main ref="islandPage" class="developer-island-entry carnet-page">
    <LivingWalls veins motes />
    <SessionMenu />
    <CarnetSpread class="developer-island-carnet" kicker="Carnet du Pèlerin" title="Atelier de l’Île"
      description="Hors canon" :page-key="page">
      <template #index>
        <nav class="carnet-index__links" aria-label="Pages de l’Île des développeurs">
          <template v-if="trainingMode && !isChecking">
            <button type="button" class="island-link" :aria-current="page === 'combat' ? 'page' : undefined"
              :disabled="launching" data-island-page="combat" @click="changePage('combat')">Combat d’essai</button>
            <button type="button" class="island-link" :aria-current="page === 'talents' ? 'page' : undefined"
              :disabled="launching" data-island-page="talents" @click="changePage('talents')">Talents du Porteur</button>
          </template>
          <RouterLink class="es-btn" :to="{ name: 'threshold' }">Au seuil du Palais</RouterLink>
        </nav>
      </template>
      <section :class="{ 'developer-island-entry__panel': !showingTalents }">
        <header v-if="showingTalents" class="talent-page-heading">
          <span class="talent-page-kicker">Fiche de classe · 01</span>
          <h1 ref="heading" tabindex="-1" class="carnet-heading">Talents du Porteur</h1>
          <p>Choisis une seule branche. Ses cinq talents ouvrent l’accès à Frénésie.</p>
        </header>
        <template v-else>
          <span class="developer-island-entry__kicker">Zone hors canon</span>
          <h1 ref="heading" tabindex="-1">Île des développeurs</h1>
          <p v-if="trainingMode">Combat isolé, sans équipement ni objet. Ce test n’accorde ni butin ni progression au compte.</p>
          <p v-else>La terrasse d’essai : rencontres, équipement et dialogue sur un vrai parcours à embranchements.</p>
        </template>

        <p v-if="isChecking && !error">Recherche d’un environnement de test existant…</p>
        <p v-else-if="availability && !developerAccess" role="status">{{ availability.message }}</p>
        <p v-else-if="error" class="developer-island-entry__error" role="alert">{{ error }}</p>
        <template v-if="!isChecking && developerAccess && !error">
          <PorteurTalentTree v-if="showingTalents" v-model="selectedTalents" :disabled="launching || confirmingReset" />
          <template v-else>
            <p v-if="runStore.currentRun">Une traversée d’essai est disponible.</p>
            <p v-else>Aucune traversée d’essai active pour ce compte.</p>
            <label v-if="trainingMode" class="developer-island-entry__scenario">
              <span>Scénario à tester</span>
              <select v-model="scenario" :disabled="launching || confirmingReset">
                <option value="melee">Mêlée · épée, griffe et poing</option>
                <option value="ranged">Distance · flèche</option>
                <option value="magic">Magie · projection</option>
                <option value="area">Zone · balayage</option>
                <option value="dummy">Mannequin · arbre de talents</option>
                <option value="dummy-epic-deni-7">Mannequin · Épique niveau 7 (Déni)</option>
                <option value="grand-mannequin">Boss · Grand mannequin d’entraînement</option>
              </select>
            </label>
            <template v-if="trainingMode && scenario === 'dummy'">
              <label class="developer-island-entry__scenario">
                <span>Niveau du Mannequin</span>
                <select v-model="dummyLevel" data-dummy-level :disabled="launching || confirmingReset">
                  <option v-for="level in dummyLevels" :key="level" :value="level">{{ level }}</option>
                </select>
              </label>
              <label v-if="dummyLevel > 1" class="developer-island-entry__scenario">
                <span>Branche du Mannequin</span>
                <select v-model="dummyBranch" data-dummy-branch :disabled="launching || confirmingReset">
                  <option value="effroi">Effroi</option>
                  <option value="rupture">Rupture</option>
                  <option value="deni">Déni</option>
                </select>
              </label>
              <p v-if="dummyLevel === 1">Talent inné seul, aucune branche active.</p>
              <p v-else-if="dummyLevel === 7">Talent inné, cinq talents de la branche et talent final.</p>
              <p v-else>Talent inné + {{ dummyLevel - 1 }}/5 talents de la branche choisie.</p>
            </template>
          </template>
          <footer :class="showingTalents ? 'talent-page-footer' : 'developer-island-entry__actions'">
            <p v-if="showingTalents" class="talent-page-note">
              {{ confirmingReset ? 'Seul le combat d’essai en cours sera remplacé.' : 'Essai en mêlée, sans déblocage sur le compte.' }}
            </p>
            <div class="island-actions">
              <button v-if="runStore.currentRun" :disabled="launching || confirmingReset"
                data-testid="resume-sandbox" type="button" @click="openSandbox">Reprendre</button>
              <button data-testid="reset-sandbox" type="button" class="island-primary"
                :disabled="launching" @click="resetSandbox">{{ resetLabel }}</button>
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

.developer-island-entry .developer-island-carnet { width: min(1060px, calc(100% - 4.5rem)); margin-block: 3.75rem 1.5rem;
  grid-template-columns: minmax(13rem, 23%) minmax(0, 1fr); align-self: center; position: relative; z-index: 1; }
.island-link { padding: .58rem .7rem; border: 1px solid #d0af6c60; border-radius: 5px;
  background: #162a22; color: #f7e6bf; font: 650 .86rem system-ui; cursor: pointer; text-align: start; }
.island-link[aria-current] { color: #fff0ca; border-color: #e0bc79; background: #e1be8636; box-shadow: inset 3px 0 #e0bc79; }
.island-link:hover:not(:disabled) { border-color: #e0bc79; }
.talent-page-heading { margin: 0 0 14px; }
.talent-page-kicker { color: var(--gold); font: 750 .68rem/1 system-ui; letter-spacing: .15em; text-transform: uppercase; }
.talent-page-heading h1 { margin: .21em 0 .14em; }
.talent-page-heading ~ .developer-island-entry__error { color: var(--danger); }
.talent-page-heading p { margin: 0; color: var(--ink-3); font-size: .9rem; }
.talent-page-footer { display: flex; align-items: center; justify-content: space-between; gap: 10px; flex-wrap: wrap; padding-top: 12px; }
.talent-page-note { font-size: .79rem; color: var(--ink-3); margin: 0; }
.island-actions { display: flex; flex-wrap: wrap; gap: 8px; }
.developer-island-entry__actions { display: flex; justify-content: center; margin-top: 22px; }
.island-actions button { padding: 9px 13px; font: 650 .82rem system-ui; border: 1px solid var(--line); border-radius: 6px;
  background: #f9edcf; color: #302f25; cursor: pointer; }
.island-actions .island-primary { background: #294536; color: #fff4dc; border-color: #294536; }
.island-actions button:focus-visible { outline: 2px solid #a68c54; outline-offset: 2px; }
.island-actions button:disabled { cursor: default; opacity: .65; }
@media (max-width: 760px) {
  .developer-island-entry .developer-island-carnet { width: calc(100% - 2rem); grid-template-columns: 1fr; }
  .developer-island-entry__panel { padding: 22px; }
}
</style>
