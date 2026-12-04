import { gameEngineApi } from '../../../shared/api/gameEngineApi';
import type {
  TacticalCombatRuntimeDto,
  SideCombatRank,
  TacticalCombatResponse,
} from '../types/combatContracts';

export const combatApi = {
  getCurrentTacticalCombat(runId: string) {
    return gameEngineApi.get<TacticalCombatRuntimeDto>(
      `/api/v2/runs/${runId}/tactical-combat`,
    );
  },

  moveTacticalCombatant(runId: string, targetX: number, targetY: number, actorId?: string) {
    return gameEngineApi.post<TacticalCombatResponse, { targetX: number; targetY: number; actorId?: string }>(
      `/api/v2/runs/${runId}/tactical-combat/move`,
      { targetX, targetY, ...(actorId !== undefined ? { actorId } : {}) },
    );
  },

  moveTacticalRank(runId: string, rank: SideCombatRank, actorId: string) {
    return gameEngineApi.post<TacticalCombatResponse, { rank: SideCombatRank; actorId: string }>(
      `/api/v2/runs/${runId}/tactical-combat/rank`, { rank, actorId },
    );
  },

  useTacticalSkill(
    runId: string,
    skillKey: string,
    targetX: number,
    targetY: number,
    confirmVitalitySacrifice = false,
    actorId?: string,
  ) {
    return gameEngineApi.post<
      TacticalCombatResponse,
      {
        skillKey: string;
        targetX: number;
        targetY: number;
        confirmVitalitySacrifice: boolean;
        actorId?: string;
      }
    >(`/api/v2/runs/${runId}/tactical-combat/skill`, {
      skillKey,
      targetX,
      targetY,
      confirmVitalitySacrifice,
      ...(actorId !== undefined ? { actorId } : {}),
    });
  },

  useTacticalItem(
    runId: string,
    itemId: string,
    targetX: number,
    targetY: number,
    targetCombatantId?: string,
    actorId?: string,
  ) {
    return gameEngineApi.post<
      TacticalCombatResponse,
      { itemId: string; targetX: number; targetY: number; targetCombatantId?: string; actorId?: string }
    >(`/api/v2/runs/${runId}/tactical-combat/item`, {
      itemId,
      targetX,
      targetY,
      targetCombatantId,
      ...(actorId !== undefined ? { actorId } : {}),
    });
  },

  endTacticalTurn(runId: string, actorId?: string) {
    const query = actorId !== undefined ? `?actorId=${encodeURIComponent(actorId)}` : '';
    return gameEngineApi.post<TacticalCombatResponse>(
      `/api/v2/runs/${runId}/tactical-combat/end-turn${query}`,
      {},
    );
  },
};
