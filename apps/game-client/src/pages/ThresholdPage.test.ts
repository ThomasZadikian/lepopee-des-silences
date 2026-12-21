// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';

import ThresholdPage from './ThresholdPage.vue';
import { clearSelectedCharacter, selectCharacter } from '../features/account/selectedCharacter';

vi.mock('../features/camp/CampScene.vue', () => ({
  __esModule: true,
  default: { emits: ['enter'], template: `<button data-cross @click="$emit('enter')">Franchir</button>` },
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

async function crossCamp(view: VueWrapper) {
  await view.findAll('.threshold-link')[1].trigger('click');
  await vi.waitFor(() => expect(view.find('[data-cross]').exists()).toBe(true));
  expect(runStore.startRun).not.toHaveBeenCalled();
  await view.get('[data-cross]').trigger('click');
  await flushPromises();
}

async function finishPalaceOpening(mode: 'movie' | 'error', porteurName = 'Le Porteur') {
  const film = document.body.querySelector('video')!;
  if (mode === 'movie') {
    film.currentTime = 8;
    film.dispatchEvent(new Event('timeupdate'));
  } else film.dispatchEvent(new Event('error'));
  await flushPromises();

  expect(document.body.querySelector('[data-dialogue-previous]')).toBeNull();
  for (const speaker of ['Mina Rastre', 'Satyr Rastre', 'Hizumi Mastore', porteurName]) {
    const active = document.body.querySelector('[data-dialogue-active]');
    expect(active?.textContent).toContain(speaker);
    expect(active?.textContent).toContain('PLACEHOLDER');
    expect(router.push).not.toHaveBeenCalled();
    const advance = active!.querySelector<HTMLButtonElement>('[data-dialogue-advance]')!;
    if (advance.textContent?.trim() === 'Afficher la réplique') {
      advance.click();
      await flushPromises();
      expect(document.body.querySelector('[data-dialogue-active]')).toBe(active);
      expect(active!.querySelector('[data-dialogue-text]')?.textContent).toBe('PLACEHOLDER');
    }
    advance.click();
    await flushPromises();
  }
  expect(document.body.querySelector('[data-dialogue-active]')).toBeNull();
  if (mode === 'movie') {
    expect(router.push).not.toHaveBeenCalled();
    film.dispatchEvent(new Event('ended'));
    await flushPromises();
  }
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

  it('starts a run directly (no resumable run) without an ATB choice', async () => {
    runStore.startRun.mockImplementationOnce(async () => {
      runStore.currentRun = { id: 'run-tactical', party: { members: [{ displayName: 'Elyas' }] } };
    });
    const wrapper = mount(ThresholdPage, { attachTo: document.body });
    await flushPromises();
    await wrapper.get('[data-mode-discover]').trigger('click');
    await crossCamp(wrapper);

    expect(document.body.textContent).not.toContain('Tempo');
    expect(document.body.querySelector('input[value="Atb"]')).toBeNull();
    expect(runStore.startRun).toHaveBeenCalledWith();
    expect(wrapper.get('audio').element.loop).toBe(true);
    expect(wrapper.get('audio').element.volume).toBe(.22);
    expect(vi.mocked(HTMLMediaElement.prototype.pause).mock.contexts).toContain(wrapper.get('audio').element);
    expect(document.body.querySelector('video')?.getAttribute('src')).toContain('palace-opening.mp4');
    expect(router.push).not.toHaveBeenCalled();
    await finishPalaceOpening('movie', 'Elyas Hisore');
    expect(router.push).toHaveBeenCalledExactlyOnceWith('/run/run-tactical');
  });

  it('shows free exploration even if an old host advertises the Hall loop', async () => {
    getAvailability.mockResolvedValue({ enabled: true, hallCombatLoop: true, message: null });
    const view = mount(ThresholdPage, { attachTo: document.body });
    await flushPromises();

    await view.get('[data-mode-discover]').trigger('click');
    expect(view.text()).not.toContain('Exploration libre · Hall et Palier');
    expect(view.find('.portal-preparation').exists()).toBe(false);
    await crossCamp(view);
    expect(runStore.startRun).toHaveBeenCalledWith();
    expect(document.body.querySelector('video')?.getAttribute('src')).toContain('palace-opening.mp4');
    expect(router.push).not.toHaveBeenCalled();
    await finishPalaceOpening('error');
    expect(router.push).toHaveBeenCalledExactlyOnceWith('/run/run-tactical');
  });

  it('starts without offering obsolete difficulty forecasts outside the Hall too', async () => {
    const view = mount(ThresholdPage);
    await flushPromises();

    expect(view.find('.portal-preparation').exists()).toBe(false);
    await view.get('[data-mode-discover]').trigger('click');
    await crossCamp(view);
    expect(runStore.startRun).toHaveBeenCalledWith();
    view.unmount();
  });

  it('does not open the film if creation fails', async () => {
    runStore.startRun.mockResolvedValueOnce(undefined);
    const view = mount(ThresholdPage, { attachTo: document.body });
    await flushPromises();
    await view.get('[data-mode-discover]').trigger('click');
    await crossCamp(view);
    expect(document.body.querySelector('video')).toBeNull();
    expect(router.push).not.toHaveBeenCalled();
    view.unmount();
  });

  it.each(['game setting', 'OS preference'])('respects disabled motion from the %s', async (source) => {
    if (source === 'game setting') localStorage.setItem('leds.infinite-way.hall.motion', 'off');
    else vi.stubGlobal('matchMedia', vi.fn(() => ({ matches: true })));
    try {
      const view = mount(ThresholdPage, { attachTo: document.body });
      await flushPromises();
      await view.get('[data-mode-discover]').trigger('click');
      await crossCamp(view);
      expect(document.body.querySelector('video')).toBeNull();
      expect(router.push).toHaveBeenCalledExactlyOnceWith('/run/run-tactical');
      view.unmount();
    } finally { vi.unstubAllGlobals(); }
  });

  it('cancels the pending introduction if the player leaves the page', async () => {
    const view = mount(ThresholdPage, { attachTo: document.body });
    await flushPromises();
    await view.get('[data-mode-discover]').trigger('click');
    await crossCamp(view);
    expect(document.body.querySelector('video')).not.toBeNull();
    view.unmount();
    expect(document.body.querySelector('video')).toBeNull();
    expect(router.push).not.toHaveBeenCalled();
  });

  it('opens on the Nocturne title and enters the current run through Découvrir Le Palais', async () => {
    const view = mount(ThresholdPage, { attachTo: document.body });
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
    const view = mount(ThresholdPage);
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

  it('uses the normal start command, preserves the opening and enters the canonical spatial Hall', async () => {
    runStore.startRun.mockImplementationOnce(async () => {
      runStore.currentRun = { id: 'run-spatial', explorationMode: 'spatial' };
    });
    const page = mount(ThresholdPage, { attachTo: document.body });
    try {
      await flushPromises();
      await page.get('[data-mode-discover]').trigger('click');
      await crossCamp(page);
      expect(runStore.startRun).toHaveBeenCalledExactlyOnceWith();
      expect(document.body.querySelector('video')).not.toBeNull();
      await finishPalaceOpening('movie');
      expect(router.push).toHaveBeenCalledExactlyOnceWith('/run/run-spatial/hall');
    } finally { page.unmount(); }
  });

  it('resumes the saved spatial Hall from server mode without starting or replaying the opening', async () => {
    runStore.resumableRun = { id: 'run-spatial', seed: 'S', currentRoomNumber: 1, status: 'Active' };
    runStore.loadRun.mockImplementationOnce(async () => {
      runStore.currentRun = { id: 'run-spatial', explorationMode: 'spatial' };
    });
    const page = mount(ThresholdPage, { attachTo: document.body });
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
    const page = mount(ThresholdPage);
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
    const view = mount(ThresholdPage);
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
    const view = mount(ThresholdPage);
    await flushPromises();
    expect(view.find('[data-mode-back]').exists()).toBe(true);
    expect(runStore.loadResumableRun).toHaveBeenCalledTimes(1);
    await view.get('[data-mode-back]').trigger('click');
    expect(router.replace).toHaveBeenCalledWith({ name: 'threshold' });
    expect(view.find('[data-mode-discover]').exists()).toBe(true);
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
    await wrapper.get('[data-mode-discover]').trigger('click');
    await wrapper.findAll('.threshold-link')[0].trigger('click');
    await flushPromises();
    expect(runStore.startRun).not.toHaveBeenCalled();

    expect(document.body.querySelector('video')).toBeNull();
    expect(runStore.loadRun).toHaveBeenCalledWith('run-recovered');
    expect(router.push).toHaveBeenCalledWith('/run/run-recovered');
  });

  it('uses the same Nocturne theme on the threshold and its teleported confirmation, without abandoning on cancel', async () => {
    runStore.resumableRun = { id: 'existing', seed: 'A', currentRoomNumber: 1, status: 'Active' };
    const view = mount(ThresholdPage, { attachTo: document.body });
    await flushPromises();

    expect(view.get('.threshold-screen').classes()).toContain('nocturne-ui');
    await view.get('[data-mode-discover]').trigger('click');
    expect(view.findAll('.threshold-link')[0].classes()).toContain('threshold-link--primary');
    await crossCamp(view);

    const dialog = document.body.querySelector('.confirm-dialog');
    expect(dialog?.classList.contains('nocturne-ui')).toBe(true);
    dialog?.querySelector<HTMLButtonElement>('.confirm-btn--cancel')?.click();
    await flushPromises();
    expect(document.body.querySelector('.confirm-dialog')).toBeNull();
    expect(runStore.abandonResumableRun).not.toHaveBeenCalled();
    view.unmount();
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
    await wrapper.get('[data-mode-discover]').trigger('click');
    await crossCamp(wrapper);
    await document.body.querySelector<HTMLButtonElement>('.confirm-btn--danger')!.click();
    await flushPromises();

    expect(runStore.abandonResumableRun).toHaveBeenCalledWith();
    expect(runStore.startRun).toHaveBeenCalledWith();
    expect(runStore.abandonResumableRun.mock.invocationCallOrder[0])
      .toBeLessThan(runStore.startRun.mock.invocationCallOrder[0]);
    expect(router.push).not.toHaveBeenCalled();
    document.body.querySelector<HTMLButtonElement>('dialog button')!.click();
    await flushPromises();
    expect(router.push).toHaveBeenCalledExactlyOnceWith('/run/run-tactical');
    wrapper.unmount();
  });
});
