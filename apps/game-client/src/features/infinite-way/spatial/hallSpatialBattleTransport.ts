import { ref, shallowRef } from 'vue';
import type { SidePlaybackBatch } from '../../combat/stores/useTacticalCombatStore';
import type { TacticalCombatEventDto } from '../../combat/types/combatContracts';
import type { LiveBattleTransport } from '../../side-battle/liveBattle';
import type { createHallSpatialPreviewApi, HallSpatialBattleAction, HallSpatialBattleView } from './hallSpatialPreviewApi';

export function createHallSpatialBattleTransport(
  api: ReturnType<typeof createHallSpatialPreviewApi>, stillMounted: () => boolean,
  onTerminalProjection?: (view: HallSpatialBattleView) => Promise<void>,
) {
  const snapshot = shallowRef<HallSpatialBattleView>();
  const playback = shallowRef<SidePlaybackBatch | null>(null);
  const busy = ref(false);
  const error = ref<string | null>(null);
  let entrance: string | undefined;
  let mustReconcile = false;

  function open(view: HallSpatialBattleView, opening?: TacticalCombatEventDto[]) {
    snapshot.value = view;
    error.value = null;
    entrance = opening ? view.combatId : undefined;
    playback.value = opening && view.combat ? { before: null, after: view.combat, events: opening } : null;
    mustReconcile = false;
  }

  async function reconcile(current: HallSpatialBattleView) {
    const authoritative = await api.readBattle(current.run.currentRoom.id, current.combatId, current.site);
    if (authoritative && stillMounted()) {
      if (!authoritative.combat && onTerminalProjection) await onTerminalProjection(authoritative);
      else open(authoritative);
    }
  }

  async function dispatch(runId: string, actorId: string, action: HallSpatialBattleAction) {
    const current = snapshot.value;
    if (!current?.combat || runId !== current.run.id || current.combat.status !== 'Active' || busy.value || !stillMounted()) return;
    busy.value = true;
    try {
      if (mustReconcile) {
        await reconcile(current); // A later click still cannot replay an ambiguous turn.
        return;
      }
      error.value = null;
      const result = await api.sendTurn(current, crypto.randomUUID(), actorId, action);
      if (!stillMounted()) return;
      if (!result.view.combat) {
        if (onTerminalProjection) await onTerminalProjection(result.view);
        else open(result.view);
        return;
      }
      const after = current.combat.skillDescriptions
        ? { ...result.view.combat, skillDescriptions: { ...current.combat.skillDescriptions, ...result.view.combat.skillDescriptions } }
        : result.view.combat;
      snapshot.value = { ...result.view, combat: after };
      playback.value = { before: current.combat, after, events: result.events ?? [],
        logEntries: result.logs ?? [], passed: action.action === 'EndTurn' };
    } catch {
      if (!stillMounted()) return;
      mustReconcile = true;
      try {
        await reconcile(current);
        if (stillMounted()) error.value = 'État du combat resynchronisé. L’action n’a pas été renvoyée.';
      } catch {
        if (stillMounted()) error.value = 'Le combat n’a pas pu être resynchronisé. La prochaine action vérifiera d’abord son état.';
      }
    } finally { busy.value = false; }
  }

  const transport: LiveBattleTransport = {
    get combat() { return snapshot.value?.combat ?? null; },
    get sidePlaybackBatch() { return playback.value; },
    get isExecuting() { return busy.value; },
    get error() { return error.value; },
    currentRun: () => snapshot.value?.run ?? null,
    takeEntrance(combatId) {
      if (entrance !== combatId) return false;
      entrance = undefined;
      return true;
    },
    supports: command => !command.key.startsWith('item:') && command.key !== 'counter-guard'
      && (snapshot.value?.site !== 'himlit' || command.key !== 'flee'),
    endTurn: (id, actorId) => dispatch(id, actorId, { action: 'EndTurn' }),
    moveToRank: (id, rank, actorId) => dispatch(id, actorId, { action: 'Move', rank }),
    flee: (id, actorId) => dispatch(id, actorId, { action: 'Flee' }),
    useSkill: (id, skillKey, targetCombatantId, confirmVitalitySacrifice, actorId, chosenRegister) =>
      dispatch(id, actorId, { action: 'Skill', skillKey, targetCombatantId, confirmVitalitySacrifice, chosenRegister }),
    useItem: async () => {},
    armCounterGuard: async () => {},
  };
  return { snapshot, open, transport };
}
