import { createPinia, setActivePinia } from 'pinia';
import { beforeEach, describe, expect, it, vi } from 'vitest';

import { HttpError } from '../../../shared/api/httpClient';
import { combatApi } from '../api/combatApi';
import type { TacticalCombatEventDto, TacticalCombatRuntimeDto } from '../types/combatContracts';
import { useTacticalCombatStore } from './useTacticalCombatStore';

vi.mock('../api/combatApi', () => ({
  combatApi: {
    getCurrentTacticalCombat: vi.fn(),
    flee: vi.fn(),
    moveTacticalRank: vi.fn(),
    useTacticalSkill: vi.fn(),
    useTacticalItem: vi.fn(),
    endTacticalTurn: vi.fn(),
  },
}));

const state = (id = 'combat'): TacticalCombatRuntimeDto => ({
  id, status: 'Active', roundNumber: 1, activeCombatantId: 'ally',
  initiativeOrder: ['ally', 'enemy'], allies: [], enemies: [], usableBattleItems: [],
  usedOnceSkillKeys: [], canFlee: true,
});

const hit: TacticalCombatEventDto = {
  kind: 'Skill', actorId: 'ally', actorName: 'Pèlerin', targetId: 'enemy',
  skillKey: 'sword', skillName: 'Coup de lame', impacts: [],
};

const responseFor = (combat: TacticalCombatRuntimeDto) => ({
  run: {},
  combat,
  logEntries: [{
    occurredAtUtc: '2026-08-26T00:00:00Z', type: 'ActionAccepted' as const,
    message: 'ok', actorId: 'ally', skillKey: null, targetIds: [],
  }],
  events: [hit],
});

