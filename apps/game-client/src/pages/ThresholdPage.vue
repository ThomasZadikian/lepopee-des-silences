<script setup lang="ts">
import { defineAsyncComponent, computed, nextTick, onBeforeUnmount, onMounted, ref } from 'vue';

import { GAME_TITLE } from '../shared/config/branding';
import { useRoute, useRouter } from 'vue-router';

import TitleMusic from '../shared/components/TitleMusic.vue';
import SessionMenu from '../features/account/components/SessionMenu.vue';
import { clearSelectedCharacter, getSelectedCharacterId } from '../features/account/selectedCharacter';
import { getTraversalAvailability, type TraversalAvailability } from '../features/runs/api/traversalAvailability';
import { allowsPalaceCinematic } from '../features/infinite-way/motionPreference';
import RoomPassage from '../features/runs/components/RoomPassage.vue';
import { providePalaceDialogueHistory } from '../features/dialogue/dialogueHistory';
import { runLocation } from '../features/runs/runLocation';
import { useRunStore } from '../features/runs/stores/runStore';

// The temple placeholder is opt-in. The default exit still starts the current traversal.
const CampScene = defineAsyncComponent(() => import('../features/camp/CampScene.vue'));
const inCamp = ref(false);
const TemplePreview = defineAsyncComponent(() => import('../features/temple/TemplePreview.vue'));
const inTemplePreview = ref(false);
const prologueActive = computed(() => inCamp.value || inTemplePreview.value);
function enterRuins() {
  if (import.meta.env.VITE_TEMPLE_PREVIEW !== '1') return exitCamp(true);
  inCamp.value = false;
  inTemplePreview.value = true;
}
async function closeTemplePreview() {
  inTemplePreview.value = false;
  await nextTick();
  newTraversal.value?.focus();
}
const newTraversal = ref<HTMLButtonElement>();
async function exitCamp(enter: boolean) {
  inCamp.value = false;
  await nextTick();
  newTraversal.value?.focus();
  if (enter && active) beginTraversal();
}

const router   = useRouter();
const route = useRoute();
const runStore = useRunStore();

const resumableRun = computed(() => runStore.resumableRun);
const hasResumable = computed(() => Boolean(resumableRun.value));
const lifecycleError = computed(() => runStore.runActionError || runStore.error);

const availability = ref<TraversalAvailability | null>(null);
const traversalsEnabled = computed(() => availability.value?.enabled === true);

onMounted(async () => {
  if (!getSelectedCharacterId()) return;
  if (route.query.decouvrir === '1') {
    showingTraversal.value = true;
    await nextTick();
    title.value?.focus();
  }
  try {
    availability.value = await getTraversalAvailability();
  } catch {
    availability.value = { enabled: false, message: 'Impossible de vérifier si les traversées sont ouvertes.' };
  }
  if (traversalsEnabled.value) await runStore.loadResumableRun();
});

const showingTraversal = ref(false);
const title = ref<HTMLHeadingElement | null>(null);
const discoverEntry = ref<HTMLButtonElement | null>(null);

async function chooseDiscovery() {
  if (!getSelectedCharacterId()) {
    await router.push({ name: 'character-selection', query: { decouvrir: '1' } });
    return;
  }
  showingTraversal.value = true;
  await nextTick();
  title.value?.focus();
}

async function returnToTitle() {
  showingTraversal.value = false;
  if (route.query.decouvrir === '1') await router.replace({ name: 'threshold' });
  await nextTick();
  discoverEntry.value?.focus();
}

const showConfirm = ref(false);
const isTransitioning = ref(false);
const transitionLabel = ref('');
const openingRunId = ref<string | null>(null);
providePalaceDialogueHistory(openingRunId, computed(() => runStore.currentRun?.party?.members[0]?.displayName));
let active = true;
onBeforeUnmount(() => { active = false; });
function startTransition(label: string) {
  transitionLabel.value = label;
  isTransitioning.value = true;
}

async function resumeRun() {
  const run = resumableRun.value;
  if (!traversalsEnabled.value || !run || isTransitioning.value) return;
  startTransition('Vous reprenez votre traversée…');
  try {
    await runStore.loadRun(run.id);
    const loaded = runStore.currentRun;
    if (active && !runStore.error && loaded?.id === run.id) await router.push(runLocation(loaded));
  } finally {
    isTransitioning.value = false;
  }
}

