// @vitest-environment jsdom
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import { flushPromises, mount } from '@vue/test-utils';
import { replayHall, type HallSnapshot } from '../features/infinite-way/infiniteWayHallApi';
import InfiniteWayHallPage from './InfiniteWayHallPage.vue';

vi.mock('../features/infinite-way/infiniteWayHallApi', () => ({ replayHall: vi.fn() }));
const update = vi.fn();
const dispose = vi.fn();
vi.mock('../features/infinite-way/hallBoard', () => ({ createHallBoard: () => ({ update, dispose }) }));

const start: HallSnapshot = {
  seed: 13, currentNodeId: 'hall-entree', isComplete: false, vitality: 85,
  clues: 0, fragments: 0, soiledCarpet: false, visits: [],
  nodes: [
    { id: 'hall-entree', label: 'Entrée', level: 0, kind: 'threshold' },
    { id: 'majordome', label: 'Majordome', level: 1, kind: 'event', eventType: 'Rencontre' },
    { id: 'the', label: 'Service du thé', level: 2, kind: 'event', eventType: 'Repos' },
  ],
  edges: [{ from: 'hall-entree', to: 'majordome' }, { from: 'majordome', to: 'the' }],
  choices: [{ id: 'majordome', label: 'Majordome', hint: 'Rencontre.' }],
};

const pending: HallSnapshot = {
  ...start, currentNodeId: 'the', choices: [],
  visits: [{ nodeId: 'the', pathToken: 'the', title: 'Service du thé', text: 'Le thé est servi.',
    delta: { fragments: 0, indices: 0, marques: 0 }, event: { eventType: 'Repos', title: 'Thé', description: '' } }],
  pendingEvent: { nodeId: 'the', choices: [{ choiceId: 'boire', label: 'Boire', consequencePreview: '' }] },
};

const setUp = () => mount(InfiniteWayHallPage, { global: { stubs: ['RouterLink'] } });

describe('Infinite Way Hall', () => {
  beforeEach(() => {
    vi.clearAllMocks(); localStorage.clear();
    vi.stubGlobal('matchMedia', vi.fn(() => ({ matches: true, addEventListener: vi.fn(), removeEventListener: vi.fn() })));
    vi.mocked(replayHall).mockResolvedValue(start);
  });
  afterEach(() => vi.unstubAllGlobals());

  it('uses the system motion preference, saves overrides, and tears down the renderer', async () => {
    const view = setUp();
    await flushPromises();
    expect(view.get('.head-actions button').text()).toContain('non');
    await view.get('.head-actions button').trigger('click');
    expect(view.get('.head-actions button').text()).toContain('oui');
    expect(localStorage.getItem('leds.infinite-way.hall.motion')).toBe('on');
    await vi.dynamicImportSettled();
    expect(update).toHaveBeenLastCalledWith(expect.objectContaining({ motion: true }));
    view.unmount();
    expect(dispose).toHaveBeenCalledOnce();
  });

  it('selects a graph node without changing routes', async () => {
    const view = setUp(); await flushPromises();
    await view.get('button[aria-label="Plateau : Majordome, Rencontre"]').trigger('click');
    await flushPromises();
    expect(replayHall).toHaveBeenNthCalledWith(2, 13, ['majordome']);
    view.unmount();
  });

  it('sends the reply for the selected event rather than choosing an extra node', async () => {
    vi.mocked(replayHall).mockResolvedValueOnce(pending);
    const view = setUp(); await flushPromises();
    expect(view.find('[aria-label="Chemins possibles"]').exists()).toBe(false);
    await view.get('[aria-label="Réponses à l’événement"] button').trigger('click');
    expect(replayHall).toHaveBeenNthCalledWith(2, 13, ['the~boire']);
    view.unmount();
  });
});
