// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { createPinia, setActivePinia } from 'pinia';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';

import RunPage from './RunPage.vue';
import { useTacticalCombatStore } from '../features/combat/stores/useTacticalCombatStore';
import type { TacticalCombatRuntimeDto } from '../features/combat/types/combatContracts';
import { useRunStore } from '../features/runs/stores/runStore';
import type { RunDto } from '../features/runs/types/runTypes';

vi.mock('vue-router', () => ({ useRoute: () => ({ params: {} }), useRouter: () => ({}) }));
vi.mock('../features/side-battle/HallSideBattle.vue', () => ({
  __esModule: true,
  default: { template: '<div class="battle-controls"><slot name="session" /><slot name="developer-tools" /></div>' },
}));

const currentRoom = {
  id: 'room',
  catalogRoomKey: 'room.halldentree',
  catalogName: 'Le Hall',
  state: 'Active',
  nodes: [],
  availableNodes: [],
  groundItems: [],
};
const session = 'button[aria-label="Ouvrir le menu de session"]';
const developer = 'button[title="DevTools"]';

function mountRun(mode: RunDto['mode'], { combat = false } = {}) {
  useRunStore().currentRun = {
    id: 'run-1', mode, currentRoom, status: 'Active', activeCombatId: combat ? 'combat' : null,
  } as RunDto;
  if (combat) useTacticalCombatStore().combat = { id: 'combat' } as TacticalCombatRuntimeDto;

  return mount(RunPage, {
    global: {
      stubs: {
        InfiniteWayRunBoard: { template: '<div class="map-controls"><slot name="session-controls" /></div>' },
        LivingWalls: true,
        RunStatusRibbon: true,
        RoomClimateEffects: true,
        TeamMicroMenu: true,
        teleport: true,
      },
    },
  });
}

describe('RunPage session and test controls', () => {
  beforeEach(() => {
    setActivePinia(createPinia());
    vi.stubEnv('DEV', true);
    vi.stubEnv('VITE_GAME_CLIENT_DEVTOOLS_ENABLED', 'true');
  });
  afterEach(() => vi.unstubAllEnvs());

  it('keeps only the session control without the old status bar on a normal run', async () => {
    const view = mountRun('Normal');
    await view.get('.map-controls ' + session).trigger('click');
    expect(view.get('.session-menu__logout').text()).toBe('Se déconnecter');
    expect(view.findAll(session)).toHaveLength(1);
    expect(view.find('.es-runbar-tab, .es-runbar, .es-runbar__ref-link').exists()).toBe(false);
    expect(view.find(developer).exists()).toBe(false);
    view.unmount();
  });

  it('puts exactly one DevTools button beside Session in sandbox exploration', async () => {
    const view = mountRun('DeveloperSandbox');
    expect(view.find('.map-controls ' + session).exists()).toBe(true);
    expect(view.get('.map-controls ' + developer).attributes('aria-haspopup')).toBe('dialog');
    expect(view.findAll(developer)).toHaveLength(1);
    view.unmount();
  });

  it('makes Session and DevTools available inside the sandbox combat', async () => {
    const view = mountRun('DeveloperSandbox', { combat: true });
    await vi.dynamicImportSettled();
    await flushPromises();
    expect(view.get('.battle-controls ' + session).exists()).toBe(true);
    expect(view.get('.battle-controls ' + developer).attributes('aria-haspopup')).toBe('dialog');
    expect(view.findAll(session)).toHaveLength(1);
    view.unmount();
  });

  it('leaves test controls disabled when their frontend flag is off', () => {
    vi.stubEnv('VITE_GAME_CLIENT_DEVTOOLS_ENABLED', 'false');
    const view = mountRun('DeveloperSandbox');
    expect(view.find(session).exists()).toBe(true);
    expect(view.find(developer).exists()).toBe(false);
    view.unmount();
  });
});
