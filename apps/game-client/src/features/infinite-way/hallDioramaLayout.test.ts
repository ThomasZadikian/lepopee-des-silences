import { describe, expect, it } from 'vitest';
import { Vector3 } from 'three';
import palier from '../../assets/palier/implantation.json';
import { hallFloorLayout, projectHallFloor } from './hallFloorLayout';
import { EXPLORATION_ROOM_FOOTPRINT, HALL_DIORAMA_ENTRY, HALL_DIORAMA_EXIT, createHallDioramaCamera, HALL_DIORAMA_EXIT_REST, HALL_DIORAMA_MERCHANT, hallOrbitPresets, layoutHallDiorama, nocturneHallWideOrbit, placeHallDioramaCamera, projectHallDioramaPoint } from './hallDioramaLayout';

it('keeps Hall side exit anchors independent from which alternatives are generated', () => {
  const door = (lane: number) => ({ id: 'exit-' + lane, lane, row: 3, type: 'Exit', parentNodeIds: ['end'] });
  const canvas = (slots: number[]) => layoutHallDiorama(hallFloorLayout(slots.map(door)));
  const all = canvas([9, 7, 5, 1]);
  const x = (lane: number, floor = all) => floor.find(point => point.id === 'exit-' + lane)?.x;
  expect(x(1)).toBeLessThan(x(5)!);
  expect(x(5)).toBe(0);
  expect(x(5)).toBeLessThan(x(7)!);
  expect(x(7)).toBeLessThan(x(9)!);
  expect(x(7, canvas([5, 7]))).toBe(x(7));
  expect(x(5, canvas([5, 1]))).toBe(0);
});

