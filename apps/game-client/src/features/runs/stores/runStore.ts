import { isSpatialRun } from '../runLocation';
import { isDeveloperRunMode, type DeveloperTrainingSelection } from '../types/runTypes';
import { HALL_SERVANT_PROFILE } from '../../infinite-way/hallServant';
import type { StartRunResponse, DeveloperTrainingSetup } from '../types/runTypes';
import { defineStore } from 'pinia';
import { computed, ref, shallowRef } from 'vue';
import { rewardApi } from '../../rewards/api/rewardApi';
import {
  unwrapRewardOffer,
  unwrapRunFromSelectRewardResponse,
  unwrapGroundRewardId,
  type RewardOfferDto,
} from '../../rewards/types/rewardTypes';

import { runApi } from '../api/runApi';
import { useTacticalCombatStore } from '../../combat/stores/useTacticalCombatStore';
import type { TacticalCombatEventDto } from '../../combat/types/combatContracts';
import { combatApi } from '../../combat/api/combatApi';
import { getAccessToken, getAuthenticatedAccountId } from '../../account/authSession';
import { getSelectedCharacterId } from '../../account/selectedCharacter';
import {
  unwrapRunResponse,
  type NarrativeFragmentDto,
  type NpcDialogueViewDto,
  type PermanentItemCandidateDto,
  type ResolveCurrentEventResponse,
  type ResumableRunDto,
  type RunDto,
} from '../types/runTypes';

import { eventChoiceApi } from '../../events/api/eventChoiceApi';
import {
  unwrapChoiceResultFromEventChoiceResponse,
  unwrapNpcDialogueFromEventChoiceResponse,
  unwrapRunFromEventChoiceResponse,
  type CurrentEventChoiceResultDto,
} from '../../events/types/eventTypes';

export const demoPlayerId = '00000000-0000-0000-0000-000000000001';

export function getActivePlayerId(): string {
  return getAuthenticatedAccountId() ?? demoPlayerId;
}

// ---------------------------------------------------------------------------
// localStorage — suspended run persistence
// ---------------------------------------------------------------------------

const SUSPENDED_RUN_KEY = 'rpg:suspended_run_id';

function getSuspendedRunId(): string | null {
  try { return localStorage.getItem(SUSPENDED_RUN_KEY); } catch { return null; }
}

function setSuspendedRunId(runId: string): void {
  try { localStorage.setItem(SUSPENDED_RUN_KEY, runId); } catch {}
}

function clearSuspendedRunId(): void {
  try { localStorage.removeItem(SUSPENDED_RUN_KEY); } catch {}
}

