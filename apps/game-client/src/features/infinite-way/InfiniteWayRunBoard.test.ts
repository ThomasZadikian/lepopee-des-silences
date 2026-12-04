// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import type { NodeDto, RoomDto } from '../runs/types/runTypes';
import InfiniteWayRunBoard from './InfiniteWayRunBoard.vue';

const update = vi.fn();
const dispose = vi.fn();
vi.mock('./hallBoard', () => ({ createHallBoard: () => ({ update, dispose }) }));

function node(id: string, type: string, row: number, parents: string[]): NodeDto {
  return { id, type, row, lane: 0, parentNodeIds: parents, riskLevel: 0, rewardProfile: 'standard',
    state: 'Available', isBoss: false, isInitial: row === 0, hasChosenEventOption: false };
}
const memory = node('m', 'Memory', 0, []);
const exit = { ...node('end', 'Exit', 1, ['m']), exitDestinationDisplayName: 'Couloirs' };
function room(availableNodes: NodeDto[], nodes: NodeDto[] = [memory, exit]): RoomDto {
  return { id: 'room', catalogName: 'Le Hall', catalogRoomKey: 'room.halldentree', depth: 0, theme: 'seuil',
    roomType: 'Threshold', state: 'Active', currentNodeDepth: 0, maxNodeDepth: 1, totalNodeCount: 2,
    bossPreview: null, nodes, availableNodes, layoutTemplateKey: 'infinite-way-v1', layoutTemplateVersion: '1',
    grid: {} as RoomDto['grid'] };
}
describe('Infinite Way run board', () => {
  beforeEach(() => {
    localStorage.clear(); vi.clearAllMocks();
    vi.stubGlobal('matchMedia', vi.fn(() => ({ matches: true, addEventListener: vi.fn(), removeEventListener: vi.fn() })));
  });
  afterEach(() => vi.unstubAllGlobals());

  it('only emits a visit for an available event and uses the exit command for an open door', async () => {
    const view = mount(InfiniteWayRunBoard, { props: { room: room([memory]), busy: false } });
    await flushPromises();
    expect(view.get('.reachable button').text()).toContain('Mémoire');
    expect(view.findAll('.reachable button')).toHaveLength(1);
    await view.get('.reachable button').trigger('click');
    expect(view.emitted('enter')).toEqual([['m']]);
    await view.setProps({ room: room([exit], [{ ...memory, state: 'Resolved' }, exit]) });
    expect(view.get('.reachable button').text()).toContain('Couloirs');
    expect(view.findAll('.walked')).toHaveLength(1);
    await view.get('.reachable button').trigger('click');
    expect(view.emitted('exit')).toEqual([['end']]);
    view.unmount();
  });

  it('opens the isolated Hall prototype only in the Hall and returns without choosing a node', async () => {
    const view = mount(InfiniteWayRunBoard, {
      props: { room: room([memory]), busy: false },
      global: { stubs: { HallSideBattle: { template: '<button class="close-test" @click="$emit(\'close\')">Retour</button>' } } },
    });
    const opener = () => view.findAll('button').find(button => button.text() === 'Tester le combat de profil');
    expect(opener()).toBeDefined();
    await opener()!.trigger('click');
    await vi.dynamicImportSettled();
    await view.get('.close-test').trigger('click');
    expect(view.find('.close-test').exists()).toBe(false);
    expect(view.emitted('enter')).toBeUndefined();
    await view.setProps({ room: { ...room([memory]), catalogRoomKey: 'room.couloir' } });
    expect(opener()).toBeUndefined();
    view.unmount();
  });

  it('initializes without animation from the OS and applies the saved override', async () => {
    const view = mount(InfiniteWayRunBoard, { props: { room: room([memory]), busy: false } });
    await vi.dynamicImportSettled();
    expect(view.classes()).toContain('still');
    await view.get('.tools button[aria-pressed]').trigger('click');
    expect(view.classes()).not.toContain('still');
    expect(update).toHaveBeenLastCalledWith(expect.objectContaining({ motion: true }));
    expect(localStorage.getItem('leds.infinite-way.hall.motion')).toBe('on');
    view.unmount();
  });
});
