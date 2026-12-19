<script setup lang="ts">
import { isDeveloperRunMode } from '../features/runs/types/runTypes';
import { computed, defineAsyncComponent, nextTick, onBeforeUnmount, onMounted, provide, ref, shallowRef, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';

import GameShellLayout from '../app/layouts/GameShellLayout.vue';
import { getAccessToken } from '../features/account/authSession';
import { playerApi } from '../shared/api/playerApi';
import SessionMenu from '../features/account/components/SessionMenu.vue';
const loadHallSideBattle = () => import('../features/side-battle/HallSideBattle.vue');
const HallSideBattle = defineAsyncComponent(loadHallSideBattle);
import { useTacticalCombatStore } from '../features/combat/stores/useTacticalCombatStore';
import DevToolsLauncher from '../features/devtools/components/DevToolsLauncher.vue';
import { isDevToolsEnabled } from '../features/devtools/utils/isDevToolsEnabled';
import EventChoiceResultPanel from '../features/events/components/EventChoiceResultPanel.vue';
import EventOutcomePanel from '../features/events/components/EventOutcomePanel.vue';
import RestOutcomePanel from '../features/events/components/RestOutcomePanel.vue';
import MerchantPanel from '../features/events/components/MerchantPanel.vue';
import NpcDialoguePanel from '../features/events/components/NpcDialoguePanel.vue';
import { isChoiceOutcome, type CurrentEventChoiceResultDto } from '../features/events/types/eventTypes';
import TeamHubPage from './TeamHubPage.vue';
import GroundPickupDialog from '../features/runs/components/GroundPickupDialog.vue';
import JournalModal from '../features/runs/components/JournalModal.vue';
import PermanentItemSelectionPanel from '../features/runs/components/PermanentItemSelectionPanel.vue';
import LawArrivalCard from '../features/palace-laws/LawArrivalCard.vue';
import LawResolutionPanel from '../features/palace-laws/LawResolutionPanel.vue';
import LawsPopover from '../features/palace-laws/LawsPopover.vue';
import RunRoomModifiers from '../features/runs/components/RunRoomModifiers.vue';
import { hallSpiralCoverMs, hallSpiralRevealMs, returnCoverMs, returnRevealMs, returnGate } from '../features/infinite-way/hallCombatSpiralTiming';
import HallCombatHandoff from '../features/infinite-way/HallCombatHandoff.vue';
import { allowsPalaceCinematic } from '../features/infinite-way/motionPreference';
import { HALL_ROOM_KEY } from '../features/infinite-way/hallDecor';
import { PALIER_ROOM_KEY } from '../features/infinite-way/palierRoomKey';
import PalierArrivalCinematic from '../features/infinite-way/PalierArrivalCinematic.vue';
import PalierArrivalDialogue from '../features/infinite-way/PalierArrivalDialogue.vue';
import MapDisclosure from '../features/infinite-way/MapDisclosure.vue';
import NocturneRunDock from '../features/infinite-way/NocturneRunDock.vue';
import { runInspectionHero } from '../features/runs/runInspectionHero';
import { usePalaceHorizon } from '../features/infinite-way/palaceHorizon';
import InfiniteWayRunBoard from '../features/infinite-way/InfiniteWayRunBoard.vue';
import { HALL_SERVANT_PROFILE, type HallServantReportStage } from '../features/infinite-way/hallServant';
import HallServantEvent from '../features/infinite-way/servant/HallServantEvent.vue';
import PalaceRelationshipsPanel from '../features/infinite-way/servant/PalaceRelationshipsPanel.vue';
import { servantRelationship } from '../features/infinite-way/servant/palaceRelationships';
import { usePlayerStore } from '../features/party/stores/playerStore';
import RewardOfferPanel from '../features/rewards/components/RewardOfferPanel.vue';
import { resolveRoomClimateDisplay, type RoomClimateDisplay } from '../features/room-climate/roomClimateDisplay';
import PartyDrawer from '../features/runs/components/PartyDrawer.vue';
import RoomPassage from '../features/runs/components/RoomPassage.vue';
import PalaceEcho from '../features/infinite-way/palace/PalaceEcho.vue';
import DialogueHistoryButton from '../features/dialogue/DialogueHistoryButton.vue';
import { providePalaceDialogueHistory } from '../features/dialogue/dialogueHistory';
import PalaceMenuScreen from '../shared/components/PalaceMenuScreen.vue';
import RunPartyTalents from '../features/runs/components/RunPartyTalents.vue';
import { isSpatialRun, runLocation } from '../features/runs/runLocation';
import { useRunStore } from '../features/runs/stores/runStore';
import { getTraversalAvailability } from '../features/runs/api/traversalAvailability';
import { runApi } from '../features/runs/api/runApi';
import type { ActivePalaceLawDto, HallEncounterPreviewsResponse, RunDto } from '../features/runs/types/runTypes';
import DecisionDiptych from '../shared/components/DecisionDiptych.vue';
import NodeOverlay from '../shared/components/NodeOverlay.vue';

const route = useRoute();
const router = useRouter();
const runStore = useRunStore();
const spatialRun = computed(() => isSpatialRun(runStore.currentRun));
const previousView = usePalaceHorizon(() => spatialRun.value ? null : runStore.currentRun);
providePalaceDialogueHistory(computed(() => runStore.currentRun?.id ?? null));
const tacticalCombatStore = useTacticalCombatStore();
const graphMotion = ref(allowsPalaceCinematic());
const roomPassage = ref<'pending' | 'playing' | 'duel' | null>(null);
const palierArrival = ref<'after-door' | 'cinematic' | 'dialogue' | null>(null);
const hallExitIntro = ref<'pending' | 'playing' | null>(null);
type HallDuelOutro = {
  status: 'playing' | 'confirming' | 'retry';
  roomId: string;
  runId: string;
  combatId: string;
  nodeId: string;
};
const hallDuelOutro = shallowRef<HallDuelOutro | null>(null);
const hallDuelRetry = ref<HTMLButtonElement>();
const treasureSceneCast = ['character.player.self', 'character.mina', 'character.thomas', 'character.mane'] as const;
type TreasureScene = { status: 'entering' }
  | { status: 'playing' | 'collected'; amount: number };
const treasureScene = ref<TreasureScene | null>(null);
const motionForPassage = () => graphMotion.value
  && !window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
watch(graphMotion, (enabled) => {
  if (!enabled && (roomPassage.value === 'playing' || roomPassage.value === 'duel')) finishRoomPassage();
  if (!enabled && restScene.value === 'playing') void finishRestScene();
  if (!enabled && treasureScene.value?.status === 'playing') void finishTreasureScene();
  if (!enabled) {
    clearHandoff();
    stopSceneFade();
    sceneExitBlack.value = false;
  }
});
const hallEncounterPreviews = ref<HallEncounterPreviewsResponse>();
watch(() => runStore.currentRun?.currentRoom.id, async (roomId, _, onCleanup) => {
  hallEncounterPreviews.value = undefined;
  const run = runStore.currentRun;
  if (!roomId || isSpatialRun(run) || !normalAuthoredRoom(run) || !getAccessToken()) return;
  let active = true;
  onCleanup(() => { active = false; });
  try {
    const reply = await runApi.getHallEncounterPreviews(run.id, roomId);
    if (active && reply.roomId === roomId) hallEncounterPreviews.value = reply;
  } catch {
    // Preview failures never stop a combat or show a different enemy.
  }
}, { immediate: true });
const devToolsEnabled = isDevToolsEnabled();
const devToolsAuthorized = ref(false);
const islandAvailable = ref(false);

async function loadDevToolsAccess() {
  const token = devToolsEnabled ? getAccessToken() : null;
  if (!token) return;
  try {
    const { role } = await playerApi.getAccount(token);
    devToolsAuthorized.value = token === getAccessToken() && (role === 'Developer' || role === 'Administrator');
    if (devToolsAuthorized.value) {
      try {
        const availability = await getTraversalAvailability();
        islandAvailable.value = token === getAccessToken() && availability.developerTrainingEnabled === true;
      } catch {
        islandAvailable.value = false;
      }
    }
  } catch {
    // Fail closed; the server always rechecks role, token and run ownership.
    devToolsAuthorized.value = false;
  }
}
let waitingMap: ReturnType<typeof returnGate> | undefined;
function onMapPresented(id: string) { waitingMap?.present(id); }
type Handoff = { rarity?: string; direction: 'entry' | 'return'; frame: 'cover' | 'reveal'; covered: boolean; runId: string; roomId: string };
const handoff = ref<Handoff | null>(null);
const spiralTiming = { '--spiral-cover': `${hallSpiralCoverMs}ms`, '--spiral-reveal': `${hallSpiralRevealMs}ms` };
const spiralCovering = computed(() => handoff.value?.direction === 'entry' && handoff.value.frame === 'cover');
let handoffTimer: ReturnType<typeof setTimeout> | undefined;
const mapSurface = ref<HTMLElement>();
const rewardSurface = ref<HTMLElement>();

function clearHandoff() {
  clearTimeout(handoffTimer);
  waitingMap?.cancel();
  waitingMap = undefined;
  handoff.value = null;
}
function startHandoff(direction: Handoff['direction'], run: RunDto) {
  clearHandoff();
  handoff.value = { direction, frame: 'cover', covered: direction === 'return', runId: run.id, roomId: run.currentRoom.id };
  const passage = handoff.value;
  if (direction === 'entry') {
    handoffTimer = setTimeout(() => {
      if (handoff.value === passage) passage.covered = true;
    }, hallSpiralCoverMs);
  }
  return passage;
}
function revealHandoff(passage: Handoff) {
  if (handoff.value !== passage) return;
  if (!motionForPassage() || runStore.currentRun?.id !== passage.runId
    || runStore.currentRoom?.id !== passage.roomId) { clearHandoff(); return; }
  passage.frame = 'reveal';
  clearTimeout(handoffTimer);
  handoffTimer = setTimeout(clearHandoff, passage.direction === 'entry' ? hallSpiralRevealMs + 24 : returnRevealMs + 24);
}
function normalHall(run: RunDto | null | undefined): run is RunDto {
  return run?.mode === 'Normal' && run.currentRoom.catalogRoomKey === HALL_ROOM_KEY;
}
function normalAuthoredRoom(run: RunDto | null | undefined): run is RunDto {
  return run?.mode === 'Normal' && (run.currentRoom.catalogRoomKey === HALL_ROOM_KEY
    || run.currentRoom.catalogRoomKey === PALIER_ROOM_KEY);
}
// Pause only a confirmed, non-interactive rest in an authored room. The server
// has already recorded the recovery before the film starts; finishing only
// returns the resolved node to exploration.
type RestScene = 'entering' | 'playing' | 'returning' | 'retry';
const restScene = ref<RestScene | null>(null);
const sceneFadeVisible = ref(false);
const sceneExitBlack = ref(false);
const sceneFadeMs = 340;
let endSceneFade: (() => void) | undefined;

function startSceneFade() {
  if (!motionForPassage()) return;
  sceneFadeVisible.value = true;
  return new Promise<void>((resolve) => {
    const done = () => {
      clearTimeout(timer);
      endSceneFade = undefined;
      resolve();
    };
    const timer = setTimeout(done, sceneFadeMs);
    endSceneFade = done;
  });
}

function stopSceneFade() {
  endSceneFade?.();
  sceneFadeVisible.value = false;
}
const exitCampRoomId = ref<string | null>(null);
const restRetry = ref<HTMLButtonElement>();
const restOutcomeKey = computed(() => {
  const run = runStore.currentRun;
  const outcome = runStore.lastOutcome;
  if (!normalAuthoredRoom(run) || run.currentRoom.state !== 'NodeResolved'
    || runStore.gameplayPhase !== 'EventOutcome' || outcome?.resolutionKind !== 'RestResolved'
    || isChoiceOutcome(outcome)) return null;
  return `${run.id}:${run.currentRoom.id}:${outcome.nodeId}`;
});
let mounted = true;

async function revealAfterScene() {
  // Retain full black across the native dialog closing and the map rendering.
  await nextTick();
  sceneExitBlack.value = false;
}

async function finishRestScene(fromBlack = false) {
  if (exitCampRoomId.value) {
    sceneExitBlack.value = fromBlack && motionForPassage();
    exitCampRoomId.value = null;
    restScene.value = null;
    await revealAfterScene();
    if (mounted && runStore.gameplayPhase === 'Map') mapSurface.value?.focus({ preventScroll: true });
    return;
  }
  const key = restOutcomeKey.value;
  if (!mounted || !key || runStore.isLoading || restScene.value === 'returning') return;
  sceneExitBlack.value = fromBlack && motionForPassage();
  restScene.value = 'returning';
  await runStore.continueAfterOutcome();
  if (!mounted || restScene.value !== 'returning') return;
  if (restOutcomeKey.value === key) {
    // The movie has already finished. Retry only the traversal request.
    restScene.value = 'retry';
    await revealAfterScene();
    restRetry.value?.focus({ preventScroll: true });
    return;
  }
  restScene.value = null;
  await revealAfterScene();
  if (runStore.gameplayPhase === 'Map') mapSurface.value?.focus({ preventScroll: true });
}

watch([restOutcomeKey, () => runStore.isLoading], ([key, loading]) => {
  // A loaded game may have already healed but not yet advanced the graph.
  // Resume from the stored result without replaying the scene or granting healing again.
  if (key && !loading && restScene.value === null) void finishRestScene();
}, { immediate: true });

async function restAtHallExit() {
  const from = runStore.currentRun;
  if (!normalHall(from) || !from.currentRoom.canUseHallExitRest || restScene.value || treasureScene.value || runStore.isLoading) return;

  restScene.value = 'entering';
  const [used] = await Promise.all([runStore.useHallExitRest(), startSceneFade()]);
  if (!mounted || restScene.value !== 'entering' || runStore.currentRun?.currentRoom.id !== from.currentRoom.id) return;
  stopSceneFade();
  if (!used) {
    restScene.value = null;
    return;
  }

  exitCampRoomId.value = from.currentRoom.id;
  if (motionForPassage()) restScene.value = 'playing';
  else await finishRestScene();
}

async function enterCampRest(nodeId: string, from: RunDto) {
  const routeId = route.params.runId;
  restScene.value = 'entering';
  await Promise.all([runStore.enterNode(nodeId), startSceneFade()]);
  if (!mounted || restScene.value !== 'entering' || route.params.runId !== routeId) return;
  stopSceneFade();
  if (restOutcomeKey.value !== `${from.id}:${from.currentRoom.id}:${nodeId}`) {
    restScene.value = null;
    return;
  }
  if (motionForPassage() && !runStore.error) restScene.value = 'playing';
  else await finishRestScene();
}

async function handleNodeEnter(nodeId: string) {
  if (runStore.isLoading || spiralCovering.value || restScene.value || treasureScene.value || palierArrival.value) return;
  const from = runStore.currentRun;
  // The graph has already moved to the selected node. This only bridges the
  // two renderers at that boundary, never submits a second request.
  const node = from?.currentRoom.availableNodes.find(node => node.id === nodeId);
  if (normalAuthoredRoom(from) && node?.type === 'Rest') return enterCampRest(nodeId, from);
  const passage = normalAuthoredRoom(from) && node && ['Combat', 'Rare', 'Elite', 'RoomBoss', 'FinalBoss'].includes(node.type) && motionForPassage()
    ? startHandoff('entry', from) : null;
  if (passage) passage.rarity = hallEncounterPreviews.value?.previews.find(item => item.nodeId === nodeId)?.rarity?.toLowerCase();
  if (passage) void loadHallSideBattle().catch(() => { /* The async component owns its normal error path. */ });
  try {
    await runStore.enterNode(nodeId);
  } finally {
    if (passage && handoff.value === passage
      && (runStore.error || runStore.gameplayPhase !== 'Combat' || !tacticalCombatStore.combat
        || runStore.currentRoom?.id !== passage.roomId || runStore.currentRun?.id !== passage.runId)) clearHandoff();
  }
}
function combatSceneReady() {
  const passage = handoff.value;
  if (passage?.direction === 'entry') revealHandoff(passage);
}
async function finishSideCombat(status: 'Completed' | 'Failed' | 'Escaped') {
  if (runStore.isLoading) return;
  const from = runStore.currentRun;
  if (from?.mode === 'DeveloperCombatTraining') {
    void handleLeaveRun();
    return;
  }
  if (status === 'Failed') { await runStore.handleCombatFailed(); return; }
  if (handoff.value?.direction === 'return') return;
  const routeId = route.params.runId;
  const passage = normalAuthoredRoom(from) && motionForPassage() ? startHandoff('return', from) : null;
  let armed = false;
  try {
    if (passage) {
      waitingMap = returnGate(passage.roomId, () => revealHandoff(passage));
      await new Promise(resolve => setTimeout(resolve, returnCoverMs));
      if (route.params.runId !== routeId || runStore.currentRun?.id !== passage.runId) return;
    }
    if (status === 'Escaped') await runStore.handleCombatEscaped();
    else await runStore.handleCombatCompleted();
    await nextTick();
    const sameRoom = normalAuthoredRoom(from) && route.params.runId === routeId && !runStore.error
      && runStore.currentRun?.id === from.id && runStore.currentRoom?.id === from.currentRoom.id;
    if (sameRoom && (isMapPhase.value || runStore.gameplayPhase === 'Reward')) {
      // The board already derives the camera from the server-confirmed node.
      // Let the server put any reward in front of it and restore keyboard focus.
      const surface = runStore.gameplayPhase === 'Reward' ? rewardSurface.value : mapSurface.value;
      surface?.focus({ preventScroll: true });
      if (passage && handoff.value === passage && waitingMap) {
        armed = true;
        waitingMap.confirm();
      }
    }
  } finally {
    if (!armed && passage && handoff.value === passage && passage.frame === 'cover') clearHandoff();
  }
}

const playerStore = usePlayerStore();
// ── Synthetic "Choix accompli" transition ──────────────────────────────────
const showingTransition = ref(false);
const transitionResult = ref<CurrentEventChoiceResultDto | null>(null);
const phaseVeilVisible = ref(false);
const phaseVeilKey = ref(0);
let phaseVeilTimer: ReturnType<typeof globalThis.setTimeout> | null = null;

async function handleSelectChoice(choiceId: string) {
  const outcome = runStore.lastOutcome;
  await runStore.selectCurrentEventChoice(choiceId);
  if (!runStore.lastChoiceResult) {
    transitionResult.value = {
      title: outcome?.title ?? 'Choix effectué',
      description: outcome?.description ?? undefined,
      outcomeKind: outcome?.resolutionKind ?? undefined,
      state: 'Choix effectué',
    };
    showingTransition.value = true;
  }
}

async function handleTransitionContinue() {
  showingTransition.value = false;
  transitionResult.value = null;
  await runStore.progressRun();
}

// Safe point: nothing in progress — no boss dependency anymore (see runStore/backend
// Run.IsAtSafePoint). Active run, no combat, no pending reward, room back in free exploration.
const isSafePoint = computed(() =>
  runStore.currentRun?.status === 'Active' &&
  !runStore.currentRun?.activeCombatId &&
  !runStore.currentRun?.pendingRewardOfferId &&
  runStore.currentRoom?.state === 'Active',
);

const showConfirmAbandon = ref(false);

const sourceHallId = computed(() => runStore.currentRun?.developerSourceRunId ?? null);

function returnFromTraining() {
  const hallId = sourceHallId.value;
  return hallId ? { name: 'run', params: { runId: hallId } } : { name: runEntryRoute() };
}

function runEntryRoute() {
  return isDeveloperRunMode(runStore.currentRun?.mode) ? 'developer-island' : 'threshold';
}

async function handleSaveAndExit() {
  const destination = returnFromTraining();
  const ok = await runStore.saveAndExitCurrentRun();
  if (ok) await router.replace(destination);
}

function requestAbandon() {
  showConfirmAbandon.value = true;
}

async function confirmAbandon() {
  showConfirmAbandon.value = false;
  const destination = returnFromTraining();
  const ok = await runStore.abandonCurrentRun();
  if (ok) await router.replace(destination);
}

async function handleExitMidRoom() {
  const destination = returnFromTraining();
  const ok = await runStore.exitMidRoom();
  if (ok) await router.replace(destination);
}

async function handleLeaveRun() {
  const destination = returnFromTraining();
  tacticalCombatStore.clearCombat();
  runStore.clearCurrentRun();
  await router.replace(destination);
}

async function startNewRun() {
  if (sourceHallId.value) return handleLeaveRun();
  if (runEntryRoute() === 'developer-island') {
    await router.replace({ name: 'developer-island' });
    return;
  }
  await router.replace({ name: 'threshold' });
}

const isMapPhase = computed(() => runStore.gameplayPhase === 'Map');
const isCombatPhase = computed(() => runStore.gameplayPhase === 'Combat');
const inspectionHero = ref<string | null>(null);
provide(runInspectionHero, inspectionHero);
const nocturne = computed(() => !isDeveloperRunMode(runStore.currentRun?.mode));
const routeWeather = computed(() => resolveRoomClimateDisplay(activeRoomClimate.value));
const lawCount = computed(() => runStore.currentRun?.activePalaceLaws?.length ?? 0);
const board = ref<InstanceType<typeof InfiniteWayRunBoard> | null>(null);
const chapters = {
  party: { label: 'Équipe', title: 'Vestiaire', pages: ['party', 'statistiques', 'equipement', 'talents'] },
  besace: { label: 'Besace', title: 'La Besace', pages: ['besace'] },
  laws: { label: 'Lois', title: 'Lois du Palais', pages: ['laws'] },
  journal: { label: 'Journal', title: 'Journal', pages: ['journal', 'relations', 'aide'] },
  pause: { label: 'Pause', title: 'Traversée', pages: ['pause', 'options'] },
} as const;
type Chapter = keyof typeof chapters;
type CarnetPage = typeof chapters[Chapter]['pages'][number];
const pageLabels: Record<CarnetPage, string> = {
  party: 'État de l’équipe', statistiques: 'Statistiques', equipement: 'Équipement', talents: 'Talents',
  besace: 'Besace de traversée', laws: 'Lois & climat', journal: 'Journal de traversée',
  relations: 'Relations', aide: 'Aide & références', pause: 'Pause', options: 'Options',
};
const bookChapter = ref<Chapter | null>(null);
const atlasOpen = ref(false);
const atlasDrafts = ref<Record<string, string[]>>({});
const bookPage = ref<CarnetPage>('party');
const selectedChapter = computed(() => bookChapter.value && chapters[bookChapter.value]);
const dockChapter = computed(() => atlasOpen.value ? 'party' : bookChapter.value);
const dockPages = computed<readonly CarnetPage[]>(() => dockChapter.value ? chapters[dockChapter.value].pages : []);
const dockPage = computed(() => atlasOpen.value ? 'talents' : bookPage.value);
const hasDockSubpages = computed(() => dockPages.value.length > 1);
watch([isMapPhase, () => runStore.currentRun?.id], ([onMap, runId], [, previousRun]) => {
  if (!onMap || runId !== previousRun) closeBook();
  if (runId !== previousRun) { atlasDrafts.value = {}; inspectionHero.value = null; }
});
watch([isMapPhase, () => runStore.currentRun?.id], ([onMap]) => {
  if (onMap && nocturne.value && !playerStore.profile && !playerStore.isLoading) void playerStore.loadProfile();
});
const teamTab = computed(() => {
  const page = bookPage.value;
  return page === 'statistiques' || page === 'equipement' || page === 'besace' ? page : null;
});
const journalEnabled = computed(() => !!runStore.currentRun?.journalEnabled);
function openChapter(chapter: Chapter, event?: MouseEvent) {
  if (!bookChapter.value && !atlasOpen.value && event?.currentTarget instanceof HTMLElement)
    event.currentTarget.focus({ preventScroll: true });
  bookChapter.value = chapter;
  bookPage.value = chapter === 'journal' && !journalEnabled.value ? 'aide' : chapters[chapter].pages[0];
  atlasOpen.value = false;
}
function openDockPage(page: CarnetPage) {
  if (page === 'talents') {
    atlasOpen.value = true;
    return;
  }
  if (atlasOpen.value) openChapter('party');
  bookPage.value = page;
}
watch(bookPage, page => {
  if (page === 'relations' && !playerStore.isLoading) void playerStore.loadProfile();
});
function closeBook() { atlasOpen.value = false; bookChapter.value = null; }
function inspectHero(id: string, event: MouseEvent) {
  if (!runStore.currentRun?.party?.members.some(member => member.id === id)) return;
  inspectionHero.value = id;
  openChapter('party', event);
  openDockPage('statistiques');
}
function openNocturnePage(page: Chapter | 'hall' | 'talents', event: MouseEvent) {
  if (page === 'hall') { closeBook(); board.value?.cancelRoute?.(); return; }
  if (page === 'talents') {
    openChapter('party', event);
    openDockPage('talents');
    return;
  }
  openChapter(page, event);
}

function queuePalierArrival(run: RunDto) {
  if (run.mode !== 'Normal' || run.currentRoom.catalogRoomKey !== PALIER_ROOM_KEY
    || run.status !== 'Active' || runStore.gameplayPhase !== 'Map') return;
  roomArrival.value = null;
  palierArrival.value = motionForPassage() ? 'after-door' : 'cinematic';
}

function finishRoomPassage() {
  if (palierArrival.value === 'after-door') palierArrival.value = 'cinematic';
  roomPassage.value = null;
}

function finishPalierCinematic() {
  if (palierArrival.value === 'cinematic') palierArrival.value = 'dialogue';
}

async function finishPalierDialogue() {
  if (palierArrival.value !== 'dialogue') return;
  palierArrival.value = null;
  await nextTick();
  if (!roomArrival.value) mapSurface.value?.focus({ preventScroll: true });
  if (!playerStore.isLoading) void playerStore.loadProfile();
}

function playHallDuelOutro() {
  const run = runStore.currentRun;
  const combat = tacticalCombatStore.combat;
  if (!normalHall(run) || run.currentRoomIndex !== 0 || !combat || combat.status !== 'ScriptedDefeat'
    || run.activeCombatId !== combat.id || hallDuelOutro.value) return;
  const exits = run.currentRoom.nodes.filter(node => node.type === 'Exit');
  const door = exits.find(node => node.state === 'Selected') ?? (exits.length === 1 ? exits[0] : undefined);
  if (!door) return;
  closeBook();
  clearHandoff();
  hallDuelOutro.value = { status: 'playing', roomId: run.currentRoom.id, runId: run.id, combatId: combat.id, nodeId: door.id };
}

async function finishHallDuelOutro() {
  const outro = hallDuelOutro.value;
  if (!outro || outro.status === 'confirming' || runStore.isConfirmingRoomExit) return;
  const routeId = route.params.runId;
  // Hide the combat and hold black throughout the server acknowledgement.
  const confirming: HallDuelOutro = { ...outro, status: 'confirming' };
  hallDuelOutro.value = confirming;
  roomPassage.value = 'pending';
  await runStore.confirmRoomExit(outro.nodeId, outro.combatId);
  if (!mounted || route.params.runId !== routeId || hallDuelOutro.value !== confirming) return;
  const next = runStore.currentRun;
  if (!runStore.error && next?.id === outro.runId && next.currentRoom.id !== outro.roomId) {
    // Keep the crossing, authored arrival and weather in separate steps.
    queuePalierArrival(next);
    roomPassage.value = runStore.gameplayPhase === 'Map' && motionForPassage() ? 'duel' : null;
    hallDuelOutro.value = null;
  } else {
    roomPassage.value = null;
    hallDuelOutro.value = { ...outro, status: 'retry' };
    await nextTick();
    hallDuelRetry.value?.focus({ preventScroll: true });
  }
}

async function handleRoomExit(nodeId: string) {
  const from = runStore.currentRun;
  if (!from || roomPassage.value || palierArrival.value || hallExitIntro.value || hallDuelOutro.value || treasureScene.value || restScene.value || runStore.isConfirmingRoomExit) return;
  const routeId = route.params.runId;
  const animate = motionForPassage();
  closeBook();
  // Defer the destination's arrival card until the confirmed passage has finished.
  roomPassage.value = 'pending';
  // Gate the combat renderer *before* the POST can make the combat phase visible.
  // The arena takes ownership of the stored playback batch only after the film.
  if (normalHall(from)) hallExitIntro.value = 'pending';
  try {
    const guardStarted = await runStore.confirmRoomExit(nodeId);
    if (!mounted || route.params.runId !== routeId) return;
    const to = runStore.currentRun;
    if (guardStarted && normalHall(from) && to?.id === from.id
      && to.currentRoom.id === from.currentRoom.id && runStore.gameplayPhase === 'Combat') {
      hallExitIntro.value = 'playing';
      void loadHallSideBattle().catch(() => { /* Keep the component’s normal loading/error path. */ });
      return;
    }
    if (!runStore.error && to?.id === from.id && to.status === 'Active'
      && to.currentRoom.id !== from.currentRoom.id && runStore.gameplayPhase === 'Map') {
      queuePalierArrival(to);
      if (animate && motionForPassage()) roomPassage.value = 'playing';
      else if (palierArrival.value === 'after-door') palierArrival.value = 'cinematic';
    }
  } finally {
    if (mounted && route.params.runId === routeId) {
      if (roomPassage.value === 'pending') roomPassage.value = null;
      if (hallExitIntro.value === 'pending') hallExitIntro.value = null;
    }
  }
}

// ── Node resolution overlay ─────────────────────────────────────────────────
// Present (NPC), Marchand, Loi, Malédiction, Repos, Objet, Souvenir no longer replace the
// map — it stays mounted underneath, darkened and blocked, while the resolution appears as
// a superposition (see docs/sfd/050-interface.md). Combat, changement de
// salle et états de fin de run gardent leur traitement plein cadre.
const NODE_OVERLAY_PHASES = ['NpcDialogue', 'EventOutcome', 'EventChoiceResult', 'Reward'];
const isNodeOverlayPhase = computed(() => NODE_OVERLAY_PHASES.includes(runStore.gameplayPhase));
const servantEventOpen = computed(() => {
  if (runStore.gameplayPhase === 'EventOutcome')
    return runStore.lastOutcome?.rewardProfile === HALL_SERVANT_PROFILE;
  const room = runStore.currentRoom;
  return runStore.gameplayPhase === 'EventChoiceResult' && !!runStore.lastChoiceResult
    && !!room?.nodes.some(node => node.state === 'Resolved' && node.row === room.currentNodeDepth
      && node.rewardProfile === HALL_SERVANT_PROFILE);
});
const servantReportStage = ref<HallServantReportStage>();
const servantRecognition = computed(() => {
  const runId = runStore.currentRun?.id;
  const previous = (playerStore.profile?.progression?.palaceRelationshipHistory ?? []).filter(fact => fact.runId !== runId);
  const relation = servantRelationship(previous);
  switch (relation.attitude) {
    case 'Reconnaissante': return 'Cette fois, je le tiens à deux mains.';
    case 'Reconnaissante, mais prudente': return 'Tu peux m’aider. Mais laisse l’enveloppe où elle est.';
    case 'Sur ses gardes': return 'Pas un mot, je vous prie. La dernière fois a suffi.';
    default: return null;
  }
});
async function leaveServantEvent(relations?: boolean) {
  if (runStore.lastChoiceResult) await runStore.continueAfterChoiceResult();
  else await runStore.continueAfterOutcome();
  if (runStore.gameplayPhase !== 'Map') return;
  await nextTick();
  if (relations) {
    openChapter('journal');
    openDockPage('relations');
  } else mapSurface.value?.focus({ preventScroll: true });
}

// The request starts immediately. Keep its outgoing picture long enough to
// finish winding in, even on a fast response. Never mount both renderers.
const retainingSpiralSource = computed(() => spiralCovering.value && isCombatPhase.value
  && handoff.value?.runId === runStore.currentRun?.id && handoff.value?.roomId === runStore.currentRoom?.id
  && (!handoff.value?.covered || !tacticalCombatStore.combat));
const showMapCanvas = computed(() => isMapPhase.value || isNodeOverlayPhase.value || retainingSpiralSource.value);
const devToolsRunId = computed(() =>
  devToolsAuthorized.value && runStore.currentRun?.status === 'Active' ? runStore.currentRun.id : null,
);
const islandSource = computed(() => islandAvailable.value && devToolsRunId.value && isMapPhase.value
  && isSafePoint.value && !runStore.isLoading && !roomPassage.value && !treasureScene.value
  && runStore.currentRun?.mode === 'Normal' && runStore.currentRoom?.catalogRoomKey === HALL_ROOM_KEY
  && runStore.currentRun.party?.members[0] && !runStore.currentRun.party.members[0].isDefeated
  ? devToolsRunId.value : null);
const merchantOffer = computed(() => {
  const offer = runStore.pendingRewardOffer;
  return runStore.gameplayPhase === 'Reward' && offer
    && (offer.isMerchant || offer.choices?.some(choice => choice.payloadKey === 'decline:merchant'))
    ? offer : null;
});

const treasureReceipt = ref<number | null>(null);
let treasureReceiptTimer: ReturnType<typeof setTimeout> | undefined;
async function finishTreasureScene(fromBlack = false) {
  const scene = treasureScene.value;
  if (!mounted || !scene || scene.status === 'entering') return;
  const roomId = runStore.currentRoom?.id;
  sceneExitBlack.value = fromBlack && motionForPassage();
  treasureScene.value = null;
  await revealAfterScene();
  if (!mounted || runStore.gameplayPhase !== 'Map' || roomId !== runStore.currentRoom?.id) return;
  treasureReceipt.value = scene.amount;
  clearTimeout(treasureReceiptTimer);
  treasureReceiptTimer = setTimeout(() => { treasureReceipt.value = null; }, 4200);
  mapSurface.value?.focus({ preventScroll: true });
}

async function claimHallTreasure(nodeId: string) {
  const run = runStore.currentRun;
  if (run?.mode !== 'Normal' || !run.currentRoom.hallTreasures?.some(site => site.nodeId === nodeId && site.canClaim)
    || runStore.gameplayPhase !== 'Map' || runStore.isLoading || treasureScene.value || restScene.value || roomPassage.value) return;
  const routeId = route.params.runId;
  clearTimeout(treasureReceiptTimer);
  treasureReceipt.value = null;
  treasureScene.value = { status: 'entering' };
  const [amount] = await Promise.all([runStore.claimHallTreasure(nodeId), startSceneFade()]);
  if (!mounted || routeId !== route.params.runId || treasureScene.value?.status !== 'entering') return;
  stopSceneFade();
  if (amount === null || runStore.currentRun?.id !== run.id || runStore.currentRoom?.id !== run.currentRoom.id
    || runStore.gameplayPhase !== 'Map') {
    treasureScene.value = null;
    return;
  }
  // The film shows all four standing. Keep the receipt even when the scene cannot fit this party.
  const party = runStore.currentRun.party?.members ?? [];
  const playScene = motionForPassage() && treasureSceneCast.every(key =>
    party.some(member => member.definitionKey === key && !member.isDefeated));
  treasureScene.value = { status: playScene ? 'playing' : 'collected', amount };
  if (!playScene) await finishTreasureScene();
}

const merchantReceipt = ref<string | null>(null);
let merchantReceiptTimer: ReturnType<typeof setTimeout> | null = null;
async function selectMerchantChoice(id: string) {
  const choice = merchantOffer.value?.choices?.find(option => option.id === id);
  if (!choice) return;
  await runStore.selectReward(id);
  if (choice.rewardType === 'Decline' && !runStore.error) {
    await nextTick();
    board.value?.focusMerchant();
  }
  if (runStore.error || choice.rewardType === 'Decline') return;
  merchantReceipt.value = choice.rewardType === 'MerchantSale'
    ? `Vendu : ${choice.label} · +${choice.palaceShardSalePrice} Éclats du Palais`
    : `Acheté : ${choice.label}`;
  if (merchantReceiptTimer) clearTimeout(merchantReceiptTimer);
  merchantReceiptTimer = setTimeout(() => { merchantReceipt.value = null; }, 4800);
}

watch(isNodeOverlayPhase, (active) => {
  if (active) closeBook();
});

watch(
  () => runStore.gameplayPhase,
  (phase, previous) => {
    if (!previous || phase === previous) return;
    if (phase !== 'Map') closeBook();
    if (handoff.value || sceneFadeVisible.value || sceneExitBlack.value) { phaseVeilVisible.value = false; return; }
    phaseVeilKey.value += 1;
    phaseVeilVisible.value = true;
    if (phaseVeilTimer) globalThis.clearTimeout(phaseVeilTimer);
    phaseVeilTimer = globalThis.setTimeout(() => {
      phaseVeilVisible.value = false;
      phaseVeilTimer = null;
    }, 800);
  },
);

onBeforeUnmount(() => {
  clearTimeout(treasureReceiptTimer);
  mounted = false;
  stopSceneFade();
  clearHandoff();
  if (phaseVeilTimer) globalThis.clearTimeout(phaseVeilTimer);
  if (merchantReceiptTimer) clearTimeout(merchantReceiptTimer);
});

// Keeps the currency shown on a reward/merchant offer accurate — including right
// after a purchase deducts shards, since selectReward() doesn't refresh playerStore itself.
watch(() => runStore.pendingRewardOffer, (offer) => {
  if (offer) void playerStore.loadProfile();
});
const activeRoomClimate = computed(() =>
  runStore.currentRun?.currentRoom?.activeClimate
  ?? runStore.currentRun?.currentRoom?.climate
  ?? null,
);
const pendingGroundItem = computed(() => {
  const itemId = runStore.pendingGroundPickupIds[0];
  if (!itemId) return null;
  return runStore.currentRun?.currentRoom?.groundItems
    ?.find((item) => item.id === itemId) ?? null;
});
const roomArrival = ref<{ roomName: string; laws: ActivePalaceLawDto[]; weather: RoomClimateDisplay | null } | null>(null);
type LawEntry = { roomId: string; keys: string[] };
let lastLawEntry: (LawEntry & { runId: string }) | undefined;

watch(() => [
  runStore.currentRun?.id, runStore.currentRun?.currentRoom.id,
  runStore.gameplayPhase, runStore.isLoading, runStore.isConfirmingRoomExit, pendingGroundItem.value?.id, roomPassage.value, palierArrival.value,
] as const, ([runId, roomId, phase, loading, confirming, pickup, passage, palierScene]) => {
  const run = runStore.currentRun;
  if (!runId || !roomId || !run || isSpatialRun(run) || phase !== 'Map') {
    roomArrival.value = null;
    return;
  }
  if (run.mode !== 'Normal' || run.status !== 'Active' || loading || confirming || pickup || passage || palierScene) return;
  const key = `leds.laws-at-entry.${runId}`;
  let previous: LawEntry | undefined = lastLawEntry?.runId === runId ? lastLawEntry : undefined;
  if (!previous) {
    try {
      const stored = JSON.parse(sessionStorage.getItem(key) ?? 'null') as LawEntry | null;
      if (stored && Array.isArray(stored.keys)) previous = stored;
    } catch { /* same-page tracking still prevents repeats */ }
  }
  if (previous?.roomId === roomId) return;

  const active = run.activePalaceLaws ?? [];
  const keys = active.map(law => law.lawId ?? law.key);
  lastLawEntry = { runId, roomId, keys };
  try { sessionStorage.setItem(key, JSON.stringify({ roomId, keys })); } catch { /* optional storage */ }

  // Returning from combat, or loading an already explored room, is not an arrival.
  const alreadyExplored = run.currentRoom.nodes.some(node =>
    !node.isInitial && (node.state === 'Selected' || node.state === 'Resolved'));
  const laws = alreadyExplored ? [] : active.filter(law =>
    law.expiresAtRoomId === roomId || !previous?.keys.includes(law.lawId ?? law.key));
  const weather = alreadyExplored ? null : resolveRoomClimateDisplay(activeRoomClimate.value);
  if (laws.length || weather) closeBook();
  roomArrival.value = laws.length || weather
    ? { roomName: run.currentRoom.catalogName || 'Entrée de salle', laws, weather }
    : null;
}, { immediate: true });

const dropCandidates = computed(() => {
  const run = runStore.currentRun;
  const equippedIds = new Set(run?.party?.members.flatMap(member =>
    member.equipmentLoadout?.map(slot => slot.itemId) ?? []) ?? []);
  return run?.inventoryItems.filter(item => !equippedIds.has(item.id)) ?? [];
});

function getRouteRunId(): string | null {
  const rawRunId = route.params.runId;
  if (typeof rawRunId !== 'string') return null;
  const runId = rawRunId.trim();
  if (runId.length === 0 || runId === 'undefined' || runId === 'null') return null;
  return runId;
}

async function loadRunFromRoute() {
  const runId = getRouteRunId();
  if (!runId) return;
  const reused = runStore.currentRun?.id === runId;
  if (!reused) await runStore.loadRun(runId);
  if (!mounted || getRouteRunId() !== runId) return;
  const loaded = runStore.currentRun;
  if (loaded?.id === runId && isSpatialRun(loaded)) {
    await router.replace(runLocation(loaded));
    return;
  }
  if (reused) await runStore.refreshPendingRewardIfNeeded();
}

onMounted(() => {
  void loadRunFromRoute();
  void loadDevToolsAccess();
});
watch(() => route.params.runId, async () => {
  roomPassage.value = null;
  palierArrival.value = null;
  hallExitIntro.value = null;
  hallDuelOutro.value = null;
  restScene.value = null;
  exitCampRoomId.value = null;
  treasureScene.value = null;
  treasureReceipt.value = null;
  clearTimeout(treasureReceiptTimer);
  sceneExitBlack.value = false;
  stopSceneFade();
  clearHandoff();
  await loadRunFromRoute();
});
</script>

<template>
  <GameShellLayout
    :style="spiralTiming" :class="{ 'nocturne-ui': nocturne && !isCombatPhase }"
    :hide-session-menu="!!runStore.currentRoom && (isMapPhase || !!merchantOffer || (isCombatPhase && !!tacticalCombatStore.combat))"
  >
    <template v-if="runStore.currentRun && runStore.currentRun.currentRoom && !spatialRun">
      <div
        v-if="phaseVeilVisible && graphMotion"
        :key="phaseVeilKey"
        class="phase-veil"
        aria-hidden="true"
      />

      <HallCombatHandoff v-if="handoff && graphMotion && (spiralCovering || !isCombatPhase || !tacticalCombatStore.combat)"
        :direction="handoff.direction" :frame="handoff.frame" :rarity="handoff.rarity" />

      <Teleport to="body">
        <RoomPassage :class="{ 'nocturne-ui': nocturne }" v-if="hallExitIntro === 'playing'" key="hall-himlit" variant="hall-himlit"
          :motion="motionForPassage()" :room-number="runStore.currentRun.currentRoomNumber" @finish="hallExitIntro = null" />
        <RoomPassage :class="{ 'nocturne-ui': nocturne }" v-if="hallDuelOutro?.status === 'playing'" key="hall-himlit-outro" variant="hall-himlit-outro"
          :motion="motionForPassage()" :room-number="runStore.currentRun.currentRoomNumber" @finish="finishHallDuelOutro" />
        <div v-else-if="hallDuelOutro?.status === 'confirming'" class="hall-duel-outro-cover" role="status" aria-label="Ouverture du passage" />
        <section v-else-if="hallDuelOutro?.status === 'retry'" class="hall-duel-outro-cover" data-hall-duel-retry aria-label="Reprendre le passage">
          <div class="carnet-paper hall-duel-outro-retry" :class="{ 'nocturne-ui': nocturne }">
            <h2>Le passage n’a pas pu être confirmé</h2>
            <p v-if="runStore.error" role="alert">{{ runStore.error }}</p>
            <button ref="hallDuelRetry" type="button" class="es-btn es-btn--mint" @click="finishHallDuelOutro">Réessayer le passage</button>
            <SessionMenu inline />
          </div>
        </section>
      </Teleport>

      <!-- ── Map phase: map dominates, and stays mounted (darkened) under node overlays ── -->
      <template v-if="showMapCanvas">
        <div class="phase-map" :inert="(servantEventOpen || !!merchantOffer || !!roomPassage || !!palierArrival || !!restScene || !!treasureScene || spiralCovering) || undefined"
          :class="{ 'phase-map--blocked': isNodeOverlayPhase, 'phase-map--spiral': spiralCovering,
            'phase-map--returning': graphMotion && handoff?.direction === 'return' && handoff.frame === 'reveal' }">
          <p v-if="isMapPhase && runStore.error && !roomPassage" class="map-action-error" role="alert">
            {{ runStore.error }}
          </p>
          <!-- Map canvas -->
          <div ref="mapSurface" class="phase-map__canvas" tabindex="-1" role="group" aria-label="Retour à la carte">
            <!-- The introductory camera owns WebGL while the floor is covered. -->
            <InfiniteWayRunBoard
              :ambience="runStore.currentRun.ambience"
              v-if="palierArrival !== 'cinematic'"
              ref="board"
              @map-presented="onMapPresented"
              :previous-view="previousView"
              :nocturne="nocturne"
              :show-menu-controls="false"
              :entrance-merchant-open="merchantOffer?.source === 'EntranceMerchant'"
              @open-merchant="runStore.openEntranceMerchant"
              @rest-at-exit="restAtHallExit"
              @claim-treasure="claimHallTreasure"
              :room="runStore.currentRun.currentRoom"
              :busy="isNodeOverlayPhase || spiralCovering || runStore.isLoading || runStore.isConfirmingRoomExit || !!roomPassage || !!palierArrival || !!restScene || !!treasureScene || !!pendingGroundItem || !!roomArrival"
              :vitality="runStore.currentRun.party?.members[0]?.currentVitality"
              :party="runStore.currentRun.party?.members"
              :room-number="runStore.currentRun.currentRoomNumber"
              :encounter-previews="hallEncounterPreviews?.previews"
              :servant-event-open="servantEventOpen" :servant-report-stage="servantReportStage"
              @enter="handleNodeEnter"
              @exit="handleRoomExit"
              @laws="openChapter('laws')"
              @inspect-hero="inspectHero"
              @compare-loot="runStore.inspectInfiniteWayGroundItem"
              @motion="graphMotion = $event"
            >
              <template #room-ambience v-if="isMapPhase">
                <PalaceEcho v-if="runStore.currentRun.ambience?.version === 2"
                  :key="runStore.currentRun.currentRoom.id"
                  :view="runStore.currentRun.ambience"
                  :members="runStore.currentRun.party?.members ?? []"
                  :motion="graphMotion" :loading="runStore.isLoading"
                  :blocked="!!bookChapter || atlasOpen || isNodeOverlayPhase || spiralCovering || runStore.isConfirmingRoomExit || !!roomPassage || !!palierArrival || !!restScene || !!treasureScene || !!pendingGroundItem || !!roomArrival || !!merchantOffer"
                  :instance="runStore.currentRun.currentRoom.id"
                  :traversal="runStore.currentRun.id"
                  :revision="runStore.currentRun.revision ?? 0"
                  @decide="runStore.resolvePalace" />
              </template>
              <template #session-controls="map" v-if="isMapPhase">
                <template v-if="nocturne">
                  <button type="button" class="nocturne-weather" @click="openChapter('laws', $event)">
                    <span aria-hidden="true">☁</span> {{ routeWeather?.displayName ?? 'Climat' }} · {{ lawCount }} {{ lawCount === 1 ? 'loi' : 'lois' }}
                  </button>
                  <span v-if="playerStore.profile?.progression?.palaceShardCount != null" class="nocturne-shards">
                    <span aria-hidden="true">◆</span> {{ playerStore.profile.progression.palaceShardCount }} éclats
                  </span>
                  <span v-if="runStore.currentRun.hallCrackedTrayBenefits?.deferredShards"
                    class="nocturne-shards nocturne-shards--reserved" :title="'Crédités au premier passage du Hall vers le Palier'">
                    ◇ {{ runStore.currentRun.hallCrackedTrayBenefits.deferredShards }} réservés
                  </span>
                  <button type="button" data-map-pause aria-label="Pause" @click="openChapter('pause', $event)">Ⅱ</button>
                </template>
                <MapDisclosure :active="map?.panoramic">
                  <template #label>Menu</template>
                  <DialogueHistoryButton />
                  <RouterLink v-if="islandSource" class="es-btn" data-hall-workshop
                    :to="{ name: 'developer-island', query: { hall: islandSource } }">Île des développeurs</RouterLink>
                  <DevToolsLauncher v-if="devToolsRunId" :run-id="devToolsRunId" />
                  <SessionMenu inline />
                </MapDisclosure>
              </template>
              <template v-if="runStore.currentRun.enemyRoomStatBonusPercent !== undefined" #room-modifiers="map">
                <MapDisclosure :active="map?.panoramic">
                  <template #label>Ennemis <b>+{{ runStore.currentRun.enemyRoomStatBonusPercent }} %</b></template>
                  <RunRoomModifiers :enemy-bonus-percent="runStore.currentRun.enemyRoomStatBonusPercent" />
                  <ul v-if="runStore.currentRun.hallCrackedTrayBenefits" class="servant-modifiers">
                    <li v-if="runStore.currentRun.hallCrackedTrayBenefits.bonusDamagePercent">
                      +{{ runStore.currentRun.hallCrackedTrayBenefits.bonusDamagePercent }} % de dégâts infligés · cette traversée
                    </li>
                    <li v-if="runStore.currentRun.hallCrackedTrayBenefits.butlerProtectionPending">
                      Indice de la servante · −50 % de dégâts subis du Majordome lors du prochain affrontement contre lui
                    </li>
                    <li v-if="runStore.currentRun.hallCrackedTrayBenefits.escortFavorPending">
                      Faveur du Majordome · un Porteur de Plateau passe sa première action
                    </li>
                  </ul>
                </MapDisclosure>
              </template>
            </InfiniteWayRunBoard>
          </div>
          <Transition name="fade">
            <p v-if="runStore.groundPickupNotice || merchantReceipt || (isMapPhase && treasureReceipt !== null)" class="ground-pickup-notice" role="status">
              {{ isMapPhase && treasureReceipt !== null
                ? `Trésor ramassé · +${treasureReceipt} Éclats du Palais`
                : runStore.groundPickupNotice || merchantReceipt }}
            </p>
          </Transition>
          <Teleport to="body">
            <RoomPassage :class="{ 'nocturne-ui': nocturne }" v-if="roomPassage === 'playing' || roomPassage === 'duel'"
              :variant="roomPassage === 'duel' ? 'passage-silent' : 'passage'" @finish="finishRoomPassage" />
            <PalierArrivalCinematic v-else-if="palierArrival === 'cinematic'"
              :motion="motionForPassage()" @complete="finishPalierCinematic" />
            <PalierArrivalDialogue v-else-if="palierArrival === 'dialogue'"
              :motion="motionForPassage()" @complete="finishPalierDialogue" />
            <LawArrivalCard v-if="roomArrival && !roomPassage && !palierArrival" :class="{ 'nocturne-ui': nocturne }" v-bind="roomArrival" :motion="graphMotion" @dismiss="roomArrival = null" />
            <GroundPickupDialog v-if="pendingGroundItem && !roomPassage && !palierArrival" :class="{ 'nocturne-ui': nocturne }"
              :item="pendingGroundItem" :candidates="dropCandidates" :busy="runStore.isLoading"
              @swap="runStore.swapGroundItem(pendingGroundItem.id, $event)"
              @leave="runStore.keepInventoryForGroundItem(pendingGroundItem.id)" />
          </Teleport>

          <NocturneRunDock v-if="isMapPhase && !pendingGroundItem && nocturne" active="hall" @open="openNocturnePage" />
          <nav v-else-if="isMapPhase && !pendingGroundItem" class="carnet-dock" aria-label="Carnet de la traversée">
            <button v-for="(chapter, key) in chapters" :key="key" type="button" aria-haspopup="dialog"
              @click="openChapter(key, $event)">{{ chapter.label }}</button>
          </nav>

          <Teleport to="body">
            <PalaceMenuScreen v-if="isMapPhase && (selectedChapter || atlasOpen)"
              :nocturne="nocturne" :mode="atlasOpen ? 'hero' : 'menu'" :screen-key="atlasOpen ? undefined : bookPage"
              :title="atlasOpen ? 'L’Atlas des Veilles' : pageLabels[bookPage]"
              :subtitle="atlasOpen ? 'Infinite Way · Talents de l’équipe' : `Infinite Way · ${selectedChapter?.title} · Salle ${runStore.currentRun.currentRoomNumber}`"
              :motion="graphMotion" :stacked-dock="hasDockSubpages" @close="closeBook">
              <template #dock>
                <nav v-if="hasDockSubpages"
                  class="carnet-tabs run-menu-subdock" aria-label="Pages du chapitre">
                  <button v-for="page in dockPages" :key="page" type="button"
                    :data-carnet-page="page"
                    :aria-current="dockPage === page ? 'page' : undefined"
                    :disabled="page === 'journal' && !journalEnabled"
                    :title="page === 'journal' && !journalEnabled ? 'Nécessite le Carnet de bord' : undefined"
                    @click="openDockPage(page)">{{ pageLabels[page] }}</button>
                </nav>
                <NocturneRunDock v-if="nocturne" sheet :active="atlasOpen ? 'talents' : (dockChapter ?? 'hall')" @open="openNocturnePage" />
                <nav v-else class="carnet-dock run-menu-dock" aria-label="Chapitres du carnet">
                  <button v-for="(chapter, key) in chapters" :key="key" type="button" :data-run-chapter="key"
                    :aria-current="dockChapter === key ? 'page' : undefined" @click="openChapter(key)">
                    {{ chapter.label }}
                  </button>
                </nav>
              </template>

              <RunPartyTalents v-if="atlasOpen" class="run-menu-page carnet-paper" :class="{ 'nocturne-sheet': nocturne }" v-model:drafts="atlasDrafts" :motion="graphMotion" />
              <section v-if="selectedChapter" v-show="!atlasOpen" class="run-menu-page carnet-paper" :class="{ 'nocturne-sheet': nocturne, 'nocturne-stats-sheet': nocturne && bookPage === 'statistiques' }">
                <PartyDrawer v-if="bookPage === 'party'" embedded
                  :allies="runStore.currentRun.party?.members ?? null"
                  :modifiers="runStore.currentRun.activeModifiers ?? null"
                  :items="runStore.currentRun.inventoryItems ?? null"
                  :calice-infini-enabled="runStore.currentRun.caliceInfiniEnabled ?? false"
                  :can-use-calice-infini="runStore.currentRun.canUseCaliceInfini ?? false"
                  @open-besace="openChapter('besace')" />
                <TeamHubPage v-else-if="teamTab" embedded :initial-tab="teamTab" :hide-navigation="true" />
                <LawsPopover v-else-if="bookPage === 'laws'" embedded
                  :run-id="runStore.currentRun.id" :laws="runStore.currentRun.activePalaceLaws"
                  :room-climate="activeRoomClimate" show-room-climate
                  :law-denial-enabled="runStore.currentRun.lawDenialEnabled ?? false"
                  :can-use-law-denial="runStore.currentRun.canUseLawDenial ?? false"
                  @revoke-law="runStore.removePalaceLaw" />
                <JournalModal v-else-if="bookPage === 'journal' && journalEnabled" embedded />
                <PalaceRelationshipsPanel v-else-if="bookPage === 'relations'"
                  :facts="playerStore.profile?.progression?.palaceRelationshipHistory ?? []"
                  :loading="playerStore.isLoading" :error="playerStore.error" />
                <template v-else-if="bookPage === 'aide'">
                  <p class="carnet-subtitle">Les références du Palais, sans multiplier les raccourcis sur la carte.</p>
                  <nav class="carnet-actions" aria-label="Références">
                    <RouterLink class="es-btn" :to="{ name: 'tutoriel' }">Tutoriel</RouterLink>
                    <RouterLink class="es-btn" :to="{ name: 'statuts' }">Statuts</RouterLink>
                    <RouterLink class="es-btn" :to="{ name: 'manifestations' }">Manifestations</RouterLink>
                  </nav>
                  <p v-if="!journalEnabled">Le Journal de traversée nécessite l’objet permanent Carnet de bord.</p>
                </template>
                <template v-else-if="bookPage === 'options'">
                  <p class="carnet-subtitle">Les informations de jeu restent visibles quand les animations sont coupées.</p>
                  <button class="es-btn" type="button" :aria-pressed="graphMotion" @click="board?.toggleMotion()">
                    Animations : {{ graphMotion ? 'oui' : 'non' }}
                  </button>
                </template>
                <template v-else>
                  <p class="carnet-subtitle">{{ runStore.currentRoom?.catalogName ?? 'Traversée en cours' }}</p>
                  <div class="carnet-actions">
                    <button class="es-btn es-btn--mint" type="button" @click="closeBook">Reprendre</button>
                    <button v-if="!isSafePoint" class="es-btn" type="button" @click="handleExitMidRoom">Quitter la salle</button>
                    <button class="es-btn" type="button" :disabled="!isSafePoint || runStore.isLoading"
                      @click="handleSaveAndExit">Sauvegarder et quitter</button>
                    <button class="es-btn es-btn--danger" type="button" :disabled="!isSafePoint || runStore.isLoading"
                      @click="closeBook(); requestAbandon()">Abandonner la traversée…</button>
                  </div>
                  <p v-if="!isSafePoint">La sauvegarde est disponible une fois revenu à un point sûr.</p>
                  <p v-if="runStore.runActionError" role="alert">{{ runStore.runActionError }}</p>
                </template>
              </section>
            </PalaceMenuScreen>
          </Teleport>
        </div>

        <!-- ── Node resolution superposition — la carte reste visible, assombrie ── -->

        <!-- Synthetic "Choix accompli" transition (priorité sur la phase sous-jacente) -->
        <NodeOverlay :nocturne="nocturne" v-if="showingTransition && transitionResult" size="echo">
          <EventChoiceResultPanel
            :result="transitionResult"
            :is-loading="runStore.isLoading"
            @continue="handleTransitionContinue"
          />
        </NodeOverlay>

        <!-- Présence (PNJ) — forme A, dialogue -->
        <NodeOverlay :nocturne="nocturne" v-else-if="runStore.gameplayPhase === 'NpcDialogue'" size="dialogue">
          <NpcDialoguePanel
            :dialogue="runStore.npcDialogue"
            :echoes="runStore.npcDialogueEchoes"
            :ended="runStore.npcDialogueEnded" :motion="graphMotion"
            :is-loading="runStore.isLoading"
            @select-choice="runStore.selectNpcDialogueChoice"
            @continue="runStore.continueAfterNpcDialogue"
          />
        </NodeOverlay>

        <Teleport to="body">
          <NodeOverlay :nocturne="nocturne" v-if="merchantOffer" size="merchant" :motion="graphMotion">
            <MerchantPanel :offer="merchantOffer" :motion="graphMotion" :busy="runStore.isLoading" :error="runStore.error"
              :balance="playerStore.profile?.progression.palaceShardCount ?? null"
              :room-name="runStore.currentRoom?.catalogName ?? undefined"
              @select="selectMerchantChoice" />
          </NodeOverlay>
        </Teleport>

        <Teleport to="body">
          <Transition name="rest-fade">
            <div v-if="sceneFadeVisible" class="rest-fade" data-rest-fade aria-hidden="true"
              :style="{ '--rest-fade-ms': `${sceneFadeMs - 40}ms` }" />
          </Transition>
          <Transition name="rest-exit">
            <div v-if="sceneExitBlack" class="rest-exit-black" data-rest-exit-fade aria-hidden="true" />
          </Transition>
          <RoomPassage :class="{ 'nocturne-ui': nocturne }" v-if="restScene === 'playing' && (restOutcomeKey || exitCampRoomId)" key="rest" variant="rest"
            :room-number="runStore.currentRun.currentRoomNumber" @finish="finishRestScene" />
          <RoomPassage :class="{ 'nocturne-ui': nocturne }" v-else-if="treasureScene?.status === 'playing'" key="treasure" variant="treasure"
            @finish="finishTreasureScene" />
        </Teleport>

        <HallServantEvent v-if="servantEventOpen"
          :outcome="runStore.lastOutcome" :result="runStore.lastChoiceResult"
          :benefits="runStore.currentRun.hallCrackedTrayBenefits" :motion="motionForPassage()" :recognition="servantRecognition"
          :busy="runStore.isLoading" :error="runStore.error"
          @select="runStore.selectCurrentEventChoice" @continue="leaveServantEvent" @report-stage="servantReportStage = $event" />

        <!-- Loi, Malédiction, Repos, Souvenir — forme B, résolution -->
        <NodeOverlay :nocturne="nocturne"
          v-if="!servantEventOpen && !(showingTransition && transitionResult) && runStore.gameplayPhase === 'EventOutcome' && runStore.lastOutcome && !restOutcomeKey"
          :size="runStore.lastOutcome.resolutionKind === 'RestResolved' ? 'wide' : 'card'"
          :motion="graphMotion"
        >
          <RestOutcomePanel
            v-if="runStore.lastOutcome.resolutionKind === 'RestResolved' && !isChoiceOutcome(runStore.lastOutcome)"
            :outcome="runStore.lastOutcome"
            :busy="runStore.isLoading"
            :motion="graphMotion"
            :in-hall="runStore.currentRoom?.catalogRoomKey === 'room.halldentree'"
            @continue="runStore.continueAfterOutcome"
          />
          <LawResolutionPanel
            v-else-if="runStore.lastOutcome.resolutionKind === 'PalaceLawOffered'"
            :outcome="runStore.lastOutcome"
            :is-loading="runStore.isLoading"
            :active-laws="runStore.currentRun.activePalaceLaws"
            @continue="runStore.continueAfterOutcome"
            @select-choice="handleSelectChoice"
          />
          <EventOutcomePanel
            v-else
            :outcome="runStore.lastOutcome"
            :is-loading="runStore.isLoading"
            @continue="runStore.continueAfterOutcome"
            @select-choice="handleSelectChoice"
          />
        </NodeOverlay>

        <NodeOverlay :nocturne="nocturne" v-else-if="restOutcomeKey && restScene === 'retry'" size="card" :motion="graphMotion" immediate>
          <section class="rest-return" data-rest-return role="dialog" aria-modal="true" aria-labelledby="rest-return-title"
            @keydown.tab.prevent="restRetry?.focus()">
            <h2 id="rest-return-title">Repos enregistré</h2>
            <p v-if="runStore.error" role="alert">{{ runStore.error }}</p>
            <button ref="restRetry" type="button" class="es-btn" :disabled="runStore.isLoading" @click="finishRestScene()">
              Réessayer de reprendre la traversée
            </button>
          </section>
        </NodeOverlay>

        <!-- Suite de Marchand/Loi/Malédiction/Repos/Souvenir — forme C, écho -->
        <NodeOverlay :nocturne="nocturne"
          v-else-if="!servantEventOpen && !(showingTransition && transitionResult) && runStore.gameplayPhase === 'EventChoiceResult' && runStore.lastChoiceResult"
          size="echo"
        >
          <EventChoiceResultPanel
            :result="runStore.lastChoiceResult"
            :is-loading="runStore.isLoading"
            @continue="runStore.continueAfterChoiceResult"
          />
        </NodeOverlay>

        <!-- Objet — forme B, résolution (grille de récompenses) -->
        <NodeOverlay :nocturne="nocturne" v-else-if="runStore.gameplayPhase === 'Reward' && !merchantOffer" size="wide"
          :motion="graphMotion" :immediate="handoff?.direction === 'return'">
          <div ref="rewardSurface" tabindex="-1" role="group" aria-label="Butin du combat">
            <RewardOfferPanel
              v-if="runStore.pendingRewardOffer"
              :offer="runStore.pendingRewardOffer"
              :is-loading="runStore.isLoading"
              :error-message="runStore.error"
              :palace-shard-count="playerStore.profile?.progression.palaceShardCount ?? 0"
              @select-reward="runStore.selectReward"
            />
            <section v-else class="phase-center carnet-paper">
              <p class="es-kicker">Récompense</p>
              <h3 class="es-h2">Une résonance demeure.</h3>
              <p class="es-lede es-dim">Le Palais rassemble ce que tu peux emporter.</p>
            </section>
          </div>
        </NodeOverlay>
      </template>

      <!-- ── Combat phase ── -->
      <div v-else-if="isCombatPhase && (hallExitIntro || hallDuelOutro)" class="hall-guard-curtain" aria-hidden="true" />
      <template v-else-if="isCombatPhase && tacticalCombatStore.combat">
        <HallSideBattle
          :palace-theme="runStore.currentRun.ambience?.theme"
          :key="tacticalCombatStore.combat.id"
          :motion="graphMotion"
          :entry-covered="spiralCovering"
          :run-id="runStore.currentRun.id"
          :room-name="runStore.currentRun.currentRoom?.catalogName ?? undefined"
          :room="runStore.currentRun.currentRoom"
          @finished="finishSideCombat"
          @scripted-defeat="playHallDuelOutro"
          @scene-ready="combatSceneReady"
        >
          <template #scene-handoff>
            <HallCombatHandoff v-if="handoff && graphMotion" inside-dialog :rarity="handoff.rarity" :direction="handoff.direction" :frame="handoff.frame" />
          </template>
          <template #session><SessionMenu inline /></template>
          <template #developer-tools>
            <button v-if="sourceHallId" class="es-btn" type="button" @click="handleLeaveRun">Retour au Hall</button>
            <DevToolsLauncher v-if="devToolsRunId" :run-id="devToolsRunId" />
          </template>
          <template v-if="runStore.currentRun.enemyRoomStatBonusPercent !== undefined" #room-modifiers>
            <RunRoomModifiers :enemy-bonus-percent="runStore.currentRun.enemyRoomStatBonusPercent" />
          </template>
        </HallSideBattle>
      </template>
      <template v-else-if="isCombatPhase">
        <section class="phase-center carnet-paper">
          <p class="es-kicker">Combat</p>
          <h3 class="es-h2">Le champ de bataille se met en place.</h3>
          <p class="es-lede es-dim">Préparation de l'ordre d'initiative…</p>
        </section>
      </template>

      <!-- ── Suspended ── -->
      <template v-else-if="runStore.gameplayPhase === 'Suspended'">
        <section class="phase-center carnet-paper">
          <p class="es-kicker">Run suspendue · seed {{ runStore.currentRun.seed }}</p>
          <h3 class="es-h2">Run sauvegardée</h3>
          <p class="es-lede es-dim">
            La reprise de partie est prévue dans une prochaine version du Palais.
            Pour l'instant, tu peux démarrer une seed inédite.
          </p>
          <button
            class="es-btn es-btn--mint es-btn--lg"
            :disabled="runStore.isLoading"
            @click="startNewRun"
          >
            {{ runStore.isLoading ? 'Génération…' : 'Démarrer une nouvelle run →' }}
          </button>
        </section>
      </template>

      <!-- ── End-of-run permanent item selection ── -->
      <template v-else-if="runStore.gameplayPhase === 'ItemSelection'">
        <PermanentItemSelectionPanel
          :candidates="runStore.permanentItemCandidates"
          :is-loading="runStore.isLoading"
          @confirm="runStore.confirmPermanentItemSelection"
        />
      </template>

      <!-- ── Completed / Failed ── -->
      <template v-else>
        <section class="phase-center carnet-paper">
          <p class="es-kicker">{{ sourceHallId ? 'Essai terminé' : 'Run terminée' }}</p>
          <h3 class="es-h2">
            {{ sourceHallId ? (runStore.isRunDefeat ? 'Défaite à l’atelier' : 'Combat d’essai terminé') : runStore.isRunDefeat ? 'Défaite définitive' : 'Le Tome se referme' }}
          </h3>
          <p class="es-lede es-dim">
            {{ sourceHallId ? 'La traversée du Hall n’a pas changé.' : runStore.isRunDefeat ? 'Tous les alliés ont été vaincus. Cette run est perdue définitivement.' : 'La traversée est terminée. Le bilan détaillé sera intégré dans une prochaine version.' }}
          </p>
          <button
            class="es-btn"
            :class="runStore.isRunDefeat ? 'es-btn--danger' : 'es-btn--mint'"
            @click="handleLeaveRun"
          >
            {{ sourceHallId ? 'Retour au Hall' : 'Quitter la run' }}
          </button>
        </section>
      </template>

      <!-- ── Abandon confirmation diptych ── -->
      <DecisionDiptych
        v-model="showConfirmAbandon" :nocturne="nocturne"
        title="Abandonner la run ?"
        description="Ta progression actuelle sera perdue. Le Tome gardera trace de ce qui a été vécu."
        confirm-label="Abandonner"
        cancel-label="Rester"
        danger
        @confirm="confirmAbandon"
      />
    </template>

    <!-- ── Loading / Error ── -->
    <template v-else>
      <section class="phase-center carnet-paper">
        <template v-if="runStore.isLoading || spatialRun">
          <p class="es-kicker">Chargement</p>
          <h3 class="es-h2">Le Palais recompose la pièce…</h3>
        </template>
        <template v-else-if="runStore.error">
          <p class="es-kicker">Erreur</p>
          <h3 class="es-h2">Run introuvable</h3>
          <p class="es-lede es-dim">{{ runStore.error }}</p>
        </template>
        <template v-else>
          <p class="es-kicker">Aucune run</p>
          <h3 class="es-h2">Aucune run chargée</h3>
          <p class="es-lede es-dim">Vérifie l'identifiant dans l'URL ou génère une nouvelle run depuis le seuil.</p>
        </template>
      </section>
    </template>
  </GameShellLayout>