async function finishOpening() {
  const runId = openingRunId.value;
  if (!runId) return;
  openingRunId.value = null;
  try {
    const started = runStore.currentRun;
    if (active && started?.id === runId) await router.push(runLocation(started));
  } finally {
    isTransitioning.value = false;
  }
}

async function startRun() {
  startTransition('Vous franchissez le seuil…');
  try {
    await runStore.startRun();
    const started = runStore.currentRun;
    if (!active || !started || runStore.error) return;
    if (allowsPalaceCinematic()) {
      openingRunId.value = started.id;
    } else {
      await router.push(runLocation(started));
    }
  } finally {
    if (!openingRunId.value) isTransitioning.value = false;
  }
}

function onClickReprendre() {
  if (hasResumable.value) return resumeRun();
}

function onClickNouvelle() {
  if (traversalsEnabled.value && !isTransitioning.value) inCamp.value = true;
}

function beginTraversal() {
  if (!traversalsEnabled.value || isTransitioning.value) return;
  if (hasResumable.value) {
    showConfirm.value = true;
    return;
  }
  return startRun();
}

async function changeCharacter() {
  clearSelectedCharacter();
  await router.push({ name: 'character-selection' });
}

async function confirmAbandon() {
  if (!traversalsEnabled.value || isTransitioning.value) return;
  showConfirm.value = false;
  startTransition('Le Palais referme l’ancienne traversée…');
  const abandoned = await runStore.abandonResumableRun();
  if (!abandoned) {
    isTransitioning.value = false;
    return;
  }

  if (active) await startRun();
}

</script>

<template>
  <main class="threshold-screen nocturne-ui" :inert="!!openingRunId || prologueActive">
    <header class="title-masthead">
      <span><span aria-hidden="true">✦</span> Le Tome des Silences</span>
      <TitleMusic :suspended="!!openingRunId || prologueActive" />
      <SessionMenu v-if="!prologueActive" />
    </header>

    <div class="threshold-content">
      <template v-if="!showingTraversal">
        <h1 class="threshold-title">{{ GAME_TITLE }}</h1>
        <div class="threshold-title-rule" aria-hidden="true" />

        <div class="title-modes" role="group" aria-label="Modes de jeu">
          <div class="title-mode">
            <button ref="discoverEntry" type="button" class="title-command title-command--primary" data-mode-discover @click="chooseDiscovery">
              <span aria-hidden="true">✦</span> Découvrir Le Palais
            </button>
          </div>
          <div class="title-mode">
            <button type="button" class="title-command" data-mode-infinity disabled>
              <span aria-hidden="true">◇</span> Infinity Way <small class="title-mode-status">En construction</small>
            </button>
          </div>
        </div>

        <nav class="title-utilities" aria-label="Préparation">
          <button type="button" class="threshold-character-switch" @click="changeCharacter">Changer de personnage</button>
          <RouterLink :to="{ name: 'tutoriel' }">Aide &amp; références</RouterLink>
        </nav>
      </template>

      <template v-else>
        <button type="button" class="title-back" data-mode-back :disabled="isTransitioning" @click="returnToTitle">
          <span aria-hidden="true">‹</span> Retour à l’accueil
        </button>
        <h1 ref="title" class="threshold-title" tabindex="-1">{{ GAME_TITLE }}</h1>
        <div class="threshold-title-rule" aria-hidden="true" />

        <p v-if="availability && !traversalsEnabled" role="status" class="threshold-info">
          {{ availability.message }}
        </p>

        <div class="threshold-links">
          <button
            type="button"
            class="title-command threshold-link"
            :class="{ 'title-command--primary threshold-link--primary': hasResumable }"
            :disabled="!traversalsEnabled || !hasResumable || runStore.isLoadingResumableRun || isTransitioning"
            @click="onClickReprendre"
          >
            <span aria-hidden="true">◈</span>
            <span class="threshold-link__label">Reprendre la traversée</span>
          </button>

          <button
            type="button"
            class="title-command threshold-link"
            :class="{ 'title-command--primary threshold-link--primary': !hasResumable }"
            :disabled="!traversalsEnabled || runStore.isLoadingResumableRun || isTransitioning"
            ref="newTraversal" @click="onClickNouvelle"
          >
            <span aria-hidden="true">◇</span>
            <span class="threshold-link__label">Nouvelle traversée</span>
          </button>
        </div>

        <p v-if="traversalsEnabled && resumableRun" class="threshold-info">
          Semence {{ resumableRun.seed }} · Salle {{ resumableRun.currentRoomNumber }}
        </p>
        <p v-if="lifecycleError" role="alert" class="threshold-error">{{ lifecycleError }}</p>
      </template>
    </div>

    <!-- ── Modale de confirmation ── -->
    <Teleport to="body">
      <Transition name="threshold-flood">
        <div v-if="showConfirm" class="confirm-backdrop" @click.self="showConfirm = false" @keydown.esc.stop="showConfirm = false">
          <div class="confirm-dialog carnet-paper nocturne-ui">
            <div class="confirm-dialog__body">
              <h2 class="confirm-dialog__title">Abandonner la traversée&nbsp;?</h2>
              <p class="confirm-dialog__desc">
                La traversée en cours — semence {{ resumableRun?.seed }}, salle {{ resumableRun?.currentRoomNumber }} — sera perdue. Le Palais n'attend pas deux fois.
              </p>
            </div>
            <div class="confirm-dialog__actions">
              <button type="button" class="confirm-btn confirm-btn--cancel" @click="showConfirm = false">
                Annuler
              </button>
              <button type="button" class="confirm-btn confirm-btn--danger" @click="confirmAbandon">
                Abandonner
              </button>
            </div>
          </div>
        </div>
      </Transition>
    </Teleport>

    <!-- ── Transition plein écran ── -->
    <Teleport to="body">
      <Transition name="threshold-flood">
        <div v-if="isTransitioning && !openingRunId" class="threshold-transition nocturne-ui">
          <span class="threshold-transition__label">{{ transitionLabel }}</span>
        </div>
      </Transition>
      <RoomPassage v-if="openingRunId" class="nocturne-ui" variant="opening" @finish="finishOpening" />
    </Teleport>
  </main>
  <CampScene v-if="inCamp" @leave="exitCamp(false)" @enter="enterRuins" />
  <TemplePreview v-if="inTemplePreview" @leave="closeTemplePreview" />