export const useRunStore = defineStore('run', () => {
  // -------------------------------------------------------------------------
  // State
  // -------------------------------------------------------------------------

  const currentRun = shallowRef<RunDto | null>(null);
  const pendingRewardOffer = ref<RewardOfferDto | null>(null);
  const lastOutcome = ref<ResolveCurrentEventResponse['outcome'] | null>(null);
  const npcDialogue = ref<NpcDialogueViewDto | null>(null);
  const npcDialogueEchoes = ref<NarrativeFragmentDto[]>([]);
  const npcDialogueEnded = ref(false);
  const lastChoiceResult = ref<CurrentEventChoiceResultDto | null>(null);

  const isConfirmingRoomExit = ref(false);

  const permanentItemCandidates = ref<PermanentItemCandidateDto[]>([]);
  const isPermanentItemSelectionResolved = ref(false);
  const isLoadingPermanentItemCandidates = ref(false);

  const resumableRun = shallowRef<ResumableRunDto | null>(null);
  const isLoadingResumableRun = ref(false);
  const isSavingAndExiting = ref(false);
  const isExitingMidRoom = ref(false);
  const isAbandoningRun = ref(false);
  const runActionError = ref<string | null>(null);
  const groundPickupNotice = ref<string | null>(null);
  const pendingGroundPickupIds = ref<string[]>([]);

  // A fast enemy or a periodic effect may settle a fight before the board mounts.
  // Show the already resolved opening in this run before handing off to its result.
  const terminalOpening = shallowRef<{ runId: string; combatId: string } | null>(null);

  const isLoading = ref(false);
  const error = ref<string | null>(null);

  // -------------------------------------------------------------------------
  // Computed
  // -------------------------------------------------------------------------

  const currentRoom = computed(() => currentRun.value?.currentRoom ?? null);

  const isRunDefeat = computed(() =>
    currentRun.value?.status === 'Failed'
      || (currentRun.value?.status === 'Resolved' && currentRun.value.outcome === 'Defeat'),
  );

  const isRunResolved = computed(() =>
    currentRun.value?.status === 'Resolved'
      || currentRun.value?.status === 'Completed'
      || currentRun.value?.status === 'Failed',
  );

  const shouldShowRunFailedPanel = computed(() => isRunDefeat.value);

  const shouldReviewTerminalOpening = computed(() => {
    const opening = terminalOpening.value;
    return opening != null && opening.runId === currentRun.value?.id
      && useTacticalCombatStore().combat?.id === opening.combatId;
  });
  const shouldShowCombatScene = computed(() =>
    Boolean(currentRun.value?.activeCombatId) || shouldReviewTerminalOpening.value,
  );

  const shouldShowRewardPanel = computed(() =>
    Boolean(pendingRewardOffer.value || currentRun.value?.pendingRewardOfferId),
  );

  const shouldShowRunMap = computed(() =>
    Boolean(currentRun.value) &&
    !isRunResolved.value &&
    !shouldShowCombatScene.value &&
    !shouldShowRewardPanel.value,
  );

  const gameplayPhase = computed(() => {
    if (!currentRun.value) return 'Loading';
    if (shouldReviewTerminalOpening.value) return 'Combat';

    if (isRunResolved.value) {
      if (permanentItemCandidates.value.length > 0 && !isPermanentItemSelectionResolved.value) {
        return 'ItemSelection';
      }
      return 'Completed';
    }

    if (currentRun.value.status === 'Suspended') {
      return 'Suspended';
    }

    if (shouldShowCombatScene.value) {
      return 'Combat';
    }

    if (shouldShowRewardPanel.value) {
      return 'Reward';
    }

    if (npcDialogue.value || npcDialogueEnded.value) return 'NpcDialogue';
    if (lastOutcome.value?.primaryEventType === 'Npc') return 'NpcDialogue';
    if (lastChoiceResult.value) return 'EventChoiceResult';
    if (lastOutcome.value) return 'EventOutcome';

    return 'Map';
  });

  // -------------------------------------------------------------------------
  // Helpers
  // -------------------------------------------------------------------------

  function resetNpcDialogue() {
    npcDialogue.value = null;
    npcDialogueEchoes.value = [];
    npcDialogueEnded.value = false;
  }

  async function execute(action: () => Promise<void>) {
    isLoading.value = true;
    error.value = null;
    try {
      await action();
      await refreshPermanentItemCandidatesIfNeeded();
    } catch (caught) {
      error.value = caught instanceof Error
        ? caught.message
        : 'Une erreur inconnue est survenue.';
    } finally {
      isLoading.value = false;
    }
  }

  // Fetches permanent-item candidates once a run has actually ended (Completed/Failed).
  // Guarded so it only fires the network call the first time a terminal state is seen —
  // every subsequent execute() call after that is a cheap no-op.
  async function refreshPermanentItemCandidatesIfNeeded() {
    if (!currentRun.value || isSpatialRun(currentRun.value)) return;
    if (isPermanentItemSelectionResolved.value) return;
    if (permanentItemCandidates.value.length > 0) return;

    if (!isRunResolved.value) return;

    isLoadingPermanentItemCandidates.value = true;
    try {
      const response = await runApi.getPermanentItemCandidates(currentRun.value.id);
      permanentItemCandidates.value = response.candidates;
      if (response.candidates.length === 0) {
        isPermanentItemSelectionResolved.value = true;
      }
    } finally {
      isLoadingPermanentItemCandidates.value = false;
    }
  }

  /**
   * Grants ONE run-found item as a permanent keepsake right away, outside of the end-of-run
   * selection ceremony — the shortcut behind "équiper un objet trouvé cette run" (Besace calls
   * this right before equipItem, since equipping has always required permanent ownership on
   * the server). Deliberately does NOT touch `isPermanentItemSelectionResolved`: unlike
   * `confirmPermanentItemSelection` below, this can fire many times over the course of a run and
   * must never short-circuit the real end-of-run screen for every OTHER eligible item found
   * later. Same underlying endpoint, same idempotent domain rule (no-op if already owned).
   */
  async function grantPermanentItem(itemDefinitionKey: string, characterId: string) {
    if (!currentRun.value) return;

    await execute(async () => {
      await runApi.confirmPermanentItemSelection(
        currentRun.value!.id, [itemDefinitionKey], characterId,
      );
    });
  }

  async function confirmPermanentItemSelection(itemDefinitionKeys: string[]) {
    if (!currentRun.value) return;

    await execute(async () => {
      await runApi.confirmPermanentItemSelection(currentRun.value!.id, itemDefinitionKeys);
      isPermanentItemSelectionResolved.value = true;
    });
  }

  async function removePalaceLaw(lawKey: string) {
    if (!currentRun.value) return;

    await execute(async () => {
      const response = await runApi.removePalaceLaw(currentRun.value!.id, lawKey);
      currentRun.value = unwrapRunResponse(response);
    });
  }

  function inspectInfiniteWayGroundItem(groundItemId: string) {
    const room = currentRun.value?.currentRoom;
    if (room?.state !== 'Active'
      || !room.groundItems?.some(item => item.id === groundItemId)) return;
    if (!pendingGroundPickupIds.value.includes(groundItemId))
      pendingGroundPickupIds.value = [...pendingGroundPickupIds.value, groundItemId];
  }

  async function swapGroundItem(groundItemId: string, heldItemId: string) {
    if (!currentRun.value) return;

    await execute(async () => {
      const response = await runApi.swapGroundItem(
        currentRun.value!.id,
        groundItemId,
        heldItemId,
      );
      currentRun.value = unwrapRunResponse(response);
      pendingGroundPickupIds.value = pendingGroundPickupIds.value
        .filter((itemId) => itemId !== groundItemId);
      groundPickupNotice.value = pendingGroundPickupIds.value.length > 0
        ? 'Pas de place dans la Besace : choisissez l’objet à conserver.'
        : 'Objet échangé. L’objet écarté reste au sol.';
    });
  }

  function keepInventoryForGroundItem(groundItemId: string) {
    pendingGroundPickupIds.value = pendingGroundPickupIds.value
      .filter((itemId) => itemId !== groundItemId);
    groundPickupNotice.value = pendingGroundPickupIds.value.length > 0
      ? 'Pas de place dans la Besace : choisissez l’objet à conserver.'
      : 'Objet laissé au sol.';
  }

  async function resolveSelectedNodeIfAny() {
    if (currentRun.value?.currentRoom?.state !== 'NodeSelected') return;
    if (currentRun.value.activeCombatId) {
      const tactical = useTacticalCombatStore();
      if (tactical.combat?.id !== currentRun.value.activeCombatId) {
        tactical.setCombat(await combatApi.getCurrentTacticalCombat(currentRun.value.id));
      }
      return;
    }

    const resolveResponse = await runApi.resolveCurrentEvent(currentRun.value.id);
    currentRun.value = resolveResponse.run;
    lastOutcome.value = resolveResponse.outcome;
    npcDialogue.value = resolveResponse.npcDialogue ?? null;
    npcDialogueEchoes.value = [];
    npcDialogueEnded.value = false;
    if (resolveResponse.tacticalCombat) {
      const tactical = useTacticalCombatStore();
      tactical.setCombat(resolveResponse.tacticalCombat);
      if (resolveResponse.tacticalCombat.status !== 'Active' && resolveResponse.tacticalEvents?.length) {
        terminalOpening.value = { runId: resolveResponse.run.id, combatId: resolveResponse.tacticalCombat.id };
      }

      // Quand la créature la plus rapide ouvre le bal, le serveur a déjà joué son tour : il
      // reste à le montrer, sans quoi le joueur reprend la main devant un plateau qui a bougé
      // sans lui.
      void tactical.playOpening(
        resolveResponse.tacticalEvents ?? [], resolveResponse.tacticalCombat);
    } else if (resolveResponse.run.activeCombatId) {
      // The run is the source of truth for the phase. A contact response can legitimately reach
      // the browser without the embedded tactical snapshot (for example after an intermediary
      // strips an optional payload). Entering Combat with an empty tactical store leaves the UI
      // forever on "Le champ de bataille se met en place". Rehydrate through the dedicated GET,
      // the same path used when a run containing an active combat is reopened.
      const tactical = useTacticalCombatStore();
      const opened = await combatApi.getCurrentTacticalCombat(resolveResponse.run.id);
      tactical.setCombat(opened);
      tactical.playOpening(resolveResponse.tacticalEvents ?? [], opened);
    }

    await refreshPendingRewardIfNeeded();
  }

  async function enterNode(nodeId: string) {
    if (!currentRun.value) return;

    await execute(async () => {
      const enterResponse = await runApi.enterNode(currentRun.value!.id, nodeId);
      currentRun.value = unwrapRunResponse(enterResponse);

      await resolveSelectedNodeIfAny();
    });
  }

  async function useCaliceInfini(targetCombatantId?: string | null) {
    if (!currentRun.value) return;

    await execute(async () => {
      const response = await runApi.useCaliceInfini(currentRun.value!.id, targetCombatantId);
      currentRun.value = unwrapRunResponse(response);
    });
  }

  /** Re-applies equipment-derived stats to the active Run. No-op outside a Run. */
  async function syncPartyStats() {
    if (!currentRun.value) return;

    await execute(async () => {
      const response = await runApi.syncPartyStats(currentRun.value!.id);
      currentRun.value = unwrapRunResponse(response);
    });
  }

  async function applyPartyTalents(characterId: string, talentKeys: string[]): Promise<boolean> {
    const run = currentRun.value;
    if (!run || run.status !== 'Active' || gameplayPhase.value !== 'Map' || isLoading.value
      || !run.party?.members.some(member => member.id === characterId && member.talentTree)) return false;

    let updated = false;
    await execute(async () => {
      const response = await runApi.updatePartyTalents(run.id, characterId, talentKeys);
      if (currentRun.value?.id !== run.id) return;
      currentRun.value = unwrapRunResponse(response);
      updated = true;
    });
    return updated;
  }

  async function refreshPendingRewardIfNeeded() {
    if (!currentRun.value?.pendingRewardOfferId || isSpatialRun(currentRun.value)) {
      pendingRewardOffer.value = null;
      return;
    }
    const response = await rewardApi.getPendingReward(currentRun.value.id);
    pendingRewardOffer.value = unwrapRewardOffer(response);
  }

  // Avance la room si l'état le permet (non-boss reward selected → continue).
  async function progressRunInlineIfReady() {
    if (!currentRun.value) return;

    if (pendingRewardOffer.value || currentRun.value.pendingRewardOfferId) return;

    const response = await runApi.progressRun(currentRun.value.id);
    currentRun.value = unwrapRunResponse(response);
  }

  // -------------------------------------------------------------------------
  // Run lifecycle
  // -------------------------------------------------------------------------

  async function activateStartedRun(run: RunDto, animateOpening = false, openingEvents: TacticalCombatEventDto[] = [],
    terminalTraining?: StartRunResponse['terminalTrainingOpening']) {
    // Training can arrive with an already-active fight. Fetch it before exposing
    // the run so navigation cannot get stuck in the combat preparation screen.
    const openedCombat = terminalTraining
      ?? (run.activeCombatId && !isSpatialRun(run) ? await combatApi.getCurrentTacticalCombat(run.id) : null);
    terminalOpening.value = terminalTraining && openingEvents.length
      ? { runId: run.id, combatId: terminalTraining.id } : null;
    lastChoiceResult.value = null;
    currentRun.value = run;
    pendingRewardOffer.value = null;
    pendingGroundPickupIds.value = [];
    groundPickupNotice.value = null;
    lastOutcome.value = null;
    resetNpcDialogue();
    const tactical = useTacticalCombatStore();
    if (openedCombat) {
      tactical.setCombat(openedCombat);
      if (animateOpening) tactical.playOpening(openingEvents, openedCombat);
    } else tactical.clearCombat();
    permanentItemCandidates.value = [];
    isPermanentItemSelectionResolved.value = false;

    await refreshPendingRewardIfNeeded();
  }

  async function startRun() {
    await execute(async () => {
      // Vider currentRun avant l'appel pour que, si l'API échoue,
      // le composant appelant ne navigue pas vers l'ancienne run.
      currentRun.value = null;

      const playerId = getActivePlayerId();
      const characterId = getSelectedCharacterId() ?? undefined;
      const response = await runApi.startRun(playerId, characterId);
      const run = unwrapRunResponse(response);
      await activateStartedRun(run);
    });
  }

  async function findDeveloperSandbox() {
    await execute(async () => {
      currentRun.value = null;
      const characterId = getSelectedCharacterId();
      const accessToken = getAccessToken();
      if (!characterId || !accessToken)
        throw new Error('Une session et un personnage sont requis pour rejoindre l’Île des développeurs.');

      const response = await runApi.getDeveloperSandbox(characterId, accessToken);
      if (response.run) await activateStartedRun(response.run);
    });
  }

  async function resetDeveloperSandbox(selection?: DeveloperTrainingSelection) {
    await execute(async () => {
      const characterId = getSelectedCharacterId();
      const accessToken = getAccessToken();
      if (!characterId || !accessToken)
        throw new Error('Une session et un personnage sont requis pour rejoindre l’Île des développeurs.');

      const response = selection
        ? await runApi.resetDeveloperSandbox(characterId, accessToken, selection)
        : await runApi.resetDeveloperSandbox(characterId, accessToken);
      const run = unwrapRunResponse(response);
      await activateStartedRun(run, true, response.combatOpeningEvents);
    });
  }

  async function startHallTraining(runId: string, setup: DeveloperTrainingSetup): Promise<string | null> {
    let trainingRunId: string | null = null;
    await execute(async () => {
      const accessToken = getAccessToken();
      if (!accessToken) throw new Error('Une session développeur est requise pour rejoindre l’Île.');
      const response = await runApi.startHallTraining(runId, setup, accessToken);
      const run = unwrapRunResponse(response);
      await activateStartedRun(run, true, response.combatOpeningEvents, response.terminalTrainingOpening);
      trainingRunId = run.id;
    });
    return trainingRunId;
  }

  async function loadRun(runId: string) {
    terminalOpening.value = null;
    await execute(async () => {
      // Auto-resume suspended runs
      const initialResponse = await runApi.getRun(runId);
      const initialRun = unwrapRunResponse(initialResponse);

      // The Hall route owns spatial movement, combat and rewards. Loading its
      // authoritative mode must not touch the old node graph's lifecycle APIs.
      if (isSpatialRun(initialRun)) {
        await activateStartedRun(initialRun);
        return;
      }

      if (initialRun.status === 'Suspended') {
        await runApi.resumeRun(runId);
      }

      const response = await runApi.getRun(runId);
      const run = unwrapRunResponse(response);

      lastChoiceResult.value = null;
      currentRun.value = run;
      resetNpcDialogue();

      const room = run.currentRoom;
      // The recovery was saved with the node. Refresh the scene, not the action.
      const rest = room?.state === 'NodeResolved' && room.nodes?.find(node =>
        node.row === room.currentNodeDepth && node.state === 'Resolved' && node.type === 'Rest');
      lastOutcome.value = run.hallCrackedTrayOutcome ?? (rest ? {
        nodeId: rest.id,
        eventTypes: ['Rest'],
        primaryEventType: 'Rest',
        resolutionKind: 'RestResolved',
        riskLevel: rest.riskLevel,
        rewardProfile: rest.rewardProfile,
        title: 'Une halte au coin du feu',
        description: 'La récupération est déjà enregistrée. Tu peux reprendre la traversée.',
        requiresPlayerChoice: false,
      } : null);

      const tactical = useTacticalCombatStore();
      if (run.activeCombatId) {
        tactical.setCombat(await combatApi.getCurrentTacticalCombat(run.id));
      } else {
        tactical.clearCombat();
      }

      if (room?.state === 'NodeSelected' && room.nodes.some(node =>
        node.state === 'Selected' && node.rewardProfile === HALL_SERVANT_PROFILE)) {
        await resolveSelectedNodeIfAny();
      }
      await refreshPendingRewardIfNeeded();
    });
  }

  // -------------------------------------------------------------------------
  // Map / node actions
  // -------------------------------------------------------------------------

  async function progressRun() {
    if (!currentRun.value) return;

    await execute(async () => {
      await refreshPendingRewardIfNeeded();

      if (pendingRewardOffer.value || currentRun.value?.pendingRewardOfferId) {
        throw new Error('Une récompense est en attente : choisis une faveur avant de progresser.');
      }

      const response = await runApi.progressRun(currentRun.value!.id);

      lastChoiceResult.value = null;
      currentRun.value = unwrapRunResponse(response);
      lastOutcome.value = null;
      resetNpcDialogue();

      await refreshPendingRewardIfNeeded();
    });
  }

  // -------------------------------------------------------------------------
  // Combat
  // -------------------------------------------------------------------------

  async function handleCombatCompleted() {
    if (!currentRun.value) return;

    await execute(async () => {
      const response = await runApi.getRun(currentRun.value!.id);
      const run = unwrapRunResponse(response);

      lastChoiceResult.value = null;
      currentRun.value = run;
      terminalOpening.value = null;
      useTacticalCombatStore().clearCombat();
      lastOutcome.value = null;

      await refreshPendingRewardIfNeeded();
      if (run.status === 'Active') await progressRunInlineIfReady();
    });
  }

  async function handleCombatFailed() {
    if (!currentRun.value) return;

    await execute(async () => {
      const response = await runApi.getRun(currentRun.value!.id);
      const run = unwrapRunResponse(response);

      lastChoiceResult.value = null;
      currentRun.value = run;
      terminalOpening.value = null;
      useTacticalCombatStore().clearCombat();
      lastOutcome.value = null;
      pendingRewardOffer.value = null;
    });
  }

  async function handleCombatEscaped() {
    if (!currentRun.value) return;

    await execute(async () => {
      const response = await runApi.getRun(currentRun.value!.id);
      currentRun.value = unwrapRunResponse(response);
      terminalOpening.value = null;
      useTacticalCombatStore().clearCombat();
      lastOutcome.value = {
        nodeId: '',
        eventTypes: ['Combat'],
        primaryEventType: 'Combat',
        title: 'Fuite réussie',
        description: 'L’équipe évacue la salle. L’événement est résolu sans récompense.',
        resolutionKind: 'Escaped',
        riskLevel: 0,
        rewardProfile: 'none',
        requiresPlayerChoice: false,
      };
      pendingRewardOffer.value = null;
    });
  }

  // -------------------------------------------------------------------------
  // Rewards
  // -------------------------------------------------------------------------

  async function openEntranceMerchant() {
    const run = currentRun.value;
    if (!run?.currentRoom.canOpenEntranceMerchant || gameplayPhase.value !== 'Map' || isLoading.value) return;
    await execute(async () => {
      const response = await runApi.openEntranceMerchant(run.id, run.currentRoom.id);
      if (currentRun.value?.id !== run.id) return;
      currentRun.value = response.run;
      pendingRewardOffer.value = response.rewardOffer;
    });
  }

  async function resolvePalace(offerId: string, choiceId: string, requestId: string) {
    const run = currentRun.value;
    if (!run?.ambience || gameplayPhase.value !== 'Map' || isLoading.value) return;
    await execute(async () => {
      const updated = await runApi.resolvePalace(run, offerId, choiceId, requestId);
      const live = currentRun.value;
      if (live?.id === run.id && live.currentRoom.id === run.currentRoom.id
        && (updated.revision ?? 0) >= (live.revision ?? 0)) currentRun.value = updated;
    });
  }

  async function useHallExitRest() {
    const run = currentRun.value;
    if (!run?.currentRoom.canUseHallExitRest || gameplayPhase.value !== 'Map' || isLoading.value) return false;
    let used = false;
    await execute(async () => {
      const updated = await runApi.useHallExitRest(run.id, run.currentRoom.id);
      if (currentRun.value?.id !== run.id || currentRun.value.currentRoom.id !== run.currentRoom.id) return;
      currentRun.value = updated;
      used = true;
    });
    return used;
  }

  async function claimHallTreasure(nodeId: string): Promise<number | null> {
    const run = currentRun.value;
    if (!run?.currentRoom.hallTreasures?.some(site => site.nodeId === nodeId && site.canClaim)
      || gameplayPhase.value !== 'Map' || isLoading.value) return null;
    let awarded: number | null = null;
    await execute(async () => {
      const result = await runApi.claimHallTreasure(run.id, run.currentRoom.id, nodeId);
      if (currentRun.value?.id !== run.id || currentRun.value.currentRoom.id !== run.currentRoom.id) return;
      currentRun.value = result.run;
      awarded = result.palaceShardsAwarded;
    });
    return awarded;
  }

  async function selectReward(optionId: string) {
    if (!currentRun.value || !pendingRewardOffer.value) return;

    const entranceVisit = pendingRewardOffer.value.source === 'EntranceMerchant';
    await execute(async () => {
      const selectResponse = await rewardApi.selectReward(currentRun.value!.id, {
        choiceId: optionId,
      });

      pendingRewardOffer.value = null;

      const runFromResponse = unwrapRunFromSelectRewardResponse(selectResponse);
      if (runFromResponse) {
        currentRun.value = runFromResponse;
      } else {
        const runResponse = await runApi.getRun(currentRun.value!.id);
        currentRun.value = unwrapRunResponse(runResponse);
      }

      lastChoiceResult.value = null;
      lastOutcome.value = null;

      await refreshPendingRewardIfNeeded();

      // Le serveur a bien attribué la récompense, mais elle reste au sol si la
      // Besace ne pouvait pas la prendre. Ouvre l'échange une fois de retour sur la carte.
      const groundItemId = unwrapGroundRewardId(selectResponse);
      if (!entranceVisit) await progressRunInlineIfReady();
      if (groundItemId) inspectInfiniteWayGroundItem(groundItemId);
    });
  }

  // -------------------------------------------------------------------------
  // Room exit
  // -------------------------------------------------------------------------

  /** Confirms the exit or receives its already-resolved combat opening. */
  async function confirmRoomExit(nodeId: string, completedDuelId?: string): Promise<boolean> {
    const from = currentRun.value;
    if (!from || isConfirmingRoomExit.value) return false;

    isConfirmingRoomExit.value = true;
    error.value = null;
    const stillAtExit = () => currentRun.value?.id === from.id
      && currentRun.value.currentRoom.id === from.currentRoom.id;

    try {
      const response = await runApi.confirmRoomExit(from.id, nodeId, ...(completedDuelId ? [completedDuelId] as const : []));
      const run = unwrapRunResponse(response);
      if (!stillAtExit()) return false;
      const opened = response.tacticalCombat ?? (run.activeCombatId
        ? await combatApi.getCurrentTacticalCombat(run.id) : null);
      if (!stillAtExit()) return false;
      const newGuard = response.hallExitGuardStarted === true && opened !== null;
      if (opened) {
        const tactical = useTacticalCombatStore();
        tactical.setCombat(opened);
        if (newGuard) {
          if (opened.status !== 'Active' && response.tacticalEvents?.length) {
            terminalOpening.value = { runId: run.id, combatId: opened.id };
          }
          tactical.playOpening(response.tacticalEvents ?? [], opened);
        }
      }
      if (completedDuelId && !opened && run.currentRoom.id !== from.currentRoom.id) {
        useTacticalCombatStore().clearCombat();
        terminalOpening.value = null;
      }
      currentRun.value = run;
      lastOutcome.value = null;
      resetNpcDialogue();
      lastChoiceResult.value = null;
      return newGuard;
    } catch (caught) {
      if (stillAtExit()) error.value = caught instanceof Error
        ? caught.message
        : 'Impossible de franchir cette sortie.';
      return false;
    } finally {
      isConfirmingRoomExit.value = false;
    }
  }

  // -------------------------------------------------------------------------
  // Open run recovery (backend-authoritative, localStorage-compatible)
  // -------------------------------------------------------------------------

  async function loadResumableRun() {
    isLoadingResumableRun.value = true;
    error.value = null;
    runActionError.value = null;
    try {
      let run: RunDto | null = null;
      const cachedRunId = getSuspendedRunId();

      if (cachedRunId) {
        try {
          const cachedResponse = await runApi.getRun(cachedRunId);
          const cachedRun = unwrapRunResponse(cachedResponse);
          if (cachedRun.playerId === getActivePlayerId() && !isDeveloperRunMode(cachedRun.mode) &&
              (cachedRun.status === 'Active' || cachedRun.status === 'Suspended')) {
            run = cachedRun;
          }
        } catch {
          // The cache is only a hint. A backend lookup below repairs missing or stale browser state.
        }
      }

      if (!run) {
        const response = await runApi.getOpenRun(getActivePlayerId());
        run = response.run;
      }

      if (!run || isDeveloperRunMode(run.mode) || (run.status !== 'Active' && run.status !== 'Suspended')) {
        clearSuspendedRunId();
        resumableRun.value = null;
        return;
      }

      setSuspendedRunId(run.id);
      resumableRun.value = {
        id: run.id,
        seed: run.seed,
        savedAt: run.savedAt ?? '',
        currentRoomNumber: run.currentRoomNumber,
        status: run.status,
      };
    } catch (caught) {
      clearSuspendedRunId();
      resumableRun.value = null;
      error.value = caught instanceof Error
        ? caught.message
        : 'Impossible de rechercher la traversée en cours.';
    } finally {
      isLoadingResumableRun.value = false;
    }
  }

  async function saveAndExitCurrentRun(): Promise<boolean> {
    if (!currentRun.value) return false;
    const runId = currentRun.value.id;

    isSavingAndExiting.value = true;
    runActionError.value = null;

    try {
      const response = await runApi.saveAndExitRun(runId);
      const run = unwrapRunResponse(response);

      // La reprise de l’Île passe par son propre point d’entrée et son API.
      if (!isDeveloperRunMode(run.mode)) {
        setSuspendedRunId(run.id);
        resumableRun.value = {
          id: run.id,
          seed: run.seed,
          savedAt: run.savedAt ?? new Date().toISOString(),
          currentRoomNumber: run.currentRoomNumber,
          status: run.status,
        };
      }

      clearCurrentRun();
      return true;
    } catch (caught) {
      runActionError.value = caught instanceof Error
        ? caught.message
        : 'Impossible de sauvegarder la run.';
      return false;
    } finally {
      isSavingAndExiting.value = false;
    }
  }

  async function exitMidRoom(): Promise<boolean> {
    if (!currentRun.value) return false;
    const runId = currentRun.value.id;

    isExitingMidRoom.value = true;
    runActionError.value = null;

    try {
      const response = await runApi.exitMidRoom(runId);
      const run = unwrapRunResponse(response);

      // La reprise de l’Île passe par son propre point d’entrée et son API.
      if (!isDeveloperRunMode(run.mode)) {
        setSuspendedRunId(run.id);
        resumableRun.value = {
          id: run.id,
          seed: run.seed,
          savedAt: run.savedAt ?? new Date().toISOString(),
          currentRoomNumber: run.currentRoomNumber,
          status: run.status,
        };
      }

      clearCurrentRun();
      return true;
    } catch (caught) {
      runActionError.value = caught instanceof Error
        ? caught.message
        : 'Impossible de quitter la salle.';
      return false;
    } finally {
      isExitingMidRoom.value = false;
    }
  }

  async function abandonRunById(runId: string): Promise<boolean> {
    isAbandoningRun.value = true;
    runActionError.value = null;

    try {
      await runApi.abandonRun(runId);

      if (getSuspendedRunId() === runId) clearSuspendedRunId();
      if (resumableRun.value?.id === runId) {
        resumableRun.value = null;
      }

      if (currentRun.value?.id === runId) {
        clearCurrentRun();
      }
      return true;
    } catch (caught) {
      runActionError.value = caught instanceof Error
        ? caught.message
        : 'Impossible d\'abandonner la run.';
      return false;
    } finally {
      isAbandoningRun.value = false;
    }
  }

  async function abandonCurrentRun(): Promise<boolean> {
    return currentRun.value
      ? abandonRunById(currentRun.value.id)
      : false;
  }

  async function abandonResumableRun(): Promise<boolean> {
    return resumableRun.value
      ? abandonRunById(resumableRun.value.id)
      : false;
  }

  function clearCurrentRun() {
    terminalOpening.value = null;
    currentRun.value = null;
    pendingRewardOffer.value = null;
    pendingGroundPickupIds.value = [];
    groundPickupNotice.value = null;
    lastOutcome.value = null;
    resetNpcDialogue();
    useTacticalCombatStore().clearCombat();
    lastChoiceResult.value = null;
    error.value = null;
    permanentItemCandidates.value = [];
    isPermanentItemSelectionResolved.value = false;
  }

  function clearForLogout() {
    clearSuspendedRunId();
    resumableRun.value = null;
    runActionError.value = null;
    clearCurrentRun();
  }

  // -------------------------------------------------------------------------
  // Event choices / outcome
  // -------------------------------------------------------------------------

  async function continueAfterOutcome() {
    if (!lastOutcome.value) return;

    // Him'Lit (FinalBoss) starts combat in the SAME resolveCurrentEvent response as
    // his taunt lines — unlike every other node type, where narrative and combat are
    // two separate steps. When that's the case, "Continue" just needs to dismiss the
    // narrative outcome to reveal the already-active combat; calling progressRun()
    // here would hit a command that assumes no combat is running yet and does
    // nothing, leaving the button appearing broken.
    if (currentRun.value?.activeCombatId) {
      lastOutcome.value = null;
      return;
    }

    await progressRun();
  }

  async function continueAfterChoiceResult() {
    if (!lastChoiceResult.value) return;
    await progressRun();
  }

  async function selectCurrentEventChoice(choiceId: string) {
    if (!currentRun.value || !lastOutcome.value) return;

    await execute(async () => {
      const response = await eventChoiceApi.chooseCurrentEventOption(
        currentRun.value!.id,
        { choiceId, optionId: choiceId, eventChoiceId: choiceId },
      );

      const run = unwrapRunFromEventChoiceResponse(response);
      const choiceResult = unwrapChoiceResultFromEventChoiceResponse(response);

      if (run) {
        currentRun.value = run;
      } else {
        const runResponse = await runApi.getRun(currentRun.value!.id);
        currentRun.value = unwrapRunResponse(runResponse);
      }

      lastChoiceResult.value = choiceResult;
      lastOutcome.value = null;

      await refreshPendingRewardIfNeeded();
    });
  }

  // -------------------------------------------------------------------------
  // NPC dialogue
  // -------------------------------------------------------------------------

  async function selectNpcDialogueChoice(choiceId: string) {
    if (!currentRun.value) return;

    await execute(async () => {
      const response = await eventChoiceApi.chooseCurrentEventOption(
        currentRun.value!.id,
        { choiceId, optionId: choiceId, eventChoiceId: choiceId },
      );

      const run = unwrapRunFromEventChoiceResponse(response);
      const choiceResult = unwrapChoiceResultFromEventChoiceResponse(response);
      const dialogue = unwrapNpcDialogueFromEventChoiceResponse(response);

      if (run) {
        currentRun.value = run;
      } else {
        const runResponse = await runApi.getRun(currentRun.value!.id);
        currentRun.value = unwrapRunResponse(runResponse);
      }

      npcDialogueEchoes.value = choiceResult?.narrativeFragments ?? [];

      if (dialogue) {
        npcDialogue.value = dialogue;
        npcDialogueEnded.value = false;
      } else {
        npcDialogue.value = null;
        npcDialogueEnded.value = true;
      }

      await refreshPendingRewardIfNeeded();
    });
  }

  async function continueAfterNpcDialogue() {
    resetNpcDialogue();
    await progressRun();
  }

  // -------------------------------------------------------------------------
  // Loads
  // -------------------------------------------------------------------------

  async function loadPendingReward() {
    if (!currentRun.value) return;
    await execute(async () => {
      await refreshPendingRewardIfNeeded();
    });
  }

  // -------------------------------------------------------------------------
  // Exports
  // -------------------------------------------------------------------------

  return {
    currentRun,
    currentRoom,
    lastOutcome,
    lastChoiceResult,
    npcDialogue,
    npcDialogueEchoes,
    npcDialogueEnded,
    pendingRewardOffer,
    isConfirmingRoomExit,
    shouldShowCombatScene,
    shouldShowRewardPanel,
    shouldShowRunMap,
    shouldShowRunFailedPanel,
    isRunDefeat,
    gameplayPhase,
    isLoading,
    error,
    permanentItemCandidates,
    isPermanentItemSelectionResolved,
    isLoadingPermanentItemCandidates,

    startRun,
    findDeveloperSandbox,
    resetDeveloperSandbox,
    startHallTraining,
    loadRun,
    progressRun,
    loadPendingReward,
    selectReward,
    openEntranceMerchant,
    resolvePalace,
    useHallExitRest,
    claimHallTreasure,
    handleCombatCompleted,
    handleCombatFailed,
    handleCombatEscaped,
    refreshPendingRewardIfNeeded,
    continueAfterOutcome,
    continueAfterChoiceResult,
    selectCurrentEventChoice,
    selectNpcDialogueChoice,
    continueAfterNpcDialogue,
    confirmRoomExit,
    confirmPermanentItemSelection,
    grantPermanentItem,
    removePalaceLaw,
    swapGroundItem,
    keepInventoryForGroundItem,
    inspectInfiniteWayGroundItem,
    enterNode,
    useCaliceInfini,
    syncPartyStats,
    applyPartyTalents,

    resumableRun,
    isLoadingResumableRun,
    isSavingAndExiting,
    isExitingMidRoom,
    isAbandoningRun,
    runActionError,
    groundPickupNotice,
    pendingGroundPickupIds,
    loadResumableRun,
    saveAndExitCurrentRun,
    exitMidRoom,
    abandonCurrentRun,
    abandonResumableRun,
    clearCurrentRun,
    clearForLogout,
  };
});
