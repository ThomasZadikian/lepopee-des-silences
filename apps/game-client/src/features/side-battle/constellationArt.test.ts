import { describe, expect, it, vi } from 'vitest';
import { Mesh } from 'three';
import { makeConstellationArt } from './constellationArt';
import { createHallBattle } from './battle';
import { fighterPosition } from './scene';

describe('géométrie de Constellation', () => {
  it('constructs untextured, distinct silhouettes and a procedural palace, and releases geometry', () => {
    const art = makeConstellationArt();
    const groups = createHallBattle().fighters.map(f => art.figure(f.figure));
    const hall = art.hall();
    expect(hall.children.length).toBeGreaterThan(100);
    expect(new Set(groups.map(g => g.children.length)).size).toBe(4);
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
