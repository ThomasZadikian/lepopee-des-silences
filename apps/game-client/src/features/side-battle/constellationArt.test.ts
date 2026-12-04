import { describe, expect, it, vi } from 'vitest';
import { Mesh } from 'three';
import { makeConstellationArt } from './constellationArt';
import { createHallBattle } from './battle';
import { fighterPosition } from './formation';

describe('géométrie de Constellation', () => {
  it('constructs untextured, distinct silhouettes and a procedural palace, and releases geometry', () => {
    const art = makeConstellationArt();
    const groups = createHallBattle().fighters.map(f => art.figure(f.figure));
    const hall = art.hall();
    expect(hall.children.length).toBeGreaterThan(100);
    expect(groups.every(g => g.children.length >= 10)).toBe(true);
    const meshes = [...groups, hall].flatMap(g => g.children).filter(f => f instanceof Mesh);
    expect(meshes.every(f => !f.material.map)).toBe(true);
    const geometry = vi.spyOn(meshes[0]!.geometry, 'dispose');
    art.dispose();
    expect(geometry).toHaveBeenCalledOnce();
  });
  it('places each ally on the left and the enemy on the other side', () => {
    const { fighters } = createHallBattle();
    const positions = fighters.map(f => fighterPosition(fighters, f).x);
    expect(new Set(positions).size).toBe(fighters.length);
    expect(positions.slice(0, 3).every(x => x < 0)).toBe(true);
    expect(positions.at(-1)).toBeGreaterThan(0);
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
