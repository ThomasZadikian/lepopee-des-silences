<script setup lang="ts">
import { isDeveloperRunMode } from '../features/runs/types/runTypes';
import { computed, defineAsyncComponent, onBeforeUnmount, onMounted, ref, watch } from 'vue';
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
import ReputationEffectPopup from '../features/events/components/ReputationEffectPopup.vue';
import type { CurrentEventChoiceResultDto } from '../features/events/types/eventTypes';
import CarnetDialog from '../shared/components/CarnetDialog.vue';
import CarnetSpread from '../shared/components/CarnetSpread.vue';
import TeamHubPage from './TeamHubPage.vue';
import JournalModal from '../features/runs/components/JournalModal.vue';
import PermanentItemSelectionPanel from '../features/runs/components/PermanentItemSelectionPanel.vue';
import LawResolutionPanel from '../features/palace-laws/LawResolutionPanel.vue';
import LawsPopover from '../features/palace-laws/LawsPopover.vue';
import HallSconcesControl from '../features/infinite-way/HallSconcesControl.vue';
import { HALL_ROOM_KEY } from '../features/infinite-way/hallDecor';
import InfiniteWayRunBoard from '../features/infinite-way/InfiniteWayRunBoard.vue';
import { usePlayerStore } from '../features/party/stores/playerStore';
import RewardOfferPanel from '../features/rewards/components/RewardOfferPanel.vue';
import RoomClimateEffects from '../features/room-climate/RoomClimateEffects.vue';
import PartyDrawer from '../features/runs/components/PartyDrawer.vue';
import RunPartyTalents from '../features/runs/components/RunPartyTalents.vue';
import { useRunStore } from '../features/runs/stores/runStore';
import DecisionDiptych from '../shared/components/DecisionDiptych.vue';
import NodeOverlay from '../shared/components/NodeOverlay.vue';
import { itemRarityMeta } from '../shared/theme/typeColors';
import { itemOriginLabel } from '../shared/formatters/itemOrigin';

const route = useRoute();
const router = useRouter();
const runStore = useRunStore();
const tacticalCombatStore = useTacticalCombatStore();
const graphMotion = ref(true);
const devToolsEnabled = isDevToolsEnabled();
const devToolsAuthorized = ref(false);

