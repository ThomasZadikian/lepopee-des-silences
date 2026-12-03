<script setup lang="ts">
import { computed, onBeforeUnmount, onMounted, ref, watch } from 'vue';
import { RouterLink, useRoute, useRouter } from 'vue-router';

import GameShellLayout from '../app/layouts/GameShellLayout.vue';
import SessionMenu from '../features/account/components/SessionMenu.vue';
import TacticalCombatScene from '../features/combat/components/TacticalCombatScene.vue';
import { isDevToolsEnabled } from '../features/devtools/utils/isDevToolsEnabled';
import { useTacticalCombatStore } from '../features/combat/stores/useTacticalCombatStore';
import EventChoiceResultPanel from '../features/events/components/EventChoiceResultPanel.vue';
import EventOutcomePanel from '../features/events/components/EventOutcomePanel.vue';
import MerchantPanel from '../features/events/components/MerchantPanel.vue';
import NpcDialoguePanel from '../features/events/components/NpcDialoguePanel.vue';
import ReputationEffectPopup from '../features/events/components/ReputationEffectPopup.vue';
import type { CurrentEventChoiceResultDto } from '../features/events/types/eventTypes';
import InventoryDrawer from '../features/inventory/components/InventoryDrawer.vue';
import JournalModal from '../features/runs/components/JournalModal.vue';
import PalaceJournalButton from '../features/runs/components/PalaceJournalButton.vue';
import PermanentItemSelectionPanel from '../features/runs/components/PermanentItemSelectionPanel.vue';
import LawResolutionPanel from '../features/palace-laws/LawResolutionPanel.vue';
import LawsPopover from '../features/palace-laws/LawsPopover.vue';
import TacticalGridMap from '../features/palace-map/TacticalGridMap.vue';
import InfiniteWayRunBoard from '../features/infinite-way/InfiniteWayRunBoard.vue';
import { usePlayerStore } from '../features/party/stores/playerStore';
import RewardOfferPanel from '../features/rewards/components/RewardOfferPanel.vue';
import RoomClimateEffects from '../features/room-climate/RoomClimateEffects.vue';
import PartyDrawer from '../features/runs/components/PartyDrawer.vue';
import RunStatusRibbon from '../features/runs/components/RunStatusRibbon.vue';
import TeamMicroMenu from '../features/runs/components/TeamMicroMenu.vue';
import { useRunStore } from '../features/runs/stores/runStore';
import DecisionDiptych from '../shared/components/DecisionDiptych.vue';
import NodeOverlay from '../shared/components/NodeOverlay.vue';
import { useClickOutside } from '../shared/composables/useClickOutside';
import { useGameUiStore } from '../shared/stores/useGameUiStore';

const route = useRoute();
const router = useRouter();
const runStore = useRunStore();
const tacticalCombatStore = useTacticalCombatStore();
const uiStore = useGameUiStore();
const usesInfiniteWay = computed(() => runStore.currentRoom?.layoutTemplateKey === 'infinite-way-v1');
const graphMotion = ref(true);
const playerStore = usePlayerStore();
const isWorkshopPlaytest = computed(() => isDevToolsEnabled()
  && runStore.currentRun?.mode === 'DeveloperMapPlaytest'
  && runStore.currentRun?.id === getRouteRunId());


// ── Synthetic "Choix accompli" transition ──────────────────────────────────
const showingTransition = ref(false);
const transitionResult = ref<CurrentEventChoiceResultDto | null>(null);
const transitionAfterChoice = ref(false);
const phaseVeilVisible = ref(false);
const phaseVeilKey = ref(0);
let phaseVeilTimer: ReturnType<typeof globalThis.setTimeout> | null = null;
let actorTickTimer: ReturnType<typeof globalThis.setInterval> | null = null;
const ACTOR_IDLE_TICK_MS = 1800;

