import { gameEngineApi } from '../../../shared/api/gameEngineApi';
import type { TacticalCombatRuntimeDto, SideCombatRank, TacticalCombatResponse } from '../types/combatContracts';

export const combatApi = {
  getCurrentTacticalCombat(runId: string) {
    return gameEngineApi.get<TacticalCombatRuntimeDto>(`/api/v2/runs/${runId}/tactical-combat`);
  },

  flee(runId: string, actorId: string) {
    return gameEngineApi.post<TacticalCombatResponse, { actorId: string }>(
      `/api/v2/runs/${runId}/tactical-combat/flee`, { actorId },
    );
  },

  moveTacticalRank(runId: string, rank: SideCombatRank, actorId: string) {
    return gameEngineApi.post<TacticalCombatResponse, { rank: SideCombatRank; actorId: string }>(
      `/api/v2/runs/${runId}/tactical-combat/rank`, { rank, actorId },
    );
  },

  useTacticalSkill(runId: string, skillKey: string, targetCombatantId: string, confirmVitalitySacrifice: boolean, actorId: string, chosenRegister?: string) {
    return gameEngineApi.post<
      TacticalCombatResponse,
      { skillKey: string; targetCombatantId: string; confirmVitalitySacrifice: boolean; actorId: string; chosenRegister?: string }
    >(`/api/v2/runs/${runId}/tactical-combat/skill`, { skillKey, targetCombatantId, confirmVitalitySacrifice, actorId, ...(chosenRegister && { chosenRegister }) });
  },

  useTacticalItem(runId: string, itemId: string, targetCombatantId: string, actorId: string) {
    return gameEngineApi.post<TacticalCombatResponse, { itemId: string; targetCombatantId: string; actorId: string }>(
      `/api/v2/runs/${runId}/tactical-combat/item`, { itemId, targetCombatantId, actorId },
    );
  },

  armCounterGuard(runId: string, actorId: string, destinationRank?: string) {
    return gameEngineApi.post<TacticalCombatResponse, { actorId: string; destinationRank?: string }>(
      `/api/v2/runs/${runId}/tactical-combat/counter-guard`, { actorId, ...(destinationRank && { destinationRank }) },
    );
  },

  callAlly(runId: string, targetCombatantId: string, actorId: string) {
    return gameEngineApi.post<TacticalCombatResponse, { targetCombatantId: string; actorId: string }>(
      `/api/v2/runs/${runId}/tactical-combat/ally`, { targetCombatantId, actorId },
    );
  },

  endTacticalTurn(runId: string, actorId: string) {
    return gameEngineApi.post<TacticalCombatResponse>(
      `/api/v2/runs/${runId}/tactical-combat/end-turn?actorId=${encodeURIComponent(actorId)}`, {},
    );
  },
};