describe('Hall diorama display coordinates', () => {
  it('moves only the entry seal three marble tiles toward the threshold', () => {
    const floor = hallFloorLayout([
      { id: 'step', row: 0, lane: 3, type: 'Combat', parentNodeIds: [] },
      { id: 'exit', row: 1, lane: 5, type: 'Exit', parentNodeIds: ['step'] },
    ]);
    const result = layoutHallDiorama(floor);
    const start = result.find(point => point.id === 'start')!;
    expect(start.z).toBeCloseTo(8.81);
    expect(result.find(point => point.id === 'step')!.z).toBeCloseTo(4.26 * 20 / 14);
    expect(result.at(-1)?.z).toBeCloseTo(HALL_DIORAMA_EXIT);
    expect(projectHallFloor(floor[0]!, 1.5).y).toBeLessThan(96);
    expect(floor[0]!.z).toBeGreaterThan(4.85);
    expect(start.z + .95).toBeLessThan(EXPLORATION_ROOM_FOOTPRINT.depth / 2 - .22);
  });

  it('keeps all lane positions on the island without changing nodes or connections', () => {
    const floor = hallFloorLayout([
      ...Array.from({ length: 5 }, (_, row) => [-1, 0, 1].map((lane, slot) => ({
        id: `${row}-${slot}`, row, lane, type: row === 2 && slot === 1 ? 'Rest' : 'Combat',
        parentNodeIds: row ? [`${row-1}-${slot}`] : [],
      }))).flat(),
      { id: 'exit', row: 5, lane: 0, type: 'Exit', parentNodeIds: ['4-0', '4-1', '4-2'] },
    ]);
    const result = layoutHallDiorama(floor);
    expect(result.map(({ id, row, parents, exit, rest }) => ({ id, row, parents, exit, rest })))
      .toEqual(floor.map(({ id, row, parents, exit, rest }) => ({ id, row, parents, exit, rest })));
    expect([EXPLORATION_ROOM_FOOTPRINT.width, EXPLORATION_ROOM_FOOTPRINT.depth]).toEqual(palier.diorama.solXZ);
    expect(result[0]?.z).toBeCloseTo(HALL_DIORAMA_ENTRY);
    expect(result.at(-1)?.z).toBeCloseTo(HALL_DIORAMA_EXIT);
    for (const point of result) {
      expect(Math.abs(point.x)).toBeLessThan(EXPLORATION_ROOM_FOOTPRINT.width/2 - 1.5);
      expect(Math.abs(point.z)).toBeLessThan(EXPLORATION_ROOM_FOOTPRINT.depth/2);
    }
    expect(result.find(p => p.id === '4-0')!.z).toBeGreaterThan(result.at(-1)!.z);
    expect(floor.at(-1)?.z).toBeCloseTo(-9.14);
  });
  it('separates the six opening nodes and spreads every row without crowding the door or merchant', () => {
    const counts = [6, 5, 3, 4, 4];
    const floor = hallFloorLayout([
      ...counts.flatMap((count, row) => Array.from({ length: count }, (_, lane) => ({
        id: `${row}-${lane}`, row, lane, type: 'Combat', parentNodeIds: row ? [`${row-1}-0`] : [],
      }))),
      { id: 'exit', row: counts.length, lane: 0, type: 'Exit', parentNodeIds: ['4-0'] },
    ]);
    const result = layoutHallDiorama(floor);
    const opening = result.filter(p => p.row === 0);
    for (const [i, point] of opening.entries()) {
      if (i) expect(point.x - opening[i - 1]!.x).toBeGreaterThan(2.15);
      expect(Math.hypot(point.x - HALL_DIORAMA_MERCHANT.x, point.z - HALL_DIORAMA_MERCHANT.z)).toBeGreaterThan(1.95);
    }
    for (let row = 1; row < counts.length; row++) {
      const current = result.find(point => point.row === row)!;
      const previous = result.find(point => point.row === row - 1)!;
      expect(previous.z - current.z).toBeGreaterThan(2);
    }
    expect(result.find(p => p.row === 4)!.z - result.at(-1)!.z).toBeGreaterThan(1);
    const camera = createHallDioramaCamera(1.45, nocturneHallWideOrbit);
    const x = (point: typeof opening[number]) => projectHallDioramaPoint(camera, point)!.x;
    expect(x(opening.at(-1)!) - x(opening[0]!)).toBeGreaterThan(40);
  });
  it.each([1, 2, 3])('spaces the eight stages and the eight-way fork at row %s', fork => {
    const lanes = [0, 2, 3, 4, 6, 7, 8, 10];
    const nodes = Array.from({ length: 8 }, (_, row) =>
      (row === fork ? lanes : row >= 5 ? [3, 6] : [1, 3, 7, 9]).map((lane, i) => ({
        id: `${row}-${lane}`, row, lane, type: row === fork && i === 3 ? 'Rest' : 'Combat',
        parentNodeIds: row === 0 ? [] : ['previous-' + lane],
      }))).flat().concat({ id: 'exit', row: 8, lane: 5, type: 'Exit', parentNodeIds: ['7-3', '7-6'] });
    const flat = hallFloorLayout(nodes);
    const world = layoutHallDiorama(flat);
    for (const [points, dx, dz] of [[flat, 1.13, 1.41], [world, 2.30, 1.78]] as const) {
      const row = points.filter(p => p.row === fork);
      expect(row).toHaveLength(8);
      for (let i = 1; i < row.length; i++) expect(row[i]!.x - row[i - 1]!.x).toBeGreaterThanOrEqual(dx);
      for (let i = 1; i < 8; i++) {
        const previous = points.find(p => p.row === i - 1)!;
        const current = points.find(p => p.row === i)!;
        expect(previous.z - current.z).toBeGreaterThanOrEqual(dz);
      }
    }
    expect(world.map(({ id, parents, rest }) => ({ id, parents, rest })))
      .toEqual(flat.map(({ id, parents, rest }) => ({ id, parents, rest })));
    expect(world.at(-1)?.z).toBeCloseTo(HALL_DIORAMA_EXIT);
  });

  it('frames the enlarged map more prominently in Nocturne on desktop', () => {
    const aspect = 1.45;
    const { width, depth } = EXPLORATION_ROOM_FOOTPRINT;
    const floor = [[-width/2, -depth/2], [width/2, -depth/2], [width/2, depth/2], [-width/2, depth/2]];
    const area = (camera: ReturnType<typeof createHallDioramaCamera>) => {
      const corners = floor.map(([x, z]) => projectHallDioramaPoint(camera, { x: x!, z: z! })!);
      return Math.abs(corners.reduce((sum, point, index) => {
        const next = corners[(index + 1) % corners.length]!;
        return sum + point.x * next.y - point.y * next.x;
      }, 0)) / 2;
    };
    const previous = createHallDioramaCamera(aspect, hallOrbitPresets.wide);
    const nocturne = createHallDioramaCamera(aspect, nocturneHallWideOrbit);
    expect(nocturne.position.length()).toBeLessThan(previous.position.length() * .86);
    expect(area(nocturne) / area(previous)).toBeGreaterThan(1.3);
    expect(nocturneHallWideOrbit).toMatchObject({yaw:.15,pitch:.455,zoom:1.51});
  });
  it('keeps Nocturne routes and optional stops within the opening frame, including portrait', () => {
    for (const aspect of [.62, .83, 1, 1.23, 1.45, 1.8]) {
      const camera = createHallDioramaCamera(aspect, nocturneHallWideOrbit);
      for (const point of [HALL_DIORAMA_MERCHANT, HALL_DIORAMA_EXIT_REST, { x: 0, z: HALL_DIORAMA_ENTRY }, { x: 0, z: HALL_DIORAMA_EXIT },
        { x: -5.418*EXPLORATION_ROOM_FOOTPRINT.width/14, z: 3.84*EXPLORATION_ROOM_FOOTPRINT.depth/14 }, { x: 5.418*EXPLORATION_ROOM_FOOTPRINT.width/14, z: 3.84*EXPLORATION_ROOM_FOOTPRINT.depth/14 }]) {
        const projection = projectHallDioramaPoint(camera, point)!;
        expect(projection.x, `format ${aspect}: ${JSON.stringify(point)}`).toBeGreaterThan(7);
        expect(projection.x).toBeLessThan(93);
        expect(projection.y).toBeGreaterThan(9);
        expect(projection.y).toBeLessThan(91);
      }
    }
  });
  it('keeps the panoramic entrance, walls and foundation clear of the HUD in wide view', () => {
    for (const aspect of [4 / 3, 1.6, 1366 / 768, 1913 / 901, 21 / 9]) {
      const cam = createHallDioramaCamera(aspect, nocturneHallWideOrbit);
      placeHallDioramaCamera(cam, nocturneHallWideOrbit, undefined, 0, true);
      for (const x of [-12, 12]) for (const z of [-10, 10]) {
        const base = projectHallDioramaPoint(cam, { x, z }, -1.3)!;
        expect(base.y).toBeLessThan(90);
        expect(base.x).toBeGreaterThan(14);
        expect(base.x).toBeLessThan(85);
        if (x === 12 && z === 10) continue; // the open side has no column
        const wall = projectHallDioramaPoint(cam, { x, z }, 7.08)!;
        expect(wall.x).toBeGreaterThan(14);
        expect(wall.y).toBeGreaterThan(10);
      }
    }
  });
  it('projects from the active perspective, including a complete orbit and alternate aspect', () => {
    const point = { x: 2, z: 1 };
    for (const aspect of [1536 / 864, 1440 / 900]) {
      const camera = createHallDioramaCamera(aspect, { yaw: 0, pitch: .46, zoom: 1 });
      const front = projectHallDioramaPoint(camera, point);
      expect(front?.x).toBeGreaterThan(50);
      expect(projectHallDioramaPoint(createHallDioramaCamera(aspect, { yaw: Math.PI, pitch: .46, zoom: 1 }), point)?.x).toBeLessThan(50);
      const full = projectHallDioramaPoint(createHallDioramaCamera(aspect, { yaw: Math.PI * 2, pitch: .46, zoom: 1 }), point);
      expect(full?.x).toBeCloseTo(front!.x);
      expect(full?.y).toBeCloseTo(front!.y);
      const behind = camera.position.clone().add(camera.getWorldDirection(new Vector3()).negate().multiplyScalar(15));
      expect(projectHallDioramaPoint(camera, behind, behind.y)).toBeUndefined();
    }
  });
});
