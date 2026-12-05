import { describe, expect, it, vi } from 'vitest';
import { BoxGeometry, InstancedMesh, Mesh, Vector3 } from 'three';
import { makeConstellationArt } from './constellationArt';
import { makeBattleFixture } from './battle.fixture';
import { fighterPosition } from './formation';

describe('géométrie de Constellation', () => {
  it('constructs untextured, distinct silhouettes and a procedural palace, and releases geometry', () => {
    const art = makeConstellationArt();
    const groups = makeBattleFixture().fighters.map(f => art.figure(f.figure));
    const hall = art.hall();
    expect(hall.children.length).toBeGreaterThan(100);
    const meshes: Mesh[] = [];
    for (const group of [...groups, hall]) group.traverse(part => {
      if (part instanceof Mesh) meshes.push(part);
    });
    const floor = hall.children.filter(f => f instanceof InstancedMesh);
    expect(floor).toHaveLength(4);
    expect(floor.reduce((count, batch) => count + batch.count, 0)).toBe(31 * 23);
    const floorDisposal = vi.spyOn(floor[0]!, 'dispose');
    expect(meshes.every(f => !f.material.map)).toBe(true);
    const geometry = vi.spyOn(meshes[0]!.geometry, 'dispose');
    art.dispose();
    expect(geometry).toHaveBeenCalledOnce();
    expect(floorDisposal).toHaveBeenCalledOnce();
  });
  it('leaves the arena floor clear of raised decorative pieces', () => {
    const art = makeConstellationArt();
    const hall = art.hall();
    const floorDetail = hall.children.filter(part => part instanceof Mesh && !(part instanceof InstancedMesh) && part.geometry instanceof BoxGeometry
      && Math.abs(part.position.x) < 4 && Math.abs(part.position.z) < 3 && part.position.y >= 0);
    expect(floorDetail).toEqual([]);
    art.dispose();
  });
  it('places each ally on the left and the enemy on the other side', () => {
    const { fighters } = makeBattleFixture();
    const positions = fighters.map(f => fighterPosition(fighters, f).x);
    expect(positions.slice(0, 4).every(x => x < 0)).toBe(true);
    expect(positions.slice(4).every(x => x > 0)).toBe(true);
  });
});

it('preserves the recognisable contours without attachment to materials or lighting', () => {
  const art = makeConstellationArt();
  const pilgrim = art.figure('porteur');
  const watcher = art.figure('veilleur-tapis');
  expect(pilgrim.getObjectByName('capuche pointue')).toBeDefined();
  expect(pilgrim.getObjectByName('montants de la lanterne')).toBeDefined();
  expect(watcher.getObjectByName('capeline tombante')).toBeDefined();
  expect(watcher.getObjectByName('bras avant articulé')).toBeDefined();
  for (const [group, outlineName, minWidth] of [
    [pilgrim, 'manteau au vent', 1.5], [watcher, 'capeline tombante', 2.8],
  ] as const) {
    const mesh = group.getObjectByName(outlineName) as Mesh;
    mesh.geometry.computeBoundingBox();
    const box = mesh.geometry.boundingBox!;
    expect(box.max.x - box.min.x).toBeGreaterThan(minWidth);
    expect(box.max.z).toBeGreaterThan(.30);
  }
  art.dispose();
});

it('pivots the lantern, boots, shield, book and the Veilleur’s leading arm independently', () => {
  const art = makeConstellationArt();
  for (const id of ['porteur', 'mane', 'elise', 'wayfinder', 'veilleur-tapis', 'clay', 'mask']) {
    const figure = art.figure(id);
    const arm = figure.getObjectByName('pose-gesture')!;
    const prop = arm.children[0]!;
    const at = prop.getWorldPosition(new Vector3());
    arm.rotation.z = .4;
    expect(at.distanceTo(prop.getWorldPosition(new Vector3()))).toBeGreaterThan(.1);
    expect(figure.getObjectByName('pose-cloth')).toBeDefined();
    if (id !== 'veilleur-tapis' && id !== 'mask') {
      expect(figure.getObjectByName('pose-front')?.children.length).toBeGreaterThan(0);
      expect(figure.getObjectByName('pose-rear')?.children.length).toBeGreaterThan(0);
    }
  }
  art.dispose();
});
