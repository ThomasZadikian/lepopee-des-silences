import { defineStore } from 'pinia';
import { ref, shallowRef } from 'vue';

import { HttpError } from '../../../shared/api/httpClient';
import { combatApi } from '../api/combatApi';
import type {
  CombatLogEntryDto,
  TacticalCombatEventDto,
  SideCombatRank,
  TacticalCombatRuntimeDto,
  TacticalCombatResponse,
} from '../types/combatContracts';

export type SidePlaybackBatch = {
  before: TacticalCombatRuntimeDto | null;
  after: TacticalCombatRuntimeDto;
  events: TacticalCombatEventDto[];
  passed?: boolean;
  logEntries?: CombatLogEntryDto[];
};

/** Le serveur résout une activation ; le client rejoue ses événements dans l'ordre reçu. */
export const useTacticalCombatStore = defineStore('tacticalCombat', () => {
  const combat = shallowRef<TacticalCombatRuntimeDto | null>(null);
  const sidePlaybackBatch = shallowRef<SidePlaybackBatch | null>(null);
  const error = ref<string | null>(null);
  const isExecuting = ref(false);
  let encounterEpoch = 0;
  let pendingEntrance: string | null = null;

  function setCombat(next: TacticalCombatRuntimeDto) {
    if (combat.value?.id !== next.id) error.value = null;
    encounterEpoch += 1;
    isExecuting.value = false;
    sidePlaybackBatch.value = null;
    pendingEntrance = null;
    combat.value = next;
  }

  function clearCombat() {
    encounterEpoch += 1;
    isExecuting.value = false;
    sidePlaybackBatch.value = null;
    pendingEntrance = null;
    combat.value = null;
    error.value = null;
  }

  async function execute(action: () => Promise<TacticalCombatResponse>, passed = false, runIdForRank?: string) {
    if (isExecuting.value) return;
    const epoch = encounterEpoch;
    const before = combat.value;
    isExecuting.value = true;
    error.value = null;

    try {
      const { combat: after, events, logEntries } = await action();
      // Une réponse tardive ne doit pas faire revivre un combat quitté ou remplacé.
      if (epoch !== encounterEpoch) return;
      const next = before && before.id === after.id && before.skillDescriptions
        ? { ...after, skillDescriptions: { ...before.skillDescriptions, ...after.skillDescriptions } } : after;
      combat.value = next;
      sidePlaybackBatch.value = { before, after: next, events: events ?? [], passed, logEntries };
    } catch (caught) {
      if (epoch !== encounterEpoch) return;
      error.value = caught instanceof HttpError
        ? `[${caught.status}] ${caught.message}`
        : caught instanceof Error ? caught.message : String(caught);
      if (runIdForRank && caught instanceof HttpError && [400, 409, 422].includes(caught.status)) {
        // The authority may have changed the formation since the preview.
        try {
          const refreshed = await combatApi.getCurrentTacticalCombat(runIdForRank);
          if (epoch === encounterEpoch && refreshed.id === before?.id) combat.value = refreshed;
        } catch { /* retain the action's original error */ }
      }
    } finally {
      if (epoch === encounterEpoch) isExecuting.value = false;
    }
  }

  const flee = (runId: string, actorId: string) => execute(() => combatApi.flee(runId, actorId));
  const moveToRank = (runId: string, rank: SideCombatRank, actorId: string) =>
    execute(() => combatApi.moveTacticalRank(runId, rank, actorId), false, runId);
  const useSkill = (runId: string, skillKey: string, targetId: string, confirmVitalitySacrifice: boolean, actorId: string, chosenRegister?: string) =>
    execute(() => combatApi.useTacticalSkill(runId, skillKey, targetId, confirmVitalitySacrifice, actorId,
      ...(chosenRegister ? [chosenRegister] as const : [])));
  const useItem = (runId: string, itemId: string, targetId: string, actorId: string) =>
    execute(() => combatApi.useTacticalItem(runId, itemId, targetId, actorId));
  const armCounterGuard = (runId: string, actorId: string, destinationRank?: string) =>
    execute(() => combatApi.armCounterGuard(runId, actorId, ...(destinationRank ? [destinationRank] as const : [])));
  const endTurn = (runId: string, actorId: string) =>
    execute(() => combatApi.endTacticalTurn(runId, actorId), true);

  function playOpening(events: TacticalCombatEventDto[], after: TacticalCombatRuntimeDto) {
    if (combat.value?.id !== after.id) return;
    pendingEntrance = after.id;
    sidePlaybackBatch.value = { before: null, after, events };
  }

  function takeEntrance(combatId: string) {
    if (pendingEntrance !== combatId) return false;
    pendingEntrance = null;
    return true;
  }

  return { combat, sidePlaybackBatch, error, isExecuting,
    setCombat, clearCombat, flee, moveToRank, useSkill, useItem, armCounterGuard, endTurn, playOpening, takeEntrance };
});
