// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { createPinia } from 'pinia';
import { afterEach, expect, it, vi } from 'vitest';
import TacticalCombatScene from './TacticalCombatScene.vue';
import { useTacticalCombatStore } from '../stores/useTacticalCombatStore';
import { useHospitalScenery } from '../../palace-map/procedural/useHospitalScenery';
import type { TacticalCombatRuntimeDto } from '../types/combatContracts';

vi.mock('../../party/api/skillsApi', () => ({
  skillsApi: { listActive: vi.fn().mockResolvedValue({ skills: [] }) },
}));

vi.mock('../../palace-map/procedural/useHospitalScenery', () => ({
  useHospitalScenery: vi.fn(() => () => null),
}));

afterEach(() => {
  vi.unstubAllGlobals();
  vi.restoreAllMocks();
});

it('uses the normal move, skill and item actions from a keyboard-selected cell', async () => {
  const pinia = createPinia();
  const store = useTacticalCombatStore(pinia);
  const state: TacticalCombatRuntimeDto = {
    id: 'combat', status: 'Active', activeCombatantId: 'ally', roundNumber: 1,
    initiativeOrder: ['ally'], enemies: [], usableBattleItems: [], usedOnceSkillKeys: [],
    escape: null, riskTier: 'Calme',
    battlefield: {
      width: 3, height: 1, elevation: [0, 0, 0],
      walkable: [true, false, true], floor: [true, false, true],
    },
    allies: [{
      x: 0, y: 0, hasActed: false, hasMoved: false, movementBudget: 2,
      facing: 'East', skillCooldowns: {},
      combatant: {
        id: 'ally', sourceKey: 'ally', displayName: 'Élise', side: 'Player', status: 'Active',
        archetype: 'Test', maxVitality: 100, currentVitality: 100, guard: 0, mana: 10,
        maxMana: 10, charge: 0, naturalEmotionalRegister: 'Silence',
        effectiveAttackRegister: 'Silence', skills: [], incomingAffinities: [],
      },
    }],
  };
  const ally = state.allies[0]!;
  ally.combatant.skills = [{
    key: 'strike', displayName: 'Frappe', skillType: 'Damage',
    targetingType: 'SingleEnemy', effectType: 'Damage', manaCost: 11,
    chargeCost: 0, basePower: 10, tags: [], emotionalRegister: 'Silence',
    tacticalRange: 3, tacticalAreaShape: 'Single', requiresLineOfSight: false,
    cooldown: 0, isUltimate: false,
  }];
  state.enemies = [{
    ...ally, x: 2,
    combatant: { ...ally.combatant, id: 'fallen', side: 'Enemy', status: 'Defeated' },
  }];
  state.usableBattleItems = [{
    itemId: 'item', definitionKey: 'item.test', displayName: 'Fiole', effectType: 'Revive',
    effectAmount: 10, quantity: 1, targetingType: 'SingleAlly', tacticalRange: 3,
    tacticalAreaShape: 'Single', requiresLineOfSight: false,
  }];
  store.setCombat(state);
  const skill = vi.spyOn(store, 'useSkillAt').mockResolvedValue(undefined);
  const item = vi.spyOn(store, 'useItemAt').mockResolvedValue(undefined);
  const confirm = vi.fn().mockReturnValueOnce(false).mockReturnValueOnce(true);
  vi.stubGlobal('confirm', confirm);
  const move = vi.spyOn(store, 'moveTo').mockResolvedValue(undefined);
  vi.stubGlobal('ResizeObserver', class { observe() {} disconnect() {} });
  vi.stubGlobal('Path2D', class {});
  vi.stubGlobal('requestAnimationFrame', vi.fn(() => 1));
  vi.stubGlobal('cancelAnimationFrame', vi.fn());

  const wrapper = mount(TacticalCombatScene, {
    props: { runId: 'run' }, global: { plugins: [pinia] },
    slots: { 'toolbar-extra': '<button data-test="session">Session</button>' },
  });
  try {
    const grid = wrapper.get('canvas[tabindex="0"]');
    await grid.trigger('focus');
    expect(wrapper.get('[role="status"]').text()).toBe('Case 1, 1');
    await grid.trigger('keydown', { key: 'ArrowRight' });
    await grid.trigger('keydown', { key: 'ArrowRight' });
    expect(wrapper.get('[role="status"]').text()).toBe('Case 3, 1');
    await grid.trigger('keydown', { key: 'Enter', repeat: true });
    expect(move).not.toHaveBeenCalled();
    await grid.trigger('keydown', { key: 'Enter' });
    expect(move).toHaveBeenCalledExactlyOnceWith('run', 2, 0);

    expect(wrapper.get('.tbattle__log-dock [data-test="session"]').text()).toBe('Session');
    expect(wrapper.find('#combat-log').exists()).toBe(false);
    await wrapper.get('button[aria-controls="combat-log"]').trigger('click');
    expect(wrapper.find('#combat-log').exists()).toBe(true);
    await wrapper.get('button[aria-controls="combat-log"]').trigger('click');
    expect(wrapper.find('#combat-log').exists()).toBe(false);

    await grid.trigger('keydown', { key: '1' });
    expect(store.selectedSkillKey).toBe('strike');
    await grid.trigger('keydown', { key: 'Enter' });
    expect(skill).not.toHaveBeenCalled();
    const commit = wrapper.get('button[data-combat-confirm]');
    expect(commit.attributes('disabled')).toBeUndefined();
    await commit.trigger('click');
    expect(skill).not.toHaveBeenCalled();
    await grid.trigger('keydown', { key: 'Enter' });
    expect(confirm).toHaveBeenCalledTimes(2);
    expect(skill).toHaveBeenCalledExactlyOnceWith('run', 'strike', 2, 0, true);

    store.selectItem('item');
    await grid.trigger('keydown', { key: ' ' });
    expect(item).not.toHaveBeenCalled();
    await wrapper.get('button[data-combat-confirm]').trigger('click');
    expect(item).toHaveBeenCalledExactlyOnceWith('run', 'item', 2, 0, 'fallen');

    store.isLoading = true;
    await grid.trigger('keydown', { key: 'Enter' });
    expect(item).toHaveBeenCalledTimes(1);

    await grid.trigger('blur');
    expect(wrapper.get('[role="status"]').text()).toBe('');
  } finally {
    wrapper.unmount();
  }
});

