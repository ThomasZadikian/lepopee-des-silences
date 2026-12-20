// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { createPinia, setActivePinia } from 'pinia';
import { beforeEach, expect, it, vi } from 'vitest';
import RunPage from './RunPage.vue';
import { useRunStore } from '../features/runs/stores/runStore';
import { useTacticalCombatStore } from '../features/combat/stores/useTacticalCombatStore';
import type { RunDto } from '../features/runs/types/runTypes';
import { PALIER_ROOM_KEY } from '../features/infinite-way/palierRoomKey';

const router = vi.hoisted(() => ({ replace: vi.fn(), params: { runId: 'run-1' } }));
vi.mock('vue-router', () => ({ useRoute: () => router, useRouter: () => router }));
const mountPage = () => mount(RunPage, { global: { stubs: {
  GameShellLayout: { template: '<main><slot /></main>' },
  HallSideBattle: { template: '<div><slot name="developer-tools" /></div>' },
} } });
beforeEach(() => {
  setActivePinia(createPinia());
  router.replace.mockReset();
  useRunStore().currentRun = { id: 'run-1', mode: 'Normal', currentRoom: {}, explorationMode: 'spatial' } as RunDto;
});
it.each([['room.halldentree', 'hall'], [PALIER_ROOM_KEY, 'palier']])('restores %s directly', async (key, path) => {
  useRunStore().currentRun!.currentRoom.catalogRoomKey = key;
  const view = mountPage();
  await flushPromises();
  expect(router.replace).toHaveBeenCalledExactlyOnceWith('/run/run-1/' + path);
  expect(view.find('canvas').exists()).toBe(false);
  view.unmount();
});
it('keeps an archived save without replay, conversion or automatic abandonment', async () => {
  const store = useRunStore();
  store.currentRun!.explorationMode = 'legacyNode';
  const abandon = vi.spyOn(store, 'abandonCurrentRun');
  const view = mountPage();
  await flushPromises();
  expect(view.text()).toContain('sauvegarde est conservée');
  expect(router.replace).not.toHaveBeenCalled();
  await view.get('button').trigger('click');
  expect(abandon).not.toHaveBeenCalled();
  expect(router.replace).toHaveBeenCalledWith({ name: 'threshold' });
  view.unmount();
});
it('returns from training to the exact source Hall without abandoning it', async () => {
  const store = useRunStore();
  Object.assign(store.currentRun!, { mode: 'DeveloperCombatTraining', explorationMode: 'legacyNode', developerSourceRunId: 'source' });
  useTacticalCombatStore().combat = { id: 'combat' } as any;
  const abandon = vi.spyOn(store, 'abandonCurrentRun');
  const view = mountPage();
  await view.get('button').trigger('click');
  expect(router.replace).toHaveBeenCalledWith({ name: 'run', params: { runId: 'source' } });
  expect(abandon).not.toHaveBeenCalled();
  view.unmount();
});