async function handleEventContinue() {
  if (usesInfiniteWay.value) {
    await runStore.continueAfterOutcome();
    return;
  }
  const outcome = runStore.lastOutcome;
  transitionResult.value = {
    title: outcome?.title ?? 'Résolu',
    description: outcome?.description ?? undefined,
    outcomeKind: outcome?.resolutionKind ?? undefined,
    state: 'Résolu',
  };
  showingTransition.value = true;
  transitionAfterChoice.value = false;
}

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
    transitionAfterChoice.value = true;
  }
}

async function handleTransitionContinue() {
  showingTransition.value = false;
  transitionResult.value = null;
  if (transitionAfterChoice.value) {
    await runStore.progressRun();
  } else {
    await runStore.continueAfterOutcome();
  }
  transitionAfterChoice.value = false;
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

async function handleSaveAndExit() {
  const ok = await runStore.saveAndExitCurrentRun();
  if (ok) await router.replace({ name: 'threshold' });
}

function requestAbandon() {
  showConfirmAbandon.value = true;
}

async function confirmAbandon() {
  showConfirmAbandon.value = false;
  const ok = await runStore.abandonCurrentRun();
  if (ok) await router.replace({ name: 'threshold' });
}

async function handleExitMidRoom() {
  const ok = await runStore.exitMidRoom();
  if (ok) await router.replace({ name: 'threshold' });
}

async function handleLeaveRun() {
  const destination = isWorkshopPlaytest.value ? 'map-editor' : 'threshold';
  tacticalCombatStore.clearCombat();
  runStore.clearCurrentRun();
  await router.replace({ name: destination });
}

async function startNewRun() {
  await runStore.startRun();
  const runId = runStore.currentRun?.id;
  if (runId) await router.replace(`/run/${runId}`);
}

const isMapPhase = computed(() => runStore.gameplayPhase === 'Map');
// activeModifiers deliberately excluded — a law's mechanical effect is mirrored
// there under the hood, so counting it too double-counts the same influence
// (LawsPopover no longer displays modifiers separately for the same reason).
const totalInfluenceCount = computed(() => {
  const run = runStore.currentRun;
  if (!run) return 0;
  return (run.activePalaceLaws?.length ?? 0) + (run.activeCurses?.length ?? 0);
});
const isCombatPhase = computed(() => runStore.gameplayPhase === 'Combat');
const showInventoryDrawer = computed(() => uiStore.activeDrawer === 'besace');
const showPartyDrawer = computed(() => uiStore.activeDrawer === 'party' && !isCombatPhase.value);
const showJournalModal = computed(() => uiStore.activeDrawer === 'journal');

// Besace/Équipe/Lois n'ont pas de fond assombri (le reste du jeu doit rester lisible et
// jouable derrière) — un clic en dehors des trois doit quand même refermer celui qui est
// ouvert, comme n'importe quelle autre fenêtre. closeAll (pas closeDrawer) : Lois vit sur son
// propre drapeau (isLawsOpen), indépendant d'activeDrawer — voir useGameUiStore.toggleLaws.
// Ignore la ribbon du bas (ses propres boutons gèrent déjà ouverture/fermeture) et les autres
// fenêtres teleportées vers <body> qui gèrent déjà leur propre fermeture (Journal, Équipe/
// Statistiques/Grimoire/Équipement du micro-menu) : sans ça, cliquer À L'INTÉRIEUR de l'une
// d'elles se lirait comme "en dehors" de celle-ci et la refermerait aussitôt.
const drawersEl = ref<HTMLElement | null>(null);
useClickOutside(drawersEl, () => uiStore.closeAll(), {
  ignoreSelectors: ['.status-ribbon', '.status-ribbon-tab', '.jm-backdrop', '.pom-backdrop', '.palace-journal-button'],
});

// ── Node resolution overlay ─────────────────────────────────────────────────
// Present (NPC), Marchand, Loi, Malédiction, Repos, Objet, Souvenir no longer replace the
// map — it stays mounted underneath, darkened and blocked, while the resolution appears as
// a superposition (see docs/design/brief-superposition-noeuds.md). Combat, changement de
// salle et états de fin de run gardent leur traitement plein cadre.
const NODE_OVERLAY_PHASES = ['NpcDialogue', 'EventOutcome', 'EventChoiceResult', 'Reward'];
const isNodeOverlayPhase = computed(() => NODE_OVERLAY_PHASES.includes(runStore.gameplayPhase));
const showMapCanvas = computed(() => isMapPhase.value || isNodeOverlayPhase.value);
const eventOutcomeOverlaySize = computed(() =>
  runStore.lastOutcome?.resolutionKind === 'TradeOffered' ? 'wide' : 'card',
);

watch(isNodeOverlayPhase, (active) => {
  if (active) uiStore.closeDrawer();
});

watch(
  () => runStore.gameplayPhase,
  (phase, previous) => {
    if (!previous || phase === previous) return;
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

watch(showPartyDrawer, (isOpen) => {
  if (isOpen) void playerStore.loadProfile();
});

// Keeps the currency shown on a reward/merchant offer accurate — including right
// after a purchase deducts shards, since selectReward() doesn't refresh playerStore itself.
watch(() => runStore.pendingRewardOffer, (offer) => {
  if (offer) void playerStore.loadProfile();
});
const showLaws = computed(() => uiStore.isLawsOpen);
const activeRoomClimate = computed(() =>
  runStore.currentRun?.currentRoom?.activeClimate
  ?? runStore.currentRun?.currentRoom?.climate
  ?? null,
);
const pendingGroundItem = computed(() => {
  const itemId = runStore.pendingGroundPickupIds[0];
  if (!itemId) return null;
  return runStore.currentRun?.currentRoom?.grid?.groundItems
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
  actorTickTimer = globalThis.setInterval(() => {
    if (runStore.gameplayPhase !== 'Map'
      || usesInfiniteWay.value
      || runStore.currentRoom?.state !== 'Active'
      || runStore.isLoading
      || runStore.actorsAdvancing) return;
    void runStore.advanceRoomActors('All');
  }, ACTOR_IDLE_TICK_MS);
});
onBeforeUnmount(() => {
  if (actorTickTimer !== null) globalThis.clearInterval(actorTickTimer);
});
watch(() => route.params.runId, async () => { await loadRunFromRoute(); });
</script>

<template>
  <GameShellLayout
    :hide-top-bar="isCombatPhase"
    :hide-session-menu="isCombatPhase && !!tacticalCombatStore.combat"
  >
    <RouterLink v-if="isWorkshopPlaytest && !(isCombatPhase && tacticalCombatStore.combat)" class="workshop-return" :to="{ name: 'map-editor' }">
      ‹ Retour à l’atelier
    </RouterLink>
    <template v-if="runStore.currentRun && runStore.currentRun.currentRoom">
      <RoomClimateEffects v-if="!usesInfiniteWay || graphMotion" :climate="activeRoomClimate" />
      <div
        v-if="phaseVeilVisible && (!usesInfiniteWay || graphMotion)"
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
              v-if="usesInfiniteWay"
              :room="runStore.currentRun.currentRoom"
              :busy="isNodeOverlayPhase || runStore.isLoading || runStore.isConfirmingRoomExit || !!pendingGroundItem"
              :vitality="runStore.currentRun.party?.members[0]?.currentVitality"
              :room-number="runStore.currentRun.currentRoomNumber"
              @enter="runStore.enterGridNode"
              @exit="runStore.confirmRoomExit"
              @laws="uiStore.toggleLaws"
              @compare-loot="runStore.inspectInfiniteWayGroundItem"
              @motion="graphMotion = $event"
            />
            <TacticalGridMap
              v-else
              :room="runStore.currentRun.currentRoom"
              :influence-count="totalInfluenceCount"
              :interaction-locked="isNodeOverlayPhase || runStore.isLoading || runStore.actorsAdvancing || !!pendingGroundItem"
              @move-request="runStore.movePartyTo"
              @interact-room-npc="runStore.interactWithRoomNpc"
              @enter-node="runStore.enterGridNode"
              @wager-node="runStore.wagerNode"
              @confirm-exit="runStore.confirmRoomExit"
              @set-room-risk-tier="runStore.setRoomRiskTier"
              @search="runStore.searchParty"
              @toggle-laws="uiStore.toggleLaws"
            />
          </div>
          <Transition name="fade">
            <p v-if="runStore.groundPickupNotice" class="ground-pickup-notice">
              {{ runStore.groundPickupNotice }}
            </p>
          </Transition>
          <Transition name="fade">
            <p v-if="runStore.actorInteractionNotice" class="ground-pickup-notice">
              {{ runStore.actorInteractionNotice }}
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
              <div class="ground-choice__panel">
                <p class="es-kicker">Besace pleine</p>
                <h3 id="ground-choice-title" class="es-h2">
                  {{ pendingGroundItem.displayName }}
                </h3>
                <p class="es-lede es-dim">
                  Choisissez un objet à déposer sur cette case, ou laissez ce butin au sol.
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
                    <small>{{ item.quantity > 1 ? `×${item.quantity} · ` : '' }}{{ item.rarity }}</small>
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

          <PalaceJournalButton
            v-if="isMapPhase && !isWorkshopPlaytest && runStore.currentRun.journalEnabled"
            :enabled="!showJournalModal && !pendingGroundItem && !showConfirmAbandon"
            @open="uiStore.toggleJournal"
          />

          <!-- Bottom ribbon -->
          <RunStatusRibbon
            v-if="!isWorkshopPlaytest"
            :run="runStore.currentRun"
            :is-safe-point="isSafePoint"
            @save-and-exit="handleSaveAndExit"
            @abandon="requestAbandon"
            @exit-mid-room="handleExitMidRoom"
            @open-besace="uiStore.toggleBesace"
            @open-party="uiStore.toggleParty"
            @open-influences="uiStore.toggleLaws"
            @open-journal="uiStore.toggleJournal"
          />

          <!-- Drawers (right, absolute positioned) — a click outside all of them closes whichever is open -->
          <div ref="drawersEl">
            <!-- Inventory drawer -->
            <Transition name="slide">
              <InventoryDrawer
                v-if="showInventoryDrawer"
                :items="runStore.currentRun.inventoryItems ?? []"
                :run-id="runStore.currentRun.id"
                :capacity="runStore.currentRun.runItemCapacity ?? null"
                @close="uiStore.closeDrawer"
              />
            </Transition>

            <!-- Laws / influences popover -->
            <Transition name="slide">
                <LawsPopover
                  v-if="showLaws"
                  :run-id="runStore.currentRun.id"
                  :laws="runStore.currentRun.activePalaceLaws"
                  :room-climate="runStore.currentRun.currentRoom.activeClimate ?? runStore.currentRun.currentRoom.climate ?? null"
                  show-room-climate
                  :law-denial-enabled="runStore.currentRun.lawDenialEnabled ?? false"
                  :can-use-law-denial="runStore.currentRun.canUseLawDenial ?? false"
                  @close="uiStore.toggleLaws"
                  @revoke-law="runStore.removePalaceLaw"
                />
            </Transition>

            <!-- Party drawer -->
            <Transition name="slide">
              <PartyDrawer
                v-if="showPartyDrawer"
                :allies="runStore.currentRun.party?.members ?? null"
                :modifiers="runStore.currentRun.activeModifiers ?? null"
                :items="runStore.currentRun.inventoryItems ?? null"
                :calice-infini-enabled="runStore.currentRun.caliceInfiniEnabled ?? false"
                :can-use-calice-infini="runStore.currentRun.canUseCaliceInfini ?? false"
                @close="uiStore.closeDrawer"
              />
            </Transition>
          </div>

          <Teleport to="body">
            <JournalModal v-if="showJournalModal" @close="uiStore.closeDrawer" />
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
            @continue="handleEventContinue"
            @select-choice="handleSelectChoice"
          />
          <MerchantPanel
            v-else-if="runStore.lastOutcome.resolutionKind === 'TradeOffered'"
            :outcome="runStore.lastOutcome"
            :is-loading="runStore.isLoading"
            @continue="handleEventContinue"
            @select-choice="handleSelectChoice"
          />
          <EventOutcomePanel
            v-else
            :outcome="runStore.lastOutcome"
            :is-loading="runStore.isLoading"
            @continue="handleEventContinue"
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
          <section v-else class="phase-center">
            <p class="es-kicker">Récompense</p>
            <h3 class="es-h2">Une résonance demeure.</h3>
            <p class="es-lede es-dim">Le Palais rassemble ce que tu peux emporter.</p>
          </section>
        </NodeOverlay>
      </template>

      <!-- ── Combat phase ── -->
      <!-- Le T-RPG est l'unique scène de combat jouable. -->
      <template v-else-if="isCombatPhase && tacticalCombatStore.combat">
        <TacticalCombatScene
          :run-id="runStore.currentRun.id"
          :theme="runStore.currentRun.currentRoom?.theme"
          :catalog-room-key="runStore.currentRun.currentRoom?.catalogRoomKey ?? undefined"
          :room-name="runStore.currentRun.currentRoom?.catalogName ?? undefined"
          :room-id="runStore.currentRun.currentRoom?.id"
          @combat-completed="runStore.handleCombatCompleted"
          @combat-failed="runStore.handleCombatFailed"
          @combat-escaped="runStore.handleCombatEscaped"
        >
          <template #toolbar-extra>
            <RouterLink v-if="isWorkshopPlaytest" class="workshop-return workshop-return--inline" :to="{ name: 'map-editor' }">
              ‹ Retour à l’atelier
            </RouterLink>
            <SessionMenu inline />
          </template>
        </TacticalCombatScene>
      </template>

      <template v-else-if="isCombatPhase">
        <section class="phase-center">
          <p class="es-kicker">Combat tactique</p>
          <h3 class="es-h2">Le champ de bataille se met en place.</h3>
          <p class="es-lede es-dim">Préparation de l'ordre d'initiative…</p>
        </section>
      </template>

      <!-- ── Suspended ── -->
      <template v-else-if="runStore.gameplayPhase === 'Suspended'">
        <section class="phase-center">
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
        <section class="phase-center">
          <p class="es-kicker">{{ isWorkshopPlaytest ? 'Essai de carte terminé' : 'Run terminée' }}</p>
          <h3 class="es-h2">
            {{ isWorkshopPlaytest ? (runStore.isRunDefeat ? 'Rencontre perdue' : 'Salle testée') : (runStore.isRunDefeat ? 'Défaite définitive' : 'Le Tome se referme') }}
          </h3>
          <p v-if="isWorkshopPlaytest" class="es-lede es-dim">Ton brouillon reste disponible dans l’atelier.</p>
          <p v-else class="es-lede es-dim">
            {{ runStore.isRunDefeat ? 'Tous les alliés ont été vaincus. Cette run est perdue définitivement.' : 'La traversée est terminée. Le bilan détaillé sera intégré dans une prochaine version.' }}
          </p>
          <button
            class="es-btn"
            :class="runStore.isRunDefeat ? 'es-btn--danger' : 'es-btn--mint'"
            @click="handleLeaveRun"
          >
            {{ isWorkshopPlaytest ? 'Retour à l’atelier' : 'Quitter la run' }}
          </button>
        </section>
      </template>

      <!-- ── Micro-menu (Équipe/Statistiques/Grimoire/Équipement) ── -->
      <!-- Masqué en combat : ne doit apparaître qu'en exploration. -->
      <Teleport to="body">
        <TeamMicroMenu v-if="!isCombatPhase && !isWorkshopPlaytest" />
      </Teleport>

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
      <section class="phase-center">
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
.workshop-return {
  position: fixed;
  top: 50px;
  right: 12px;
  z-index: 31;
  border: 1px solid var(--line-soft, #4d5966);
  color: var(--ink, #e7edf4);
  background: #101522;
  border-radius: 6px;
  padding: .5rem .85rem;
  font-size: .8rem;
  text-decoration: none;
}
.workshop-return--inline {
  position: static;
  z-index: auto;
}
.workshop-return:focus-visible { outline: 2px solid #a9d8ec; outline-offset: 3px; }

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
