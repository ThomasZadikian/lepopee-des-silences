// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { createPinia } from 'pinia';
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';

import ThresholdPage from './ThresholdPage.vue';
import { clearSelectedCharacter, selectCharacter } from '../features/account/selectedCharacter';

vi.mock('../features/camp/CampScene.vue', () => ({
  __esModule: true,
  default: { emits: ['enter'], template: `<button data-cross @click="$emit('enter')">Franchir</button>` },
}));

vi.mock('../features/temple/TemplePreview.vue', () => ({
  __esModule: true,
  default: { emits: ['leave'], template: `<button data-close-temple @click="$emit('leave')">Quitter le temple</button>` },
}));

const getAvailability = vi.hoisted(() => vi.fn());
vi.mock('../features/runs/api/traversalAvailability', () => ({ getTraversalAvailability: getAvailability }));

const router = { push: vi.fn(), replace: vi.fn() };
const route = { query: {} as Record<string, string> };
const runStore: {
  resumableRun: { id: string; seed: string; currentRoomNumber: number; status: string } | null;
  currentRun: { id: string; explorationMode?: 'legacyNode' | 'spatial'; currentRoom?: { catalogRoomKey: string }; party?: { members: { displayName: string }[] } } | null;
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
  useRoute: () => route,
}));

vi.mock('../features/runs/stores/runStore', () => ({
  useRunStore: () => runStore,
}));

// The real explorer notebook reads the profile from Pinia, as it does in the app.
function mountThreshold(attachTo?: HTMLElement) {
  return mount(ThresholdPage, { attachTo, global: { plugins: [createPinia()] } });
}

async function crossCamp(view: VueWrapper) {
  await view.findAll('.threshold-link')[1].trigger('click');
  await vi.waitFor(() => expect(view.find('[data-cross]').exists()).toBe(true));
  expect(runStore.startRun).not.toHaveBeenCalled();
  await view.get('[data-cross]').trigger('click');
  await flushPromises();
}

