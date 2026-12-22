import { describe, expect, it } from 'vitest';
import { Vector3 } from 'three';
import { EXPLORATION_ROOM_FOOTPRINT, HALL_DIORAMA_ENTRY, HALL_DIORAMA_EXIT, createHallDioramaCamera, HALL_DIORAMA_EXIT_REST, HALL_DIORAMA_MERCHANT, hallOrbitPresets, nocturneHallWideOrbit, placeHallDioramaCamera, projectHallDioramaPoint } from './hallDioramaLayout';
import { PALIER_ORBIT, PALIER_TOME } from './palierDioramaLayout';

describe('Suivi sur les sols agrandis', () => {
  it('keeps the Tome below the room title and the party above the controls', () => {
    const orbit = {...PALIER_ORBIT, mode:'follow' as const, pitch:.59, zoom:1.08};
    const camera = createHallDioramaCamera(1.6, orbit);
    const scale = 4/3;
    const player = {x: 1/6, z: -47/6};
    placeHallDioramaCamera(camera, orbit, {...player, z: player.z + .42}, 1, false, scale);
    const book = projectHallDioramaPoint(camera, {x:0, z: PALIER_TOME.z * scale}, PALIER_TOME.y * scale + PALIER_TOME.width * 1.29)!;
    expect(book.y).toBeGreaterThan(13);
    expect(projectHallDioramaPoint(camera, player)!.y).toBeLessThan(80);
  });

  it('keeps the merchant and the cart in view from the entrance', () => {
    const orbit = {...nocturneHallWideOrbit, mode:'follow' as const, pitch:.59, zoom:1.22};
    const camera = createHallDioramaCamera(1.6, orbit);
    placeHallDioramaCamera(camera, orbit, {x:.1875, z:13.3125}, 1, false, 1.5);
    const cart = projectHallDioramaPoint(camera, {x:-8.2825, z:11.1875}, 1)!;
    expect(cart.x).toBeGreaterThan(3);
    expect(cart.x).toBeLessThan(30);
  });
});

describe('Caméra du Hall', () => {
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