</template>

<style scoped>
.hall-duel-outro-cover {
  position: fixed; inset: 0; z-index: 100; display: grid; place-items: center; padding: 1.5rem; background: #000;
}
.hall-duel-outro-retry { width: min(100%, 34rem); border-radius: .75rem; padding: 1.5rem; }

.hall-guard-curtain { position:fixed; inset:0; background:#000; }
.phase-veil {
  position: absolute;
  z-index: 8990;
  inset: 0;
  pointer-events: none;
  background:
    radial-gradient(circle at 50% 48%, transparent 0 12%, oklch(0.08 0.02 270 / 0.72) 66%),
    oklch(0.08 0.02 270 / 0.18);
  animation: palace-dissolve 800ms ease-in-out both;
}

@keyframes palace-dissolve {
  0% { opacity: 0; backdrop-filter: blur(0); }
  45% { opacity: 1; backdrop-filter: blur(7px) saturate(0.35); }
  100% { opacity: 0; backdrop-filter: blur(0); }
}

.phase-map {
  position: relative;
  height: 100%;
}

.rest-fade, .rest-exit-black {
  position: fixed; inset: 0; z-index: 8991;
  background: #000; pointer-events: none;
}
.rest-exit-leave-active { transition: opacity 380ms ease-out; }
.rest-exit-leave-to { opacity: 0; }
.rest-fade {
  animation: rest-fade-cover var(--rest-fade-ms, 300ms) ease-in-out both;
}
.rest-fade-leave-active { animation: rest-fade-cover 180ms ease-out reverse both; }
@keyframes rest-fade-cover { from { opacity: 0; } to { opacity: 1; } }
@media (prefers-reduced-motion: reduce) { .rest-fade, .rest-exit-black { display: none; } }

.rest-return { display:grid; justify-items:center; gap:12px; padding:24px; text-align:center; }
.phase-map--blocked {
  pointer-events: none;
}

@media (prefers-reduced-motion: no-preference) {
  .phase-map--spiral :deep(.run-way > header),
  .phase-map--spiral :deep(.route-preview),
  .phase-map--spiral :deep(.nocturne-party),
  .phase-map--spiral :deep(.orbit-controls),
  .phase-map--spiral :deep(.tools) { opacity:0; transition:opacity 190ms; }
  .phase-map--returning :deep(.point.reachable) { animation: path-return 600ms 300ms both; }
  .phase-map--spiral :deep(.graph) {
    transform-origin: 50% 32%;
    animation: hall-spiral-pull var(--spiral-cover) cubic-bezier(.45,.12,.58,1) both;
  }
  .phase-map--returning :deep(.point.active::after) {
    content: "";
    position: absolute;
    inset: -10px;
    pointer-events: none;
    border-radius: 50%;
    border: 1px solid #efcc89;
    background: radial-gradient(ellipse, #efcc893e, transparent 70%);
    animation: hall-anchor-glint 340ms ease-out both;
  }
}
@keyframes hall-spiral-pull {
  from { filter: brightness(1); }
  to { filter: brightness(.28) saturate(.55); }
}
@keyframes path-return { from { opacity:0; } to { opacity:1; } }
@keyframes hall-anchor-glint {
  from { opacity:0; transform:scale(.7,.5); }
  55% { opacity:.9; }
  to { opacity:0; transform:scale(1.3,1); }
}
.phase-map__canvas:focus, [aria-label="Butin du combat"]:focus { outline: none; }

.map-action-error {
  position:absolute; z-index:14; inset:auto 12px 94px; margin:0 auto;
  width:fit-content; max-width:min(38rem, calc(100% - 24px));
  padding:.55rem .85rem; border:1px solid #d68379; border-radius:.4rem;
  background:#39242df5; color:#ffe8de; font-size:.875rem; overflow-wrap:anywhere;
  pointer-events:none;
}

.phase-map:has(.map-only) > :deep(.nocturne-dock) { visibility:hidden; }
.phase-map__canvas {
  height: 100%;
  overflow: hidden;
}

.ground-pickup-notice {
  position: absolute;
  z-index: 12;
  left: 50%;
  bottom: 88px;
  transform: translateX(-50%);
  max-width: min(520px, calc(100% - 32px));
  margin: 0;
  padding: 10px 16px;
  border: 1px solid color-mix(in oklch, var(--gold), transparent 45%);
  border-radius: 999px;
  background: oklch(0.16 0.025 270 / 0.94);
  color: #fff0cc;
  box-shadow: 0 10px 32px oklch(0 0 0 / 0.38);
  text-align: center;
}

.phase-center {
  display: flex;
  flex-direction: column;
  align-items: center;
  justify-content: center;
  gap: var(--space-3);
  height: 100%;
  padding: var(--space-8);
  text-align: center;
}

.phase-center .es-btn {
  margin-top: var(--space-4);
}

.run-menu-dock { position: static; transform: none; box-shadow: 0 .45rem 1.35rem #080c12b3; }
.run-menu-subdock { margin: 0; align-items: center; justify-content: center; box-shadow: 0 .35rem 1.15rem #080c12a0; }
.run-menu-subdock button { padding: .36rem .63rem; }
.run-menu-dock [aria-current=page] {
  background: #e8cc94; border-color: #fae3b2; color: #242a1d;
}
.run-menu-page {
  flex: 1; min-width: 0; padding: clamp(.85rem, 2vw, 1.65rem);
  border: 1px solid var(--carnet-edge); border-radius: .65rem;
}

.nocturne-shards { white-space:nowrap; font:400 .82rem/1.25 Georgia,serif; padding-inline:.25rem; }
.nocturne-shards span,.nocturne-weather span { color:#d5b47c; margin-inline-end:.28em; }
.nocturne-weather { white-space:nowrap; }
[data-map-pause] { font-weight:700; font-size:1rem; }
.run-menu-page.nocturne-sheet {
  color:var(--ink); background:transparent; border:0; border-radius:0; box-shadow:none;
  padding:clamp(.35rem,1.25vw,1rem) 0; }
.run-menu-page.nocturne-stats-sheet { padding-block:0; }
:global(.palace-screen--nocturne .run-menu-subdock) {
  border:0; border-radius:0; background:var(--void); box-shadow:none; }
:global(.palace-screen--nocturne .run-menu-subdock button) {
  background:none; box-shadow:none; border:0; border-bottom:1px solid transparent; color:var(--ink-3); border-radius:0; }
:global(.palace-screen--nocturne .run-menu-subdock button[aria-current='page']) { border-bottom-color:var(--gold); color:var(--gold-hi); }
@media(max-width:720px) and (orientation:portrait) { .nocturne-shards { display:none; } .nocturne-weather { font-size:.65rem; } }

.nocturne-shards--reserved{font-size:.77em;color:#e5c28a}
.servant-modifiers{margin:.4rem 0;padding-inline-start:1.2rem;color:#efdbb9;font-size:.81rem}
</style>
