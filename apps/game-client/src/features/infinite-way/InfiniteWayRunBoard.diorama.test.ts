// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, expect, it, vi } from 'vitest';
import type { NodeDto, RoomDto } from '../runs/types/runTypes';
import InfiniteWayRunBoard from './InfiniteWayRunBoard.vue';

let present: (() => void) | undefined;
let lose: () => void;
vi.mock('./hallDioramaBoard', () => ({
  createHallDioramaBoard: (_host: HTMLElement, _surface: HTMLElement, _id: string, _floor: unknown,
    _projection: unknown, onContextLoss: () => void, _nocturne?: boolean, _art?: unknown, onPresented?: () => void) => {
    present = onPresented;
    lose = onContextLoss;
    return { update: vi.fn(), dispose: vi.fn() };
  },
}));
afterEach(() => vi.unstubAllGlobals());

function mountHall() {
  vi.stubGlobal('matchMedia', vi.fn(() => ({ matches: true, addEventListener: vi.fn(), removeEventListener: vi.fn() })));
  const node: NodeDto = { id:'first',type:'Combat',row:0,lane:0,riskLevel:0,rewardProfile:'standard',
    parentNodeIds:[],state:'Available',isBoss:false,isInitial:true,hasChosenEventOption:false };
  const room: RoomDto = { id:'hall',catalogName:'Hall du Palais',catalogRoomKey:'room.halldentree',depth:0,theme:'seuil',
    roomType:'Threshold',state:'Active',currentNodeDepth:0,maxNodeDepth:1,totalNodeCount:1,
    bossPreview:null,nodes:[node],availableNodes:[node],groundItems:[] };
  return mount(InfiniteWayRunBoard,{props:{nocturne:true,room,busy:false}});
}

it('never mounts the old map while the diorama prepares its first frame, and falls back on actual failure', async () => {
  const board = mountHall();
  try {
    await flushPromises();
    expect(board.get('.graph').attributes('data-renderer')).toBe('loading');
    expect(board.find('.depth-fallback').exists()).toBe(false);
    expect(board.emitted('mapPresented')).toBeUndefined();
    expect(board.get('[data-route-option="first"]').attributes('disabled')).toBeDefined();
    present!(); await board.vm.$nextTick();
    expect(board.get('.graph').attributes('data-renderer')).toBe('diorama');
    expect(board.get('[data-route-option="first"]').attributes('disabled')).toBeUndefined();
    await vi.waitFor(() => expect(board.emitted('mapPresented')).toEqual([['hall']]));
    const toggle = board.get('.hud-toggle');
    await toggle.trigger('click');
    expect(board.classes()).toContain('map-only');
    window.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    await board.vm.$nextTick();
    expect(board.classes()).not.toContain('map-only');
    await toggle.trigger('click');
    lose(); await board.vm.$nextTick();
    expect(board.classes()).not.toContain('map-only');
    expect(board.find('.hud-toggle').exists()).toBe(false);
    expect(board.get('.graph').attributes('data-renderer')).toBe('flat');
    expect(board.find('.depth-fallback').exists()).toBe(true);
    present!(); await board.vm.$nextTick();
    expect(board.get('.graph').attributes('data-renderer')).toBe('flat');
  } finally { board.unmount(); }
});

it('keeps waiting for a slow first frame, then retires a stalled load only once', async () => {
  vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout'] });
  const board = mountHall();
  try {
    await flushPromises();
    await vi.advanceTimersByTimeAsync(9_000);
    expect(board.get('.graph').attributes('data-renderer')).toBe('loading');
    expect(board.emitted('mapPresented')).toBeUndefined();
    await vi.advanceTimersByTimeAsync(16_000);
    expect(board.get('.graph').attributes('data-renderer')).toBe('flat');
    present!(); // A retired loading generation cannot replace the map mid-exploration.
    await board.vm.$nextTick();
    expect(board.get('.graph').attributes('data-renderer')).toBe('flat');
    vi.useRealTimers();
    await vi.waitFor(() => expect(board.emitted('mapPresented')).toEqual([['hall']]));
  } finally {
    board.unmount();
    vi.useRealTimers();
  }
});
