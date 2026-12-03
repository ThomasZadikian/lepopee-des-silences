import { gameEngineApi } from '../../../shared/api/gameEngineApi';

import type {
  ConfirmPermanentItemSelectionResponse,
  GetOpenRunResponse,
  GetPermanentItemCandidatesResponse,
  ResolveCurrentEventResponse,
  RunResponse,
  StartRunResponse,
  SwapGroundItemResponse,
} from '../types/runTypes';

export const runApi = {
  /** Lance une run avec le système de combat tactique. */
  startRun(playerId: string, characterId?: string, difficultyLevel?: number) {
    return gameEngineApi.post<StartRunResponse, {
      playerId: string;
      characterId?: string;
      difficultyLevel?: number;
    }>(
      '/api/v2/runs',
      {
        playerId,
        ...(characterId === undefined ? {} : { characterId }),
        ...(difficultyLevel === undefined ? {} : { difficultyLevel }),
      },
    );
  },

  getDeveloperSandbox(characterId: string, accessToken: string) {
    return gameEngineApi.getWithHeaders<GetOpenRunResponse>(
      `/api/dev/v2/sandboxes/current?characterId=${encodeURIComponent(characterId)}`,
      { Authorization: `Bearer ${accessToken}` },
    );
  },

  resetDeveloperSandbox(characterId: string, accessToken: string) {
    return gameEngineApi.postWithHeaders<StartRunResponse, { characterId: string }>(
      '/api/dev/v2/sandboxes/reset',
      { characterId },
      { Authorization: `Bearer ${accessToken}` },
    );
  },

  getRun(runId: string) {
    return gameEngineApi.get<RunResponse>(`/api/v2/runs/${runId}`);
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

  /** "Valider la sortie" — walks the party through a confirmed room exit (see NodeDto's
   * exitDestinationRoomKey/exitDestinationDisplayName). No boss dependency anymore. */
  confirmRoomExit(runId: string, nodeId: string) {
    return gameEngineApi.post<RunResponse>(
      `/api/v2/runs/${runId}/nodes/${nodeId}/exit`,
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

  wagerNode(runId: string, nodeId: string) {
    return gameEngineApi.post<RunResponse>(
      `/api/v2/runs/${runId}/nodes/${nodeId}/wager`,
    );
  },

  setRoomRiskTier(runId: string, tier: string) {
    return gameEngineApi.post<RunResponse, { tier: string }>(
      `/api/v2/runs/${runId}/rooms/current/risk-tier`,
      { tier },
    );
  },

  swapGroundItem(runId: string, groundItemId: string, heldItemId: string) {
    return gameEngineApi.post<SwapGroundItemResponse, { heldItemId: string }>(
      `/api/v2/runs/${runId}/ground-items/${groundItemId}/swap`,
      { heldItemId },
    );
  },

  enterGridNode(runId: string, nodeId: string) {
    return gameEngineApi.post<RunResponse>(
      `/api/v2/runs/${runId}/nodes/${nodeId}/enter`,
    );
  },

  syncPartySkills(runId: string) {
    return gameEngineApi.post<RunResponse>(
      `/api/v2/runs/${runId}/sync-skills`,
    );
  },

  syncPartyStats(runId: string) {
    return gameEngineApi.post<RunResponse>(
      `/api/v2/runs/${runId}/sync-stats`,
    );
  },

  useCaliceInfini(runId: string, targetCombatantId?: string | null) {
    return gameEngineApi.post<RunResponse, { targetCombatantId?: string | null }>(
      `/api/v2/runs/${runId}/calice-infini/use`,
      { targetCombatantId: targetCombatantId ?? null },
    );
  },
};
