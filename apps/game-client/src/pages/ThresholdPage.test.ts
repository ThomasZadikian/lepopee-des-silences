// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { flushPromises, mount } from '@vue/test-utils';

import ThresholdPage from './ThresholdPage.vue';

const getAvailability = vi.hoisted(() => vi.fn());
vi.mock('../features/runs/api/traversalAvailability', () => ({ getTraversalAvailability: getAvailability }));

const router = { push: vi.fn() };
const runStore: {
  resumableRun: { id: string; seed: string; currentRoomNumber: number; status: string } | null;
  currentRun: { id: string } | null;
  isLoading: boolean;
  isLoadingResumableRun: boolean;
  error: string | null;
  runActionError: string | null;
  loadResumableRun: ReturnType<typeof vi.fn>;
  loadRun: ReturnType<typeof vi.fn>;
  startRun: ReturnType<typeof vi.fn>;
  abandonResumableRun: ReturnType<typeof vi.fn>;
} = {
  resumableRun: null,
  currentRun: null,
  isLoading: false,
  isLoadingResumableRun: false,
  error: null,
  runActionError: null,
  loadResumableRun: vi.fn(),
  loadRun: vi.fn(),
  startRun: vi.fn(),
  abandonResumableRun: vi.fn(),
};

vi.mock('vue-router', () => ({
  useRouter: () => router,
}));

vi.mock('../features/runs/stores/runStore', () => ({
  useRunStore: () => runStore,
}));

describe('ThresholdPage tactical-only flow', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    getAvailability.mockResolvedValue({ enabled: true, message: null });
    runStore.resumableRun = null;
    runStore.currentRun = null;
    runStore.runActionError = null;
    runStore.abandonResumableRun.mockResolvedValue(true);
    runStore.startRun.mockImplementation(async () => {
      runStore.currentRun = { id: 'run-tactical' };
    });
  });

  afterEach(() => {
    document.body.innerHTML = '';
  });

  it('starts a run directly (no resumable run) without an ATB choice', async () => {
    const wrapper = mount(ThresholdPage, { attachTo: document.body });
    await flushPromises();
    await wrapper.findAll('.threshold-link')[1].trigger('click');
    await flushPromises();

    expect(document.body.textContent).not.toContain('Tempo');
    expect(document.body.querySelector('input[value="Atb"]')).toBeNull();
    expect(runStore.startRun).toHaveBeenCalledWith();
    expect(router.push).toHaveBeenCalledWith('/run/run-tactical');
  });

  it('opens the Hall loop without showing the preparation for other rooms', async () => {
    getAvailability.mockResolvedValue({ enabled: true, hallCombatLoop: true, message: null });
    const view = mount(ThresholdPage);
    await flushPromises();

    expect(view.text()).toContain('Hall du Palais · Traversée de combat en boucle');
    expect(view.find('.portal-preparation').exists()).toBe(false);
    await view.findAll('.threshold-link')[1].trigger('click');
    await flushPromises();
    expect(runStore.startRun).toHaveBeenCalledWith();
    expect(router.push).toHaveBeenCalledWith('/run/run-tactical');
  });

  it('takes the optional preparation only when starting a new traversal', async () => {
    const view = mount(ThresholdPage);
    await flushPromises();
    await view.get('.portal-preparation input').setValue(true);
    await flushPromises();
    await view.findAll('.threshold-link')[1].trigger('click');
    await flushPromises();

    expect(runStore.startRun).toHaveBeenCalledWith(true);
    expect(router.push).toHaveBeenCalledWith('/run/run-tactical');
    view.unmount();
  });

  it('only offers normal traversal entry points at the threshold', () => {
    const view = mount(ThresholdPage);
    expect(view.findAll('.threshold-link').map(button => button.get('.threshold-link__label').text())).toEqual([
      'Reprendre la traversée', 'Nouvelle traversée',
    ]);
    view.unmount();
  });

  it('shows suspension without loading, restarting or abandoning a traversal', async () => {
    getAvailability.mockResolvedValue({ enabled: false, message: 'Traversées suspendues.' });
    const view = mount(ThresholdPage);
    await flushPromises();
    expect(view.get('[role="status"]').text()).toContain('Traversées suspendues.');
    expect(view.find('.portal-preparation').exists()).toBe(false);
    for (const button of view.findAll<HTMLButtonElement>('.threshold-link')) {
      expect(button.element.disabled).toBe(true);
      await button.trigger('click');
    }
    expect(runStore.loadResumableRun).not.toHaveBeenCalled();
    expect(runStore.startRun).not.toHaveBeenCalled();
    expect(runStore.abandonResumableRun).not.toHaveBeenCalled();
    view.unmount();
  });

  it('lets the user return to the account character list', async () => {
    const wrapper = mount(ThresholdPage, { attachTo: document.body });

    await wrapper.get('.threshold-character-switch').trigger('click');

    expect(router.push).toHaveBeenCalledWith({ name: 'character-selection' });
  });

  it('resumes an active run recovered from the backend', async () => {
    runStore.resumableRun = {
      id: 'run-recovered',
      seed: 'old-seed',
      currentRoomNumber: 3,
      status: 'Active',
    };
    runStore.loadRun.mockImplementationOnce(async () => {
      runStore.currentRun = { id: 'run-recovered' };
    });
    const wrapper = mount(ThresholdPage, { attachTo: document.body });

    await flushPromises();
    await wrapper.get('.portal-preparation input').setValue(true);
    await flushPromises();
    await wrapper.findAll('.threshold-link')[0].trigger('click');
    await flushPromises();
    expect(runStore.startRun).not.toHaveBeenCalled();

    expect(runStore.loadRun).toHaveBeenCalledWith('run-recovered');
    expect(router.push).toHaveBeenCalledWith('/run/run-recovered');
  });

  it('abandons the discovered open run before starting a new traversal', async () => {
    runStore.resumableRun = {
      id: 'run-existing',
      seed: 'old-seed',
      currentRoomNumber: 3,
      status: 'Active',
    };
    const wrapper = mount(ThresholdPage, { attachTo: document.body });

    await flushPromises();
    await wrapper.findAll('.threshold-link')[1].trigger('click');
    await document.body.querySelector<HTMLButtonElement>('.confirm-btn--danger')!.click();
    await flushPromises();

    expect(runStore.abandonResumableRun).toHaveBeenCalledWith();
    expect(runStore.startRun).toHaveBeenCalledWith();
    expect(runStore.abandonResumableRun.mock.invocationCallOrder[0])
      .toBeLessThan(runStore.startRun.mock.invocationCallOrder[0]);
  });
});
