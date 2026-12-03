// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { afterEach, expect, it, vi } from 'vitest';
import TacticalGridMap from '../TacticalGridMap.vue';
import { useHospitalScenery } from './useHospitalScenery';
import * as terrain from '../composables/useTerrainDrawPlan';
import type { RoomDto } from '../../runs/types/runTypes';
import type { SpriteKey } from '../composables/useTerrainSprites';

vi.mock('./useHospitalScenery', () => ({ useHospitalScenery: vi.fn() }));

afterEach(() => {
  vi.restoreAllMocks();
  vi.unstubAllGlobals();
});

it('uses the hospital layout without ambient props, and stable ambient props outside the hospital', async () => {
  const plan = vi.spyOn(terrain, 'buildDrawPlan');
  const sprite = document.createElement('canvas');
  const getHospitalSprite = vi.fn<(_key: SpriteKey) => HTMLCanvasElement | null>(() => sprite);
  let repaint: (() => void) | undefined;
  vi.mocked(useHospitalScenery).mockImplementation((_theme, render) => {
    repaint = render;
    return getHospitalSprite;
  });
  let frame: FrameRequestCallback | undefined;
  vi.stubGlobal('requestAnimationFrame', (cb: FrameRequestCallback) => { frame = cb; return 1; });
  vi.stubGlobal('cancelAnimationFrame', vi.fn());

  const drawImage = vi.fn();
  const context = new Proxy<Record<string, unknown>>({
    drawImage, createLinearGradient: () => ({ addColorStop() {} }),
    createRadialGradient: () => ({ addColorStop() {} }),
  }, {
    get(target, prop) { return target[String(prop)] ?? (() => {}); },
  });
  vi.spyOn(HTMLCanvasElement.prototype, 'getContext')
    .mockReturnValue(context as unknown as CanvasRenderingContext2D);
  vi.stubGlobal('Path2D', class {
    constructor() { return new Proxy({}, { get: () => () => {} }); }
  });

  const room = {
    id: 'hospital-fixture', state: 'Active', roomType: 'Threshold', theme: 'Silence',
    catalogRoomKey: 'room.hopital', catalogName: 'Hôpital', currentNodeDepth: 0,
    nodes: [{ id: 'node-1', type: 'Combat', row: 1, lane: 0, parentNodeIds: [], state: 'Available' }],
    availableNodes: [], grid: {
      width: 3, height: 3, partyX: 0, partyY: 0, elevation: Array<number>(9).fill(0),
      revealedCells: [[0, 0], [1, 0], [0, 1]], floorCells: [], doorCells: [], obstacleCells: [],
      decorPlacements: [{ x: 1, y: 0, key: 'cot' }], hintCells: [], canSearch: false,
    },
  } as unknown as RoomDto;
  const wrapper = mount(TacticalGridMap, { props: { room } });
  expect(frame).toBeTypeOf('function');
  frame!(0);
  expect(getHospitalSprite).toHaveBeenCalledWith(expect.objectContaining({ kind: 'floor', theme: 'room.hopital' }));
  expect(getHospitalSprite).toHaveBeenCalledWith({ kind: 'prop', theme: 'room.hopital', prop: 'cot' });
  expect(plan.mock.lastCall?.[0].ambientDecor).toEqual([]);
  expect(getHospitalSprite).toHaveBeenCalledWith(expect.objectContaining({ kind: 'actor', figureId: 'porteur', theme: 'room.hopital' }));
  expect(getHospitalSprite.mock.calls.filter(([key]) => key.kind === 'floor')).toHaveLength(8);
  expect(drawImage).toHaveBeenCalledWith(sprite, expect.any(Number), expect.any(Number),
    expect.any(Number), expect.any(Number));
  // The same assembled room is still painted if the pilot returns no replacement.
  getHospitalSprite.mockReturnValue(null);
  drawImage.mockClear();
  repaint!();
  expect(drawImage).toHaveBeenCalled();
  expect(drawImage).not.toHaveBeenCalledWith(sprite, expect.any(Number), expect.any(Number),
    expect.any(Number), expect.any(Number));
  const otherRoom = { ...room, id: 'memory-fixture', catalogRoomKey: undefined, theme: 'Memory', roomType: 'Memory' as const };
  await wrapper.setProps({ room: otherRoom });
  repaint!();
  const stableDecor = plan.mock.lastCall?.[0].ambientDecor;
  expect(stableDecor?.length).toBeGreaterThan(0);
  await wrapper.setProps({ room: { ...otherRoom, grid: { ...otherRoom.grid!, partyX: 2, partyY: 2 } } });
  repaint!();
  expect(plan.mock.lastCall?.[0].ambientDecor).toEqual(stableDecor);
  await wrapper.setProps({ room: { ...otherRoom, layoutTemplateKey: 'developer.map-playtest' } });
  repaint!();
  expect(plan.mock.lastCall?.[0].ambientDecor).toEqual([]);
  expect(plan.mock.lastCall?.[0].decorPlacements?.get('1,0')).toBe('cot');
  wrapper.unmount();
});
