// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { beforeEach, describe, expect, it, vi } from 'vitest';
import { loadInfiniteWay, type WaySnapshot } from '../features/infinite-way/infiniteWayApi';
import InfiniteWayPage from './InfiniteWayPage.vue';

vi.mock('../features/infinite-way/infiniteWayApi', () => ({ loadInfiniteWay: vi.fn() }));

const base: WaySnapshot = {
  seed: 17, currentNodeId: 'start', isComplete: false,
  resources: { fragments: 0, indices: 0, marques: 0 },
  nodes: [
    { id: 'start', level: 0, label: 'Départ', kind: 'start' },
    { id: 'archive', level: 1, label: 'Archives', kind: 'opening' },
  ],
  edges: [{ from: 'start', to: 'archive' }],
  choices: [{ id: 'archive', label: 'Archives', hint: 'Lire' }],
  visits: [],
};

const finished: WaySnapshot = {
  ...base, isComplete: true, currentNodeId: 'finish', choices: [],
  resources: { fragments: 0, indices: 2, marques: 0 },
  visits: [{ nodeId: 'archive', title: 'Les Archives', text: 'Deux indices.', delta: { fragments: 0, indices: 2, marques: 0 } }],
};

function setup() {
  return mount(InfiniteWayPage, { global: { stubs: ['RouterLink'] } });
}

describe('Infinite Way', () => {
  beforeEach(() => {
    vi.resetAllMocks();
    vi.mocked(loadInfiniteWay).mockResolvedValue(base);
  });

  it('uses the game engine to generate the first choices and resolve the selected route', async () => {
    vi.mocked(loadInfiniteWay).mockResolvedValueOnce(base).mockResolvedValueOnce(finished);
    const wrapper = setup();
    await flushPromises();

    await wrapper.get('button[aria-label="Carte : Archives"]').trigger('click');
    await flushPromises();

    expect(loadInfiniteWay).toHaveBeenNthCalledWith(1, undefined, []);
    expect(loadInfiniteWay).toHaveBeenNthCalledWith(2, 17, ['archive']);
    expect(wrapper.text()).toContain('Deux indices.');
    expect(wrapper.text()).toContain('+2 indices');
    expect(wrapper.find('.choices button').exists()).toBe(false);
  });

  it('keeps the previous state on network failure and allows a retry', async () => {
    vi.mocked(loadInfiniteWay).mockResolvedValueOnce(base)
      .mockRejectedValueOnce(new Error('Moteur indisponible'))
      .mockResolvedValueOnce(finished);
    const wrapper = setup();
    await flushPromises();
    await wrapper.get('.choices button').trigger('click');
    await flushPromises();
    expect(wrapper.get('[role="alert"]').text()).toBe('Moteur indisponible');
    expect(wrapper.get('.depth').text()).toContain('0 / 5');
    await wrapper.get('.choices button').trigger('click');
    await flushPromises();
    expect(wrapper.find('[role="alert"]').exists()).toBe(false);
    expect(wrapper.text()).toContain('Traversée terminée');
  });

  it('replays the same seed or requests a new one without carrying progress', async () => {
    vi.mocked(loadInfiniteWay).mockResolvedValueOnce(finished);
    const wrapper = setup();
    await flushPromises();
    await wrapper.findAll('.restart')[0]!.trigger('click');
    await flushPromises();
    await wrapper.findAll('.restart')[1]!.trigger('click');
    await flushPromises();
    expect(loadInfiniteWay).toHaveBeenNthCalledWith(2, 17, []);
    expect(loadInfiniteWay).toHaveBeenNthCalledWith(3, undefined, []);
  });
});