async function loadDevToolsAccess() {
  const token = devToolsEnabled ? getAccessToken() : null;
  if (!token) return;
  try {
    const { role } = await playerApi.getAccount(token);
    devToolsAuthorized.value = token === getAccessToken() && (role === 'Developer' || role === 'Administrator');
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

function runEntryRoute() {
  return isDeveloperRunMode(runStore.currentRun?.mode) ? 'developer-island' : 'threshold';
}

async function handleSaveAndExit() {
  const name = runEntryRoute();
  const ok = await runStore.saveAndExitCurrentRun();
  if (ok) await router.replace({ name });
}

function requestAbandon() {
  showConfirmAbandon.value = true;
}

async function confirmAbandon() {
  showConfirmAbandon.value = false;
  const name = runEntryRoute();
  const ok = await runStore.abandonCurrentRun();
  if (ok) await router.replace({ name });
}

async function handleExitMidRoom() {
  const name = runEntryRoute();
  const ok = await runStore.exitMidRoom();
  if (ok) await router.replace({ name });
}

async function handleLeaveRun() {
  const name = runEntryRoute();
  tacticalCombatStore.clearCombat();
  runStore.clearCurrentRun();
  await router.replace({ name });
}

async function startNewRun() {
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
  party: { label: 'Équipe', title: 'Vestiaire', pages: ['party', 'statistiques', 'equipement', 'grimoire', 'talents'] },
  besace: { label: 'Besace', title: 'La Besace', pages: ['besace'] },
  laws: { label: 'Lois', title: 'Lois du Palais', pages: ['laws'] },
  journal: { label: 'Journal', title: 'Journal', pages: ['journal', 'aide'] },
  pause: { label: 'Pause', title: 'Traversée', pages: ['pause', 'options'] },
} as const;
type Chapter = keyof typeof chapters;
type CarnetPage = typeof chapters[Chapter]['pages'][number];
const pageLabels: Record<CarnetPage, string> = {
  party: 'État de l’équipe', statistiques: 'Statistiques', equipement: 'Équipement', grimoire: 'Grimoire', talents: 'Talents',
  besace: 'Besace de traversée', laws: 'Lois & climat', journal: 'Journal de traversée',
  aide: 'Aide & références', pause: 'Pause', options: 'Options',
};
const bookChapter = ref<Chapter | null>(null);
const bookPage = ref<CarnetPage>('party');
const selectedChapter = computed(() => bookChapter.value && chapters[bookChapter.value]);
const teamTab = computed(() => {
  const page = bookPage.value;
  return page === 'statistiques' || page === 'equipement' || page === 'grimoire' || page === 'besace' ? page : null;
});
const journalEnabled = computed(() => !!runStore.currentRun?.journalEnabled);
function openChapter(chapter: Chapter) {
  bookChapter.value = chapter;
  bookPage.value = chapter === 'journal' && !journalEnabled.value ? 'aide' : chapters[chapter].pages[0];
}
function closeBook() { bookChapter.value = null; }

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
const eventOutcomeOverlaySize = computed(() =>
  runStore.lastOutcome?.resolutionKind === 'TradeOffered' ? 'wide' : 'card',
);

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
watch(() => route.params.runId, async () => { await loadRunFromRoute(); });
</script>

<template>
  <GameShellLayout
    :hide-session-menu="!!runStore.currentRoom && (isMapPhase || (isCombatPhase && !!tacticalCombatStore.combat))"
  >
    <template v-if="runStore.currentRun && runStore.currentRun.currentRoom">
      <RoomClimateEffects v-if="graphMotion" :climate="activeRoomClimate" />
      <div
        v-if="phaseVeilVisible && graphMotion"
        :key="phaseVeilKey"
        class="phase-veil"
        aria-hidden="true"
      />

      <Teleport to="body">
        <ReputationEffectPopup
          :effects="runStore.reputationEffects"
          @dismiss="runStore.dismissReputationEffect"
        />
      </Teleport>

      <!-- ── Map phase: map dominates, and stays mounted (darkened) under node overlays ── -->
      <template v-if="showMapCanvas">
        <div class="phase-map" :class="{ 'phase-map--blocked': isNodeOverlayPhase }">
          <!-- Map canvas -->
          <div class="phase-map__canvas">
            <InfiniteWayRunBoard
              ref="board"
              :show-menu-controls="false"
              :room="runStore.currentRun.currentRoom"
              :busy="isNodeOverlayPhase || runStore.isLoading || runStore.isConfirmingRoomExit || !!pendingGroundItem"
              :vitality="runStore.currentRun.party?.members[0]?.currentVitality"
              :room-number="runStore.currentRun.currentRoomNumber"
              @enter="runStore.enterNode"
              @exit="runStore.confirmRoomExit"
              @laws="openChapter('laws')"
              @compare-loot="runStore.inspectInfiniteWayGroundItem"
              @motion="graphMotion = $event"
            >
              <template #session-controls v-if="isMapPhase">
                <DevToolsLauncher v-if="devToolsRunId" :run-id="devToolsRunId" />
                <SessionMenu inline />
              </template>
              <template #room-decor>
                <HallSconcesControl
                  v-if="runStore.currentRoom?.catalogRoomKey === HALL_ROOM_KEY && isMapPhase"
                  :run-id="runStore.currentRun.id" :room="runStore.currentRoom"
                  :busy="runStore.isLoading || runStore.isConfirmingRoomExit"
                  @changed="runStore.applyHallSconces"
                />
              </template>
            </InfiniteWayRunBoard>
          </div>
          <Transition name="fade">
            <p v-if="runStore.groundPickupNotice" class="ground-pickup-notice">
              {{ runStore.groundPickupNotice }}
            </p>
          </Transition>
          <Teleport to="body">
            <section
              v-if="pendingGroundItem"
              class="ground-choice"
              role="dialog"
              aria-modal="true"
              aria-labelledby="ground-choice-title"
            >
              <div class="ground-choice__panel carnet-paper">
                <p class="es-kicker">Pas de place dans la Besace</p>
                <h3 id="ground-choice-title" class="es-h2">
                  {{ pendingGroundItem.displayName }}
                </h3>
                <p class="es-lede es-dim">Provenance : {{ itemOriginLabel(pendingGroundItem.origin) }}</p>
                <p class="es-lede es-dim">
                  Choisissez un objet à déposer dans cette salle, ou laissez ce butin au sol.
                </p>
                <div class="ground-choice__items">
                  <button
                    v-for="item in runStore.currentRun.inventoryItems"
                    :key="item.id"
                    type="button"
                    class="ground-choice__item"
                    :disabled="runStore.isLoading"
                    @click="runStore.swapGroundItem(pendingGroundItem.id, item.id)"
                  >
                    <span>{{ item.displayName }}</span>
                    <small>{{ item.quantity > 1 ? `×${item.quantity} · ` : '' }}<span :style="{ color: itemRarityMeta(item.rarity).color }">{{ itemRarityMeta(item.rarity).label }}</span></small>
                  </button>
                </div>
                <button
                  type="button"
                  class="es-btn"
                  :disabled="runStore.isLoading"
                  @click="runStore.keepInventoryForGroundItem(pendingGroundItem.id)"
                >
                  Laisser {{ pendingGroundItem.displayName }} au sol
                </button>
              </div>
            </section>
          </Teleport>

          <nav v-if="isMapPhase && !pendingGroundItem" class="carnet-dock" aria-label="Carnet de la traversée">
            <button v-for="(chapter, key) in chapters" :key="key" type="button" aria-haspopup="dialog"
              @click="openChapter(key)">{{ chapter.label }}</button>
          </nav>

          <Teleport to="body">
            <CarnetDialog v-if="selectedChapter" label="Carnet du Pèlerin"
              :class="{ 'carnet-dialog--vestiaire': bookChapter === 'party' }" @close="closeBook">
              <nav class="carnet-tabs" aria-label="Chapitres du carnet">
                <button v-for="(chapter, key) in chapters" :key="key" type="button"
                  :aria-current="bookChapter === key ? 'page' : undefined" @click="openChapter(key)">
                  {{ chapter.label }}
                </button>
              </nav>
              <CarnetSpread kicker="Carnet du Pèlerin · Infinite Way" :title="selectedChapter.title" :page-key="bookPage"
                description="La traversée reste ouverte derrière le carnet.">
                <template #index>
                  <nav aria-label="Pages du chapitre">
                    <button v-for="page in selectedChapter.pages" :key="page" type="button"
                      :data-carnet-page="page"
                      :aria-current="bookPage === page ? 'page' : undefined"
                      :disabled="page === 'journal' && !journalEnabled"
                      :title="page === 'journal' && !journalEnabled ? 'Nécessite le Carnet de bord' : undefined"
                      @click="bookPage = page">{{ pageLabels[page] }}</button>
                  </nav>
                </template>
                <p class="carnet-folio">{{ selectedChapter.title }} · Salle {{ runStore.currentRun.currentRoomNumber }}</p>
                <h2 class="carnet-heading">{{ pageLabels[bookPage] }}</h2>
                <PartyDrawer v-if="bookPage === 'party'" embedded
                  :allies="runStore.currentRun.party?.members ?? null"
                  :modifiers="runStore.currentRun.activeModifiers ?? null"
                  :items="runStore.currentRun.inventoryItems ?? null"
                  :calice-infini-enabled="runStore.currentRun.caliceInfiniEnabled ?? false"
                  :can-use-calice-infini="runStore.currentRun.canUseCaliceInfini ?? false"
                  @open-besace="openChapter('besace')" />
                <TeamHubPage v-else-if="teamTab" embedded :initial-tab="teamTab" :hide-navigation="true"
                  :allow-test-skills="Boolean(devToolsRunId)" />
                <RunPartyTalents v-else-if="bookPage === 'talents'" />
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
                    <RouterLink class="es-btn" :to="{ name: 'reputation', params: { runId: runStore.currentRun.id } }">Réputation</RouterLink>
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
              </CarnetSpread>
            </CarnetDialog>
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

        <!-- Marchand, Loi, Malédiction, Repos, Souvenir — forme B, résolution -->
        <NodeOverlay
          v-else-if="runStore.gameplayPhase === 'EventOutcome' && runStore.lastOutcome"
          :size="eventOutcomeOverlaySize"
        >
          <LawResolutionPanel
            v-if="runStore.lastOutcome.resolutionKind === 'PalaceLawOffered'"
            :outcome="runStore.lastOutcome"
            :is-loading="runStore.isLoading"
            :active-laws="runStore.currentRun.activePalaceLaws"
            @continue="runStore.continueAfterOutcome"
            @select-choice="handleSelectChoice"
          />
          <MerchantPanel
            v-else-if="runStore.lastOutcome.resolutionKind === 'TradeOffered'"
            :outcome="runStore.lastOutcome"
            :is-loading="runStore.isLoading"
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
          v-else-if="runStore.gameplayPhase === 'EventChoiceResult' && runStore.lastChoiceResult"
          size="echo"
        >
          <EventChoiceResultPanel
            :result="runStore.lastChoiceResult"
            :is-loading="runStore.isLoading"
            @continue="runStore.continueAfterChoiceResult"
          />
        </NodeOverlay>

        <!-- Objet — forme B, résolution (grille de récompenses) -->
        <NodeOverlay v-else-if="runStore.gameplayPhase === 'Reward'" size="wide">
          <RewardOfferPanel
            v-if="runStore.pendingRewardOffer"
            :offer="runStore.pendingRewardOffer"
            :is-loading="runStore.isLoading"
            :error-message="runStore.error"
            :palace-shard-count="playerStore.profile?.progression.palaceShardCount ?? 0"
            :him-lit-shard-count="playerStore.profile?.progression.himLitShardCount ?? 0"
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
            <DevToolsLauncher v-if="devToolsRunId" :run-id="devToolsRunId" />
          </template>
          <template #room-decor="{ busy }">
            <HallSconcesControl
              v-if="runStore.currentRoom?.catalogRoomKey === HALL_ROOM_KEY"
              :run-id="runStore.currentRun.id" :room="runStore.currentRoom" :busy="busy"
              @changed="runStore.applyHallSconces"
            />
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
          <p class="es-kicker">Run terminée</p>
          <h3 class="es-h2">
            {{ runStore.isRunDefeat ? 'Défaite définitive' : 'Le Tome se referme' }}
          </h3>
          <p class="es-lede es-dim">
            {{ runStore.isRunDefeat ? 'Tous les alliés ont été vaincus. Cette run est perdue définitivement.' : 'La traversée est terminée. Le bilan détaillé sera intégré dans une prochaine version.' }}
          </p>
          <button
            class="es-btn"
            :class="runStore.isRunDefeat ? 'es-btn--danger' : 'es-btn--mint'"
            @click="handleLeaveRun"
          >
            Quitter la run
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
  color: var(--ivory);
  box-shadow: 0 10px 32px oklch(0 0 0 / 0.38);
  text-align: center;
}

.ground-choice {
  position: fixed;
  z-index: 9200;
  inset: 0;
  display: grid;
  place-items: center;
  padding: 24px;
  background: oklch(0.06 0.018 270 / 0.78);
  backdrop-filter: blur(5px);
}

.ground-choice__panel {
  width: min(620px, 100%);
  max-height: min(720px, calc(100vh - 48px));
  overflow: auto;
  padding: clamp(24px, 5vw, 42px);
  border: 1px solid color-mix(in oklch, var(--gold), transparent 45%);
  border-radius: 18px;
  background: oklch(0.14 0.025 275 / 0.98);
  box-shadow: 0 26px 80px oklch(0 0 0 / 0.62);
}

.ground-choice__items {
  display: grid;
  grid-template-columns: repeat(auto-fit, minmax(190px, 1fr));
  gap: 10px;
  margin: 24px 0;
}

.ground-choice__item {
  display: flex;
  flex-direction: column;
  gap: 4px;
  padding: 13px 15px;
  border: 1px solid oklch(0.55 0.04 270 / 0.55);
  border-radius: 10px;
  background: oklch(0.19 0.025 275);
  color: var(--ivory);
  text-align: left;
  cursor: pointer;
}

.ground-choice__item:hover {
  border-color: var(--gold);
  background: oklch(0.23 0.04 275);
}

.ground-choice__item small {
  color: var(--gold);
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

</style>
