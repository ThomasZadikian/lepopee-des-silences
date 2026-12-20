import { Mesh, Texture, Vector3 } from 'three';
import { expect, it, vi } from 'vitest';
import { createPaintedIslandRim, framePaintedFlames } from './paintedExplorationModules';

it('plates the two dimensions independently and keeps the ornament facing an orbiting camera', () => {
  const maps = { stone: new Texture(), corner: new Texture(), ornament: new Texture() };
  const rim = createPaintedIslandRim(maps, 24, 20, -.67, .62);
  rim.group.updateMatrixWorld(true);
  for (const [i, face] of rim.group.children.entries()) {
    const trim = face.getObjectByName('painted-rim-ornament') as Mesh;
    const normal = trim.getWorldDirection(new Vector3());
    const position = trim.getWorldPosition(new Vector3());
    expect(trim.material).toMatchObject({ map: maps.ornament });
    expect(normal.dot(position)).toBeCloseTo((i % 2 === 0 ? 10 : 12) + .012);
    const stones = face.children.filter(child => child.name === 'painted-rim-stone');
    const width = stones.reduce((sum, mesh) => sum + mesh.scale.x - .002, 0);
    expect(width).toBeCloseTo(i % 2 === 0 ? 24 : 20);
  }
  const mesh = rim.group.getObjectByName('painted-rim-stone') as Mesh;
  const dispose = vi.spyOn(mesh.geometry, 'dispose');
  rim.dispose();
  expect(dispose).toHaveBeenCalledOnce();
});

it('advances the shared flames through four poses without changing atlas zoom', () => {
  const map = new Texture();
  for (const [time, offset] of [[0, 0], [.2, .25], [.35, .50], [.5, .75], [.6, 0]] as const) {
    framePaintedFlames(map, time);
    expect(map.repeat.x).toBe(.25);
    expect(map.offset.x).toBe(offset);
  }
});
