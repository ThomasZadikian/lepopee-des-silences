import { describe, expect, it } from 'vitest';
import { Vector3 } from 'three';
import { hallFloorLayout } from './hallFloorLayout';
import { createHallDioramaCamera, layoutHallDiorama, projectHallDioramaPoint } from './hallDioramaLayout';

describe('Hall diorama display coordinates', () => {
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
    expect(result[0]?.z).toBeCloseTo(5.96);
    expect(result.at(-1)?.z).toBeCloseTo(-5.24);
    for (const point of result) {
      expect(Math.abs(point.x)).toBeLessThan(5);
      expect(Math.abs(point.z)).toBeLessThan(7);
    }
    expect(result.find(p => p.id === '4-0')!.z).toBeGreaterThan(result.at(-1)!.z);
    expect(floor.at(-1)?.z).toBeCloseTo(-9.14);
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