describe('ThresholdPage tactical-only flow', () => {
  beforeEach(() => {
    vi.clearAllMocks();
    selectCharacter('fixture-character');
    route.query = {};
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
    vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
    localStorage.clear();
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
    clearSelectedCharacter();
    vi.restoreAllMocks();
    document.body.innerHTML = '';
  });

  it('opens on the Nocturne title and enters the current run through Découvrir Le Palais', async () => {
    const view = mountThreshold(document.body);
    expect(view.get('h1').text()).toBe('Le tome des silences - Infinite way');
    expect(view.get<HTMLButtonElement>('[data-mode-infinity]').element.disabled).toBe(true);
    expect(view.text()).toContain('En construction');
    expect(view.text()).not.toContain('Commencer ou retrouver une traversée.');
    expect(view.find('.threshold-link').exists()).toBe(false);

    await view.get('[data-mode-discover]').trigger('click');
    expect(view.get('h1').text()).toBe('Le tome des silences - Infinite way');
    expect(document.activeElement).toBe(view.get('h1').element);
    expect(view.findAll('.threshold-link').map(button => button.get('.threshold-link__label').text())).toEqual([
      'Reprendre la traversée', 'Nouvelle traversée',
    ]);

    await view.get('[data-mode-back]').trigger('click');
    expect(view.get('h1').text()).toBe('Le tome des silences - Infinite way');
    expect(document.activeElement).toBe(view.get('[data-mode-discover]').element);
    expect(runStore.startRun).not.toHaveBeenCalled();
    expect(runStore.loadRun).not.toHaveBeenCalled();
    expect(runStore.abandonResumableRun).not.toHaveBeenCalled();
    view.unmount();
  });

  it('shows suspension without loading, restarting or abandoning a traversal', async () => {
    getAvailability.mockResolvedValue({ enabled: false, message: 'Traversées suspendues.' });
    const view = mountThreshold();
    await flushPromises();
    await view.get('[data-mode-discover]').trigger('click');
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

  it('resumes the saved spatial Hall from server mode without starting or replaying the opening', async () => {
    runStore.resumableRun = { id: 'run-spatial', seed: 'S', currentRoomNumber: 1, status: 'Active' };
    runStore.loadRun.mockImplementationOnce(async () => {
      runStore.currentRun = { id: 'run-spatial', explorationMode: 'spatial' };
    });
    const page = mountThreshold(document.body);
    try {
      await flushPromises();
      await page.get('[data-mode-discover]').trigger('click');
      await page.findAll('.threshold-link')[0].trigger('click');
      await flushPromises();
      expect(runStore.loadRun).toHaveBeenCalledExactlyOnceWith('run-spatial');
      expect(runStore.startRun).not.toHaveBeenCalled();
      expect(document.body.querySelector('video')).toBeNull();
      expect(router.push).toHaveBeenCalledExactlyOnceWith('/run/run-spatial/hall');
    } finally { page.unmount(); }
  });

  it('resumes directly in the current Palier instead of replaying the Hall', async () => {
    runStore.resumableRun = { id: 'run-palier', seed: 'S', currentRoomNumber: 2, status: 'Active' };
    runStore.loadRun.mockImplementationOnce(async () => {
      runStore.currentRun = { id: 'run-palier', explorationMode: 'spatial', currentRoom: { catalogRoomKey: 'room.palier' } };
    });
    const page = mountThreshold();
    try {
      await flushPromises();
      await page.get('[data-mode-discover]').trigger('click');
      await page.findAll('.threshold-link')[0].trigger('click');
      await flushPromises();
      expect(router.push).toHaveBeenCalledExactlyOnceWith('/run/run-palier/palier');
      expect(runStore.startRun).not.toHaveBeenCalled();
    } finally { page.unmount(); }
  });

  it('shows the title without looking up a run until an incarnation has been chosen', async () => {
    clearSelectedCharacter();
    const view = mountThreshold();
    await flushPromises();

    expect(view.get('h1').text()).toBe('Le tome des silences - Infinite way');
    expect(getAvailability).not.toHaveBeenCalled();
    expect(runStore.loadResumableRun).not.toHaveBeenCalled();

    await view.get('[data-mode-discover]').trigger('click');
    expect(router.push).toHaveBeenCalledWith({ name: 'character-selection', query: { decouvrir: '1' } });
    expect(runStore.startRun).not.toHaveBeenCalled();
    view.unmount();
  });

  it('reopens discovery after selection and clears the continuation on return', async () => {
    route.query = { decouvrir: '1' };
    const view = mountThreshold();
    await flushPromises();
    expect(view.find('[data-mode-back]').exists()).toBe(true);
    expect(runStore.loadResumableRun).toHaveBeenCalledTimes(1);
    await view.get('[data-mode-back]').trigger('click');
    expect(router.replace).toHaveBeenCalledWith({ name: 'threshold' });
    expect(view.find('[data-mode-discover]').exists()).toBe(true);
    view.unmount();
  });

  it('lets the user return to the account character list', async () => {
    const wrapper = mountThreshold(document.body);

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
    const wrapper = mountThreshold(document.body);

    await flushPromises();
    await wrapper.get('[data-mode-discover]').trigger('click');
    await wrapper.findAll('.threshold-link')[0].trigger('click');
    await flushPromises();
    expect(runStore.startRun).not.toHaveBeenCalled();

    expect(document.body.querySelector('video')).toBeNull();
    expect(runStore.loadRun).toHaveBeenCalledWith('run-recovered');
    expect(router.push).toHaveBeenCalledWith('/run/run-recovered');
  });


  it.each([false, true])('opens the temple without starting or abandoning a run (saved run: %s)', async (savedRun) => {
    if (savedRun) runStore.resumableRun = { id: 'existing', seed: 'A', currentRoomNumber: 1, status: 'Active' };
    const view = mountThreshold(document.body);
    try {
      await flushPromises();
      await view.get('[data-mode-discover]').trigger('click');
      await crossCamp(view);
      await vi.waitFor(() => expect(view.find('[data-close-temple]').exists()).toBe(true));
      expect(document.body.querySelector('video')).toBeNull();
      expect(runStore.startRun).not.toHaveBeenCalled();
      expect(runStore.abandonResumableRun).not.toHaveBeenCalled();
      expect(router.push).not.toHaveBeenCalled();
      expect(view.get('.threshold-screen').attributes('inert')).toBeDefined();
      await view.get('[data-close-temple]').trigger('click');
      await flushPromises();
      expect(view.find('[data-close-temple]').exists()).toBe(false);
      expect(document.activeElement).toBe(view.findAll('.threshold-link')[1]?.element);
      expect(runStore.abandonResumableRun).not.toHaveBeenCalled();
    } finally { view.unmount(); }
  });

});