it('composites baked floors and blocking furniture with the battlefield geometry, reverting to Canvas if unavailable', async () => {
  const pinia = createPinia();
  const store = useTacticalCombatStore(pinia);
  store.setCombat({
    id: 'combat', status: 'Active', activeCombatantId: null, roundNumber: 1,
    initiativeOrder: [], allies: [], enemies: [], usableBattleItems: [], usedOnceSkillKeys: [],
    escape: null, riskTier: 'Calme',
    battlefield: {
      width: 3, height: 2, elevation: [0, 0, 1, 0, 0, 2],
      walkable: [true, false, true, true, false, true], floor: [true, true, true, true, false, true],
    },
  });
  const tile = document.createElement('canvas');
  const obstacle = document.createElement('canvas');
  const bake = vi.fn<typeof tileForKey>(tileForKey);
  function tileForKey(key: Parameters<ReturnType<typeof useHospitalScenery>>[0]): HTMLCanvasElement | null {
    return key.kind === 'obstacle' ? obstacle : tile;
  }
  vi.mocked(useHospitalScenery).mockReturnValueOnce(bake);

  let frame: FrameRequestCallback | undefined;
  vi.stubGlobal('requestAnimationFrame', (cb: FrameRequestCallback) => { frame = cb; return 1; });
  vi.stubGlobal('cancelAnimationFrame', vi.fn());
  vi.stubGlobal('ResizeObserver', class {
    constructor(private callback: ResizeObserverCallback) {}
    observe() { this.callback([{ contentRect: { width: 800, height: 580 } } as ResizeObserverEntry], this); }
    disconnect() {}
  });
  vi.stubGlobal('Path2D', class {
    constructor() { return new Proxy({}, { get: () => () => {} }); }
  });
  const drawImage = vi.fn();
  const gradient = () => ({ addColorStop() {} });
  const context = new Proxy<Record<string, unknown>>({
    drawImage, createLinearGradient: gradient, createRadialGradient: gradient,
  }, { get(target, prop) { return target[String(prop)] ?? (() => {}); } });
  vi.spyOn(HTMLCanvasElement.prototype, 'getContext')
    .mockReturnValue(context as unknown as CanvasRenderingContext2D);

  const wrapper = mount(TacticalCombatScene, {
    props: { runId: 'run', catalogRoomKey: 'room.hopital' }, global: { plugins: [pinia] },
  });
  try {
    expect(frame).toBeTypeOf('function');
    frame!(500);
    expect(bake).toHaveBeenCalledWith(expect.objectContaining({ kind: 'floor', battle: true, elevation: 2 }));
    expect(bake).toHaveBeenCalledWith(expect.objectContaining({ kind: 'obstacle', battle: true, lamp: true }));
    const floorHeights = drawImage.mock.calls.filter(([source]) => source === tile).map((args) => args[4]);
    expect(new Set(floorHeights).size).toBe(2); // back wall uses tall anchor; ordinary floor uses short
    expect(drawImage.mock.calls.find(([source]) => source === obstacle)?.[4]).toBe(Math.max(...floorHeights));
    bake.mockClear();
    drawImage.mockClear();
    frame!(700);
    expect(bake).not.toHaveBeenCalled(); // no sprite resolution for an unchanged plan
    expect(drawImage.mock.calls.some(([source]) => source === tile)).toBe(true); // pixels still animate/paint

    bake.mockReturnValue(null);
    drawImage.mockClear();
    const invalidateSprites = vi.mocked(useHospitalScenery).mock.calls.at(-1)?.[1];
    invalidateSprites?.();
    expect(bake).toHaveBeenCalled();
    expect(drawImage.mock.calls.length).toBeGreaterThan(5);
    expect(drawImage.mock.calls.some(([source]) => source === tile || source === obstacle)).toBe(false);
  } finally {
    wrapper.unmount();
  }
});