describe('useTacticalCombatStore (combat de profil)', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
    vi.resetAllMocks();
  });

  it('sends rank, skill, item, pass and flee to the corresponding server command', async () => {
    const initial = state();
    const next = { ...initial, activeCombatantId: 'enemy' };
    const response = responseFor(next);
    for (const command of ['flee', 'moveTacticalRank', 'useTacticalSkill', 'useTacticalItem', 'endTacticalTurn'] as const)
      vi.mocked(combatApi[command]).mockResolvedValue(response);
    const store = useTacticalCombatStore();
    store.setCombat(initial);
    await store.moveToRank('run', 'middle', 'ally');
    expect(combatApi.moveTacticalRank).toHaveBeenCalledWith('run', 'middle', 'ally');
    expect(store.sidePlaybackBatch).toEqual({ before: initial, after: next, events: [hit], passed: false, logEntries: response.logEntries });
    await store.useSkill('run', 'sword', 'enemy', true, 'ally');
    expect(combatApi.useTacticalSkill).toHaveBeenCalledWith('run', 'sword', 'enemy', true, 'ally');
    await store.useItem('run', 'potion', 'ally', 'ally');
    expect(combatApi.useTacticalItem).toHaveBeenCalledWith('run', 'potion', 'ally', 'ally');
    await store.endTurn('run', 'ally');
    expect(combatApi.endTacticalTurn).toHaveBeenCalledWith('run', 'ally');
    expect(store.sidePlaybackBatch?.passed).toBe(true);
    await store.flee('run', 'ally');
    expect(combatApi.flee).toHaveBeenCalledWith('run', 'ally');
    expect(store.combat).toEqual(next);
    expect(store.isExecuting).toBe(false);
  });

  it('refreshes authority on a rejected move without retrying the command or fabricating playback', async () => {
    const store = useTacticalCombatStore();
    const before = state();
    const refreshed = { ...before, activeCombatantId: 'enemy' };
    vi.mocked(combatApi.moveTacticalRank).mockRejectedValue(new HttpError('Rang indisponible', 409, null));
    vi.mocked(combatApi.getCurrentTacticalCombat).mockResolvedValue(refreshed);
    store.setCombat(before);

    await store.moveToRank('run', 'back', 'ally');

    expect(combatApi.moveTacticalRank).toHaveBeenCalledOnce();
    expect(combatApi.getCurrentTacticalCombat).toHaveBeenCalledWith('run');
    expect(store.combat).toEqual(refreshed);
    expect(store.error).toContain('Rang indisponible');
    expect(store.sidePlaybackBatch).toBeNull();
    expect(store.isExecuting).toBe(false);
  });

  it('rejects concurrent commands and discards a late response from a cleared encounter', async () => {
    const initial = state();
    let respond!: (payload: ReturnType<typeof responseFor>) => void;
    vi.mocked(combatApi.endTacticalTurn).mockReturnValue(new Promise(resolve => { respond = resolve; }));
    const store = useTacticalCombatStore();
    store.setCombat(initial);

    const sent = store.endTurn('run', 'ally');
    expect(store.isExecuting).toBe(true);
    await store.endTurn('run', 'ally');
    expect(combatApi.endTacticalTurn).toHaveBeenCalledOnce();
    store.clearCombat();
    respond(responseFor(initial));
    await sent;
    expect(store.combat).toBeNull();
    expect(store.sidePlaybackBatch).toBeNull();
    expect(store.isExecuting).toBe(false);
  });

  it.each(['response', 'error'])('ignores a replaced encounter’s late %s without releasing the new lock', async (outcome) => {
    const store = useTacticalCombatStore();
    const old = state('old');
    const next = state('next');
    let resolveOld!: (payload: ReturnType<typeof responseFor>) => void;
    let rejectOld!: (error: Error) => void;
    let resolveNext!: (payload: ReturnType<typeof responseFor>) => void;
    const turn = vi.mocked(combatApi.endTacticalTurn);
    turn.mockReturnValueOnce(new Promise((resolve, reject) => {
      resolveOld = resolve;
      rejectOld = reject;
    })).mockReturnValueOnce(new Promise(resolve => { resolveNext = resolve; }));
    store.setCombat(old);
    const pending = store.endTurn('old-run', 'ally');
    store.setCombat(next);
    const current = store.endTurn('new-run', 'ally');
    if (outcome === 'response') resolveOld(responseFor({ ...old, roundNumber: 8 }));
    else rejectOld(new HttpError('Refus de l’autre combat', 409, null));
    await pending;
    expect(store.isExecuting).toBe(true);
    expect(store.error).toBeNull();
    expect(store.combat?.id).toBe('next');
    expect(store.sidePlaybackBatch).toBeNull();
    resolveNext(responseFor({ ...next, roundNumber: 2 }));
    await current;
    expect(store.combat).toMatchObject({ id: 'next', roundNumber: 2 });
    expect(store.sidePlaybackBatch?.after.id).toBe('next');
    expect(store.isExecuting).toBe(false);
  });

  it('reports server conflicts, generic errors and unexpected thrown values', async () => {
    const store = useTacticalCombatStore();
    store.setCombat(state());
    vi.mocked(combatApi.endTacticalTurn)
      .mockRejectedValueOnce(new HttpError('Conflit métier', 409, null))
      .mockRejectedValueOnce(new Error('Panne locale'))
      .mockRejectedValueOnce('indisponible');

    for (const message of ['[409] Conflit métier', 'Panne locale', 'indisponible']) {
      await store.endTurn('run', 'ally');
      expect(store.error).toBe(message);
      expect(store.isExecuting).toBe(false);
    }
    store.clearCombat();
    expect(store.error).toBeNull();
  });

  it('consumes fresh entrance once with or without a server opening timeline', () => {
    const store = useTacticalCombatStore();
    const opening = state();
    store.setCombat(opening);
    expect(store.takeEntrance(opening.id)).toBe(false);
    store.playOpening([], opening);
    expect(store.sidePlaybackBatch).toEqual({ before: null, after: opening, events: [] });
    expect(store.takeEntrance(opening.id)).toBe(true);
    expect(store.takeEntrance(opening.id)).toBe(false);
    store.playOpening([hit], opening);
    expect(store.sidePlaybackBatch).toEqual({ before: null, after: opening, events: [hit] });
  });
});
