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
  afterEach(() => { vi.unstubAllGlobals(); vi.useRealTimers(); });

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

  it('uses the normal event action for a reachable Hall combat', async () => {
    const combat = node('hall-combat', 'Combat', 0, []);
    const view = mount(InfiniteWayRunBoard, { props: { room: room([combat], [combat]), busy: false } });
    const button = view.get('.reachable button');
    expect(button.text()).toContain('Combat');
    await button.trigger('click');
    expect(view.emitted('enter')).toEqual([['hall-combat']]);
    expect(view.findAll('.tools button')).toHaveLength(2); // Laws and animations, no combat bypass.
    view.unmount();
  });

  it('traces an available node and exactly its two direct continuations without unlocking them', async () => {
    const rest = node('rest', 'Rest', 0, []);
    const object = node('object', 'Item', 1, ['rest']);
    const combat = { ...node('combat', 'Combat', 1, ['rest', 'm']), lane: 2 };
    const decoy = { ...node('decoy', 'Merchant', 1, ['m']), lane: 4 };
    const door = { ...exit, row: 2, parentNodeIds: ['object', 'combat', 'decoy'] };
    const nodes = [memory, rest, object, combat, decoy, door];
    const view = mount(InfiniteWayRunBoard, { props: { room: room([memory, rest], nodes), busy: false } });
    await flushPromises();
    expect(view.get('.route-preview').text()).toContain('2 choix accessibles');
    expect(view.findAll('.previewed')).toHaveLength(0);
    const restButton = view.findAll('.reachable button')[1]!;
    await restButton.trigger('pointerenter');
    expect(view.findAll('.previewed').map(link => link.attributes('data-route'))).toEqual([
      'start:rest', 'rest:object', 'rest:combat',
    ]);
    expect(view.findAll('.route-chip').map(chip => chip.text())).toEqual(['✦ Objet', '✷ Combat']);
    expect(view.findAll('.foreshadowed button')).toHaveLength(0);
    expect(view.findAll('.reachable button')).toHaveLength(2);
    expect(update).toHaveBeenLastCalledWith(expect.objectContaining({ preview: ['object', 'combat'], hovered: 'rest' }));
    expect(view.emitted('enter')).toBeUndefined();
    await restButton.trigger('pointerleave');
    expect(view.findAll('.previewed')).toHaveLength(0);

    const memoryButton = view.findAll('.reachable button')[0]!;
    await memoryButton.trigger('focus');
    expect(memoryButton.attributes('aria-describedby')).toBe('hall-route-preview');
    expect(view.findAll('.route-chip').map(chip => chip.text())).toEqual(['✷ Combat', '¤ Marchand']);
    expect(view.findAll('.previewed').map(link => link.attributes('data-route'))).toEqual([
      'start:m', 'm:combat', 'm:decoy',
    ]);
    await view.setProps({ busy: true });
    expect(view.findAll('.previewed')).toHaveLength(0);
    await memoryButton.trigger('click');
    expect(view.emitted('enter')).toBeUndefined();
    view.unmount();
  });

  it('leaves other rooms on their existing map presentation', async () => {
    const view = mount(InfiniteWayRunBoard, { props: { room: { ...room([memory]), catalogRoomKey: 'room.autre' }, busy: false } });
    await flushPromises();
    await view.get('.reachable button').trigger('pointerenter');
    expect(view.find('.route-preview').exists()).toBe(false);
    expect(view.findAll('.locked').some(point => point.text().includes('Couloirs'))).toBe(true);
    expect(view.findAll('.previewed')).toHaveLength(0);
    view.unmount();
  });

  it('moves the Hall projection on selection and commits once when the animation ends', async () => {
    const view = mount(InfiniteWayRunBoard, { props: { room: room([memory]), busy: false } });
    await view.get('.tools button[aria-pressed]').trigger('click');
    const button = view.get('.reachable button');
    await button.trigger('click');
    expect(view.get('.graph').classes()).toContain('advancing');
    expect(button.attributes('aria-disabled')).toBe('true');
    expect(view.findAll('.previewed')).toHaveLength(2);
    expect(view.emitted('enter')).toBeUndefined();
    await button.trigger('click');
    await view.get('.advance-scene').trigger('animationend');
    await view.get('.advance-scene').trigger('animationend');
    expect(view.emitted('enter')).toEqual([['m']]);
    view.unmount();
  });

  it('does not send a delayed visit into a replacement room', async () => {
    vi.useFakeTimers();
    const view = mount(InfiniteWayRunBoard, { props: { room: room([memory]), busy: false } });
    await view.get('.tools button[aria-pressed]').trigger('click');
    await view.get('.reachable button').trigger('click');
    await view.setProps({ room: { ...room([memory]), id: 'another-room' } });
    await vi.advanceTimersByTimeAsync(500);
    expect(view.emitted('enter')).toBeUndefined();
    expect(view.get('.graph').classes()).not.toContain('advancing');
    view.unmount();
  });

  it('falls back to the timer for leaving the room, or skips the wait if animations are disabled', async () => {
    vi.useFakeTimers();
    const view = mount(InfiniteWayRunBoard, { props: { room: room([exit]), busy: false } });
    const toggle = view.get('.tools button[aria-pressed]');
    expect(view.get('.door-point').attributes('style')).toContain('top: 41%');
    await toggle.trigger('click');
    await view.get('.reachable button').trigger('click');
    await vi.advanceTimersByTimeAsync(288);
    expect(view.emitted('exit')).toEqual([['end']]);
    await toggle.trigger('click');
    await view.get('.reachable button').trigger('click');
    expect(view.get('.graph').classes()).not.toContain('advancing');
    expect(view.emitted('exit')).toEqual([['end'], ['end']]);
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
