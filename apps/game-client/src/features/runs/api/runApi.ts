import { gameEngineApi } from '../../../shared/api/gameEngineApi';

import type { RewardOfferDto } from '../../rewards/types/rewardTypes';

import type {
  ConfirmPermanentItemSelectionResponse,
  ConfirmRoomExitResponse,
  DeveloperTrainingScenario,
  DeveloperTrainingSelection,
  DeveloperTrainingSetup,
  GetOpenRunResponse,
  HallEncounterPreviewsResponse,
  HallTreasureClaimResponse,
  GetPermanentItemCandidatesResponse,
  ResolveCurrentEventResponse,
  RunResponse,
  RunDto,
  StartRunResponse,
  SwapGroundItemResponse,
} from '../types/runTypes';

export const runApi = {
  /** Lance une nouvelle traversée. */
  startRun(playerId: string, characterId?: string, difficultyLevel?: number) {
    const body = {
      playerId,
      ...(characterId === undefined ? {} : { characterId }),
      ...(difficultyLevel === undefined ? {} : { difficultyLevel }),
    };
    return gameEngineApi.post<StartRunResponse>('/api/v2/runs', body);
  },

  getDeveloperSandbox(characterId: string, accessToken: string) {
    return gameEngineApi.getWithHeaders<GetOpenRunResponse>(
      `/api/dev/v2/sandboxes/current?characterId=${encodeURIComponent(characterId)}`,
      { Authorization: `Bearer ${accessToken}` },
    );
  },

  resetDeveloperSandbox(characterId: string, accessToken: string, selection?: DeveloperTrainingSelection) {
    const setup = typeof selection === 'object' ? selection : undefined;
    const scenario = typeof selection === 'string' ? selection : undefined;
    return gameEngineApi.postWithHeaders<StartRunResponse, {
      characterId: string; scenario?: DeveloperTrainingScenario; setup?: DeveloperTrainingSetup;
    }>(
      '/api/dev/v2/sandboxes/reset',
      { characterId, ...(scenario && { scenario }), ...(setup && { setup }) },
      { Authorization: `Bearer ${accessToken}` },
    );
  },

  startHallTraining(runId: string, setup: DeveloperTrainingSetup, accessToken: string) {
    return gameEngineApi.postWithHeaders<StartRunResponse, DeveloperTrainingSetup>(
      `/api/dev/v2/sandboxes/from-hall/${encodeURIComponent(runId)}`, setup,
      { Authorization: `Bearer ${accessToken}` },
    );
  },

  getRun(runId: string) {
    return gameEngineApi.get<RunResponse>(`/api/v2/runs/${runId}`);
  },

  getHallEncounterPreviews(runId: string, roomId: string) {
    return gameEngineApi.get<HallEncounterPreviewsResponse>(`/api/v2/runs/${runId}/rooms/${roomId}/encounter-previews`);
  },

  openEntranceMerchant(runId: string, roomId: string) {
    return gameEngineApi.post<{ run: RunDto; rewardOffer: RewardOfferDto }>(
      `/api/v2/runs/${runId}/rooms/${roomId}/entrance-merchant`,
    );
  },

  resolvePalace(run: RunDto, offerId: string, choiceId: string, requestId: string) {
    return gameEngineApi.post<RunDto>(`/api/v2/runs/${run.id}/palace/interactions`, {
      roomId: run.currentRoom.id, expectedRevision: run.revision, requestId, offerId, choiceId,
    });
  },

  useHallExitRest(runId: string, roomId: string) {
    return gameEngineApi.post<RunDto>(`/api/v2/runs/${runId}/rooms/${roomId}/exit-rest`);
  },

  claimHallTreasure(runId: string, roomId: string, nodeId: string) {
    return gameEngineApi.post<HallTreasureClaimResponse>(`/api/v2/runs/${runId}/rooms/${roomId}/treasure/${nodeId}`);
  },

  getOpenRun(playerId: string) {
    return gameEngineApi.get<GetOpenRunResponse>(
      `/api/v2/runs/open?playerId=${encodeURIComponent(playerId)}`,
    );
  },

  resolveCurrentEvent(runId: string) {
    return gameEngineApi.post<ResolveCurrentEventResponse>(
      `/api/v2/runs/${runId}/current-event/resolve`,
    );
  },

  progressRun(runId: string) {
    return gameEngineApi.post<RunResponse>(
      `/api/v2/runs/${runId}/progress`,
    );
  },

  /** Confirms the exit or opens its required encounter in the same room. */
  confirmRoomExit(runId: string, nodeId: string, completedDuelId?: string) {
    const ack = completedDuelId ? `?completedDuelId=${encodeURIComponent(completedDuelId)}` : '';
    return gameEngineApi.post<ConfirmRoomExitResponse>(
      `/api/v2/runs/${runId}/nodes/${nodeId}/exit${ack}`,
    );
  },

  saveAndExitRun(runId: string) {
    return gameEngineApi.post<RunResponse>(
      `/api/v2/runs/${runId}/save-and-exit`,
    );
  },

  resumeRun(runId: string) {
    return gameEngineApi.post<RunResponse>(
      `/api/v2/runs/${runId}/resume`,
    );
  },

  exitMidRoom(runId: string) {
    return gameEngineApi.post<RunResponse>(
      `/api/v2/runs/${runId}/exit-mid-room`,
    );
  },

  abandonRun(runId: string) {
    return gameEngineApi.post<RunResponse>(
      `/api/v2/runs/${runId}/abandon`,
    );
  },

  getPermanentItemCandidates(runId: string) {
    return gameEngineApi.get<GetPermanentItemCandidatesResponse>(
      `/api/v2/runs/${runId}/permanent-item-candidates`,
    );
  },

  confirmPermanentItemSelection(runId: string, itemDefinitionKeys: string[], characterId?: string) {
    return gameEngineApi.post<ConfirmPermanentItemSelectionResponse, {
      itemDefinitionKeys: string[]; characterId?: string;
    }>(
      `/api/v2/runs/${runId}/permanent-items/confirm`,
      { itemDefinitionKeys, ...(characterId ? { characterId } : {}) },
    );
  },

  removePalaceLaw(runId: string, lawKey: string) {
    return gameEngineApi.post<RunResponse>(
      `/api/v2/runs/${runId}/palace-laws/${encodeURIComponent(lawKey)}/revoke`,
    );
  },

  swapGroundItem(runId: string, groundItemId: string, heldItemId: string) {
    return gameEngineApi.post<SwapGroundItemResponse, { heldItemId: string }>(
      `/api/v2/runs/${runId}/ground-items/${groundItemId}/swap`,
      { heldItemId },
    );
  },

  enterNode(runId: string, nodeId: string) {
    return gameEngineApi.post<RunResponse>(
      `/api/v2/runs/${runId}/nodes/${nodeId}/enter`,
    );
  },

  syncPartyStats(runId: string) {
    return gameEngineApi.post<RunResponse>(
      `/api/v2/runs/${runId}/sync-stats`,
    );
  },

  updatePartyTalents(runId: string, characterId: string, talentKeys: string[]) {
    return gameEngineApi.post<RunResponse, { talentKeys: string[] }>(
      `/api/v2/runs/${encodeURIComponent(runId)}/party/${encodeURIComponent(characterId)}/talents`,
      { talentKeys },
    );
  },

  useCaliceInfini(runId: string, targetCombatantId?: string | null) {
    return gameEngineApi.post<RunResponse, { targetCombatantId?: string | null }>(
      `/api/v2/runs/${runId}/calice-infini/use`,
      { targetCombatantId: targetCombatantId ?? null },
    );
  },
};
