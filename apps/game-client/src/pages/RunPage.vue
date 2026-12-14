<script setup lang="ts">
import { isDeveloperRunMode } from '../features/runs/types/runTypes';
import { computed, defineAsyncComponent, nextTick, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { useRoute, useRouter } from 'vue-router';

import GameShellLayout from '../app/layouts/GameShellLayout.vue';
import { getAccessToken } from '../features/account/authSession';
import { playerApi } from '../shared/api/playerApi';
import SessionMenu from '../features/account/components/SessionMenu.vue';
const HallSideBattle = defineAsyncComponent(() => import('../features/side-battle/HallSideBattle.vue'));
import { useTacticalCombatStore } from '../features/combat/stores/useTacticalCombatStore';
import DevToolsLauncher from '../features/devtools/components/DevToolsLauncher.vue';
import { isDevToolsEnabled } from '../features/devtools/utils/isDevToolsEnabled';
import EventChoiceResultPanel from '../features/events/components/EventChoiceResultPanel.vue';
import EventOutcomePanel from '../features/events/components/EventOutcomePanel.vue';
import MerchantPanel from '../features/events/components/MerchantPanel.vue';
import NpcDialoguePanel from '../features/events/components/NpcDialoguePanel.vue';
import type { CurrentEventChoiceResultDto } from '../features/events/types/eventTypes';
import TeamHubPage from './TeamHubPage.vue';
import GroundPickupDialog from '../features/runs/components/GroundPickupDialog.vue';
import JournalModal from '../features/runs/components/JournalModal.vue';
import PermanentItemSelectionPanel from '../features/runs/components/PermanentItemSelectionPanel.vue';
import LawArrivalCard from '../features/palace-laws/LawArrivalCard.vue';
import LawResolutionPanel from '../features/palace-laws/LawResolutionPanel.vue';
import LawsPopover from '../features/palace-laws/LawsPopover.vue';
import RunRoomModifiers from '../features/runs/components/RunRoomModifiers.vue';
import { HALL_ROOM_KEY } from '../features/infinite-way/hallDecor';
import InfiniteWayRunBoard from '../features/infinite-way/InfiniteWayRunBoard.vue';
import { usePlayerStore } from '../features/party/stores/playerStore';
import RewardOfferPanel from '../features/rewards/components/RewardOfferPanel.vue';
import { resolveRoomClimateDisplay, type RoomClimateDisplay } from '../features/room-climate/roomClimateDisplay';
import PartyDrawer from '../features/runs/components/PartyDrawer.vue';
import RoomPassage from '../features/runs/components/RoomPassage.vue';
import PalaceMenuScreen from '../shared/components/PalaceMenuScreen.vue';
import RunPartyTalents from '../features/runs/components/RunPartyTalents.vue';
import { useRunStore } from '../features/runs/stores/runStore';
import { getTraversalAvailability } from '../features/runs/api/traversalAvailability';
import { runApi } from '../features/runs/api/runApi';
import type { ActivePalaceLawDto, HallEncounterPreviewsResponse } from '../features/runs/types/runTypes';
import DecisionDiptych from '../shared/components/DecisionDiptych.vue';
import NodeOverlay from '../shared/components/NodeOverlay.vue';

const route = useRoute();
const router = useRouter();
const runStore = useRunStore();
const tacticalCombatStore = useTacticalCombatStore();
const graphMotion = ref(true);
const roomPassage = ref<'pending' | 'playing' | null>(null);
const motionForPassage = () => graphMotion.value
  && !window.matchMedia?.('(prefers-reduced-motion: reduce)').matches;
watch(graphMotion, (enabled) => {
  if (!enabled && roomPassage.value === 'playing') roomPassage.value = null;
});
const hallEncounterPreviews = ref<HallEncounterPreviewsResponse>();
watch(() => runStore.currentRun?.currentRoom.id, async (roomId, _, onCleanup) => {
  hallEncounterPreviews.value = undefined;
  const run = runStore.currentRun;
  if (!roomId || !run || run.mode !== 'Normal' || run.currentRoom.catalogRoomKey !== HALL_ROOM_KEY || !getAccessToken()) return;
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
function finishSideCombat(status: 'Completed' | 'Failed' | 'Escaped') {
  if (runStore.isLoading) return;
  if (runStore.currentRun?.mode === 'DeveloperCombatTraining') {
    void handleLeaveRun();
    return;
  }
  if (status === 'Completed') void runStore.handleCombatCompleted();
  else if (status === 'Failed') void runStore.handleCombatFailed();
  else void runStore.handleCombatEscaped();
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
const board = ref<InstanceType<typeof InfiniteWayRunBoard> | null>(null);
const chapters = {
  party: { label: 'Équipe', title: 'Vestiaire', pages: ['party', 'statistiques', 'equipement', 'talents'] },
  besace: { label: 'Besace', title: 'La Besace', pages: ['besace'] },
  laws: { label: 'Lois', title: 'Lois du Palais', pages: ['laws'] },
  journal: { label: 'Journal', title: 'Journal', pages: ['journal', 'aide'] },
  pause: { label: 'Pause', title: 'Traversée', pages: ['pause', 'options'] },
} as const;
type Chapter = keyof typeof chapters;
type CarnetPage = typeof chapters[Chapter]['pages'][number];
const pageLabels: Record<CarnetPage, string> = {
  party: 'État de l’équipe', statistiques: 'Statistiques', equipement: 'Équipement', talents: 'Talents',
  besace: 'Besace de traversée', laws: 'Lois & climat', journal: 'Journal de traversée',
  aide: 'Aide & références', pause: 'Pause', options: 'Options',
};
const bookChapter = ref<Chapter | null>(null);
const atlasOpen = ref(false);
const atlasDrafts = ref<Record<string, string[]>>({});
let atlasReturnFocus: HTMLElement | null = null;
const bookPage = ref<CarnetPage>('party');
const selectedChapter = computed(() => bookChapter.value && chapters[bookChapter.value]);
const dockChapter = computed(() => atlasOpen.value ? 'party' : bookChapter.value);
const dockPages = computed<readonly CarnetPage[]>(() => dockChapter.value ? chapters[dockChapter.value].pages : []);
const dockPage = computed(() => atlasOpen.value ? 'talents' : bookPage.value);
const hasDockSubpages = computed(() => dockPages.value.length > 1);
function openAtlas(event: MouseEvent) {
  if (atlasOpen.value) return;
  const trigger = event.currentTarget instanceof HTMLElement ? event.currentTarget : null;
  trigger?.focus({ preventScroll: true });
  atlasReturnFocus = selectedChapter.value ? trigger : null;
  atlasOpen.value = true;
}
async function returnFromMenu() {
  if (!atlasOpen.value || !selectedChapter.value) {
    closeBook();
    return;
  }
  atlasOpen.value = false;
  const trigger = atlasReturnFocus;
  atlasReturnFocus = null;
  await nextTick();
  if (trigger?.isConnected) trigger.focus({ preventScroll: true });
}
watch([isMapPhase, () => runStore.currentRun?.id], ([onMap, runId], [, previousRun]) => {
  if (!onMap || runId !== previousRun) closeBook();
  if (runId !== previousRun) atlasDrafts.value = {};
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
  atlasReturnFocus = null;
}
function openDockPage(page: CarnetPage, event: MouseEvent) {
  if (page === 'talents') {
    openAtlas(event);
    return;
  }
  if (atlasOpen.value) openChapter('party');
  bookPage.value = page;
}
function closeBook() { atlasOpen.value = false; bookChapter.value = null; atlasReturnFocus = null; }

async function handleRoomExit(nodeId: string) {
  const from = runStore.currentRun;
  if (!from || roomPassage.value || runStore.isConfirmingRoomExit) return;
  const routeId = route.params.runId;
  const animate = motionForPassage();
  closeBook();
  // Defer the destination's arrival card until the confirmed passage has finished.
  roomPassage.value = 'pending';
  try {
    await runStore.confirmRoomExit(nodeId);
    const to = runStore.currentRun;
    if (animate && motionForPassage() && route.params.runId === routeId && !runStore.error
      && to?.id === from.id && to.status === 'Active' && to.currentRoom.id !== from.currentRoom.id
      && runStore.gameplayPhase === 'Map') {
      roomPassage.value = 'playing';
    }
  } finally {
    if (roomPassage.value === 'pending') roomPassage.value = null;
  }
}

// ── Node resolution overlay ─────────────────────────────────────────────────
// Present (NPC), Marchand, Loi, Malédiction, Repos, Objet, Souvenir no longer replace the
// map — it stays mounted underneath, darkened and blocked, while the resolution appears as
// a superposition (see docs/sfd/050-interface.md). Combat, changement de
// salle et états de fin de run gardent leur traitement plein cadre.
const NODE_OVERLAY_PHASES = ['NpcDialogue', 'EventOutcome', 'EventChoiceResult', 'Reward'];
const isNodeOverlayPhase = computed(() => NODE_OVERLAY_PHASES.includes(runStore.gameplayPhase));
const showMapCanvas = computed(() => isMapPhase.value || isNodeOverlayPhase.value);
const devToolsRunId = computed(() =>
  devToolsAuthorized.value && runStore.currentRun?.status === 'Active' ? runStore.currentRun.id : null,
);
const islandSource = computed(() => islandAvailable.value && devToolsRunId.value && isMapPhase.value
  && isSafePoint.value && !runStore.isLoading && !roomPassage.value
  && runStore.currentRun?.mode === 'Normal' && runStore.currentRoom?.catalogRoomKey === HALL_ROOM_KEY
  && runStore.currentRun.party?.members[0] && !runStore.currentRun.party.members[0].isDefeated
  ? devToolsRunId.value : null);
const merchantOffer = computed(() => {
  const offer = runStore.pendingRewardOffer;
  return runStore.gameplayPhase === 'Reward' && offer
    && (offer.isMerchant || offer.choices?.some(choice => choice.payloadKey === 'decline:merchant'))
    ? offer : null;
});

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
  runStore.gameplayPhase, runStore.isLoading, runStore.isConfirmingRoomExit, pendingGroundItem.value?.id, roomPassage.value,
] as const, ([runId, roomId, phase, loading, confirming, pickup, passage]) => {
  const run = runStore.currentRun;
  if (!runId || !roomId || !run || phase !== 'Map') {
    roomArrival.value = null;
    return;
  }
  if (run.mode !== 'Normal' || run.status !== 'Active' || loading || confirming || pickup || passage) return;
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
  const laws = alreadyExplored ? [] : active.filter(law => !previous?.keys.includes(law.lawId ?? law.key));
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
  if (runStore.currentRun?.id === runId) {
    await runStore.refreshPendingRewardIfNeeded();
    return;
  }
  await runStore.loadRun(runId);
}

onMounted(() => {
  void loadRunFromRoute();
  void loadDevToolsAccess();
});
watch(() => route.params.runId, async () => {
  roomPassage.value = null;
  await loadRunFromRoute();
});
</script>

<template>
  <GameShellLayout
    :hide-session-menu="!!runStore.currentRoom && (isMapPhase || !!merchantOffer || (isCombatPhase && !!tacticalCombatStore.combat))"
  >
    <template v-if="runStore.currentRun && runStore.currentRun.currentRoom">
      <div
        v-if="phaseVeilVisible && graphMotion"
        :key="phaseVeilKey"
        class="phase-veil"
        aria-hidden="true"
      />

      <!-- ── Map phase: map dominates, and stays mounted (darkened) under node overlays ── -->
      <template v-if="showMapCanvas">
        <div class="phase-map" :inert="!!merchantOffer || !!roomPassage" :class="{ 'phase-map--blocked': isNodeOverlayPhase }">
          <!-- Map canvas -->
          <div class="phase-map__canvas">
            <InfiniteWayRunBoard
              ref="board"
              :show-menu-controls="false"
              :entrance-merchant-open="merchantOffer?.source === 'EntranceMerchant'"
              @open-merchant="runStore.openEntranceMerchant"
              :room="runStore.currentRun.currentRoom"
              :busy="isNodeOverlayPhase || runStore.isLoading || runStore.isConfirmingRoomExit || !!roomPassage || !!pendingGroundItem || !!roomArrival"
              :vitality="runStore.currentRun.party?.members[0]?.currentVitality"
              :room-number="runStore.currentRun.currentRoomNumber"
              :encounter-previews="hallEncounterPreviews?.previews"
              @enter="runStore.enterNode"
              @exit="handleRoomExit"
              @laws="openChapter('laws')"
              @compare-loot="runStore.inspectInfiniteWayGroundItem"
              @motion="graphMotion = $event"
            >
              <template #session-controls v-if="isMapPhase">
                <RouterLink v-if="islandSource" class="es-btn" data-hall-workshop
                  :to="{ name: 'developer-island', query: { hall: islandSource } }">Île des développeurs</RouterLink>
                <DevToolsLauncher v-if="devToolsRunId" :run-id="devToolsRunId" />
                <SessionMenu inline />
              </template>
              <template v-if="runStore.currentRun.enemyRoomStatBonusPercent !== undefined" #room-modifiers>
                <RunRoomModifiers :enemy-bonus-percent="runStore.currentRun.enemyRoomStatBonusPercent" />
              </template>
            </InfiniteWayRunBoard>
          </div>
          <Transition name="fade">
            <p v-if="runStore.groundPickupNotice || merchantReceipt" class="ground-pickup-notice" role="status">
              {{ runStore.groundPickupNotice || merchantReceipt }}
            </p>
          </Transition>
          <Teleport to="body">
            <RoomPassage v-if="roomPassage === 'playing'" @finish="roomPassage = null" />
            <LawArrivalCard v-if="roomArrival && !roomPassage" v-bind="roomArrival" :motion="graphMotion" @dismiss="roomArrival = null" />
            <GroundPickupDialog v-if="pendingGroundItem && !roomPassage"
              :item="pendingGroundItem" :candidates="dropCandidates" :busy="runStore.isLoading"
              @swap="runStore.swapGroundItem(pendingGroundItem.id, $event)"
              @leave="runStore.keepInventoryForGroundItem(pendingGroundItem.id)" />
          </Teleport>

          <nav v-if="isMapPhase && !pendingGroundItem" class="carnet-dock" aria-label="Carnet de la traversée">
            <button v-for="(chapter, key) in chapters" :key="key" type="button" aria-haspopup="dialog"
              @click="openChapter(key, $event)">{{ chapter.label }}</button>
            <button type="button" class="carnet-dock__atlas" data-run-atlas aria-haspopup="dialog"
              :aria-expanded="atlasOpen" @click="openAtlas"><span aria-hidden="true">✦</span> Talents</button>
          </nav>

          <Teleport to="body">
            <PalaceMenuScreen v-if="isMapPhase && (selectedChapter || atlasOpen)"
              :mode="atlasOpen ? 'hero' : 'menu'" :screen-key="atlasOpen ? undefined : bookPage"
              :title="atlasOpen ? 'L’Atlas des Veilles' : pageLabels[bookPage]"
              :subtitle="atlasOpen ? 'Infinite Way · Talents de l’équipe' : `Infinite Way · ${selectedChapter?.title} · Salle ${runStore.currentRun.currentRoomNumber}`"
              :close-label="atlasOpen && selectedChapter ? 'Retour au Carnet' : 'Retour à la traversée'"
              :motion="graphMotion" :stacked-dock="hasDockSubpages" @close="returnFromMenu">
              <template #dock>
                <nav v-if="hasDockSubpages"
                  class="carnet-tabs run-menu-subdock" aria-label="Pages du chapitre">
                  <button v-for="page in dockPages" :key="page" type="button"
                    :data-carnet-page="page"
                    :aria-current="dockPage === page ? 'page' : undefined"
                    :disabled="page === 'journal' && !journalEnabled"
                    :title="page === 'journal' && !journalEnabled ? 'Nécessite le Carnet de bord' : undefined"
                    @click="openDockPage(page, $event)">{{ pageLabels[page] }}</button>
                </nav>
                <nav class="carnet-dock run-menu-dock" aria-label="Chapitres du carnet">
                  <button v-for="(chapter, key) in chapters" :key="key" type="button" :data-run-chapter="key"
                    :aria-current="dockChapter === key ? 'page' : undefined" @click="openChapter(key)">
                    {{ chapter.label }}
                  </button>
                  <button type="button" class="carnet-dock__atlas" data-run-atlas :aria-current="atlasOpen ? 'page' : undefined"
                    @click="openAtlas"><span aria-hidden="true">✦</span> Talents</button>
                </nav>
              </template>

              <RunPartyTalents v-if="atlasOpen" v-model:drafts="atlasDrafts" :motion="graphMotion" />
              <section v-if="selectedChapter" v-show="!atlasOpen" class="run-menu-page carnet-paper">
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
        <NodeOverlay v-if="showingTransition && transitionResult" size="echo">
          <EventChoiceResultPanel
            :result="transitionResult"
            :is-loading="runStore.isLoading"
            @continue="handleTransitionContinue"
          />
        </NodeOverlay>

        <!-- Présence (PNJ) — forme A, dialogue -->
        <NodeOverlay v-else-if="runStore.gameplayPhase === 'NpcDialogue'" size="dialogue">
          <NpcDialoguePanel
            :dialogue="runStore.npcDialogue"
            :echoes="runStore.npcDialogueEchoes"
            :ended="runStore.npcDialogueEnded"
            :is-loading="runStore.isLoading"
            @select-choice="runStore.selectNpcDialogueChoice"
            @continue="runStore.continueAfterNpcDialogue"
          />
        </NodeOverlay>

        <Teleport to="body">
          <NodeOverlay v-if="merchantOffer" size="merchant" :motion="graphMotion">
            <MerchantPanel :offer="merchantOffer" :busy="runStore.isLoading" :error="runStore.error"
              :balance="playerStore.profile?.progression.palaceShardCount ?? null"
              :room-name="runStore.currentRoom?.catalogName ?? undefined"
              @select="selectMerchantChoice" />
          </NodeOverlay>
        </Teleport>

        <!-- Loi, Malédiction, Repos, Souvenir — forme B, résolution -->
        <NodeOverlay
          v-if="!(showingTransition && transitionResult) && runStore.gameplayPhase === 'EventOutcome' && runStore.lastOutcome"
          size="card"
        >
          <LawResolutionPanel
            v-if="runStore.lastOutcome.resolutionKind === 'PalaceLawOffered'"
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

        <!-- Suite de Marchand/Loi/Malédiction/Repos/Souvenir — forme C, écho -->
        <NodeOverlay
          v-else-if="!(showingTransition && transitionResult) && runStore.gameplayPhase === 'EventChoiceResult' && runStore.lastChoiceResult"
          size="echo"
        >
          <EventChoiceResultPanel
            :result="runStore.lastChoiceResult"
            :is-loading="runStore.isLoading"
            @continue="runStore.continueAfterChoiceResult"
          />
        </NodeOverlay>

        <!-- Objet — forme B, résolution (grille de récompenses) -->
        <NodeOverlay v-else-if="runStore.gameplayPhase === 'Reward' && !merchantOffer" size="wide">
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
        </NodeOverlay>
      </template>

      <!-- ── Combat phase ── -->
      <template v-else-if="isCombatPhase && tacticalCombatStore.combat">
        <HallSideBattle
          :key="tacticalCombatStore.combat.id"
          :motion="graphMotion"
          :run-id="runStore.currentRun.id"
          :room-name="runStore.currentRun.currentRoom?.catalogName ?? undefined"
          :room="runStore.currentRun.currentRoom"
          @finished="finishSideCombat"
        >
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
        v-model="showConfirmAbandon"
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
        <template v-if="runStore.isLoading">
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

.phase-map--blocked {
  pointer-events: none;
}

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

.carnet-dock .carnet-dock__atlas { color: #ffebbc; border-color: #b6955a; background: #253e37; }
.carnet-dock__atlas span { margin-right: .18rem; color: #edcc8f; }
.run-menu-dock { position: static; transform: none; box-shadow: 0 .45rem 1.35rem #080c12b3; }
.run-menu-subdock { margin: 0; align-items: center; justify-content: center; box-shadow: 0 .35rem 1.15rem #080c12a0; }
.run-menu-subdock button { padding: .36rem .63rem; }
.run-menu-dock [aria-current=page], .run-menu-dock .carnet-dock__atlas[aria-current=page] {
  background: #e8cc94; border-color: #fae3b2; color: #242a1d;
}
.run-menu-dock .carnet-dock__atlas[aria-current=page] span { color: #62451c; }
.run-menu-page {
  flex: 1; min-width: 0; padding: clamp(.85rem, 2vw, 1.65rem);
  border: 1px solid var(--carnet-edge); border-radius: .65rem;
}
</style>