</template>

<style scoped>

.threshold-screen {
  display: flex;
  flex-direction: column;
  position: relative;
  min-height: 100dvh;
  color: var(--ink);
  font-family: var(--font);
  background: linear-gradient(90deg, #090813ed 0%, #090813c9 32%, #09081319 65%, #09081308 100%),
    url('../assets/palace-title/palace-arrival.webp') center 43% / cover no-repeat var(--void);
}

.title-masthead {
  position: relative;
  min-height: 54px;
  padding: 1rem clamp(1.2rem, 5vw, 6rem);
  border-bottom: 1px solid var(--line-soft);
  background: var(--iv-gouache) -18vw center / 56vw 165% no-repeat, #0b0a15b8;
  color: var(--gold-hi);
  font: .9rem Georgia, serif;
  letter-spacing: .08em;
}
.title-masthead > span > span { margin-right: .55em; }

.threshold-content {
  box-sizing: border-box;
  width: min(88%, 1740px);
  margin: auto;
  padding: clamp(2.5rem, 7vh, 6rem) 0;
  animation: title-reveal 320ms ease-out;
}

.threshold-content .threshold-title {
  max-width: min(9em, 61vw);
  text-wrap: balance;
  margin: 0;
  font: italic 400 clamp(2.4rem, 5vw, 5.4rem)/1.02 Georgia, serif;
  letter-spacing: -.035em;
}
.threshold-title:focus { outline: none; }

.threshold-content .threshold-title-rule {
  background: var(--iv-edge) left center / contain no-repeat;
  width: min(14rem, 65vw);
  height: 12px;
  margin: 1.15rem 0 1.5rem;
  padding: 0;
}

.title-modes { display: grid; width: fit-content; gap: .75rem; }
.threshold-info {
  margin: .2rem .75rem .45rem;
  color: var(--ink-3);
  font-size: .88rem;
  text-shadow: 0 1px 5px #090813;
}
.title-mode-status { color: var(--gold-hi); font: .78rem var(--font); margin-left: .5em; }

.threshold-links,
.title-utilities { display: flex; align-items: center; flex-wrap: wrap; gap: .45rem .8rem; }
.threshold-links { margin: .75rem 0; }

.title-command,
.title-utilities :is(button,a),
.title-back {
  position: relative;
  isolation: isolate;
  min-height: 44px;
  border: 0;
  padding: .5rem .85rem;
  background: transparent;
  color: var(--ink);
  font: 400 1.18rem Georgia, serif;
  text-decoration: none;
  cursor: pointer;
}
.title-command > span[aria-hidden] { margin-right: .5em; color: var(--gold); }
.title-command--primary,
.title-back,
.title-utilities :is(button,a) { color: var(--gold-hi); }

.title-command--primary::before {
  content: '';
  position: absolute;
  inset: -10% -12%;
  z-index: -1;
  background: var(--iv-gouache) center / 100% 100% no-repeat;
  pointer-events: none;
}
.title-command:disabled { color: var(--ink-4); cursor: default; }
.title-command:disabled > span[aria-hidden] { color: inherit; }

.title-utilities {
  margin-top: 1.4rem;
  padding-top: .55rem;
  width: fit-content;
  border-top: 1px solid var(--line-soft);
}
.title-utilities :is(button,a) { display: inline-flex; align-items: center; font-size: .88rem; }
.title-back { margin: 0 0 1rem -.85rem; font-size: .95rem; }
.title-back:disabled { cursor: default; }

.threshold-error { color: var(--danger); font-size: .9rem; }

@keyframes title-reveal {
  from { opacity: 0; transform: translateY(4px); }
  to { opacity: 1; transform: translateY(0); }
}

/* ── Modale de confirmation ── */
.confirm-backdrop {
  position: fixed;
  inset: 0;
  z-index: 100;
  display: flex;
  align-items: center;
  justify-content: center;
  background: oklch(0.05 0.008 262 / 0.7);
  backdrop-filter: blur(3px);
}

.confirm-dialog {
  width: min(400px, calc(100vw - 2rem));
  background: var(--panel);
  border: 1px solid var(--line);
}

.confirm-dialog__body {
  padding: 28px 26px 20px;
  border-bottom: 1px solid var(--line-soft);
}

.confirm-dialog__title {
  margin: 0 0 10px;
  font-family: var(--font-display);
  font-style: italic;
  font-weight: 400;
  font-size: 22px;
  color: var(--ink);
}

.confirm-dialog__desc {
  margin: 0;
  font-size: 13px;
  line-height: 1.6;
  color: var(--ink-3);
}

.confirm-dialog__actions {
  display: flex;
  padding: 16px 26px 22px;
  gap: 12px;
  justify-content: flex-end;
}

.confirm-btn {
  padding: 9px 18px;
  background: transparent;
  border: 1px solid var(--line);
  color: var(--ink-3);
  font-family: var(--font);
  font-size: 12px;
  letter-spacing: 0.08em;
  text-transform: uppercase;
  cursor: pointer;
  transition: border-color .4s, background .4s;
}

.confirm-btn--cancel:hover { border-color: var(--ink-3); }

.confirm-btn--danger {
  border-color: var(--danger-dim);
  color: var(--danger-dim);
}

.confirm-btn--danger:hover {
  background: oklch(0.5 0.1 20 / 0.14);
}

/* ── Transition plein écran ── */
.threshold-transition {
  position: fixed;
  inset: 0;
  z-index: 200;
  display: flex;
  align-items: center;
  justify-content: center;
  background: var(--nocturne-surface);
}

.threshold-transition__label {
  font-family: var(--font-display);
  font-style: italic;
  font-size: 20px;
  letter-spacing: 0.02em;
  color: var(--gold-hi);
}

.threshold-flood-enter-active { transition: opacity 1.2s cubic-bezier(0.5, 0, 0.5, 1); }
.threshold-flood-leave-active { transition: opacity .3s ease; }
.threshold-flood-enter-from,
.threshold-flood-leave-to { opacity: 0; }

@media (max-width: 620px) {
  .threshold-content .threshold-title { max-width: 92%; }
}

@media (prefers-reduced-motion: reduce) {
  .threshold-content { animation: none; }
  .threshold-flood-enter-active,
  .threshold-flood-leave-active { transition: none; }
}
</style>
