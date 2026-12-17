import { Group, PerspectiveCamera, Vector3 } from 'three';
import { describe, expect, it, vi } from 'vitest';
import { frameHallInterior } from './hallInterior';
import { HALL_FLOOR_Y, hallFloorLayout, hallFloorLinks, hallTrailTone, projectHallFloor } from './hallFloorLayout';
import { createHallFloorMedallions } from './hallFloorMedallions';

const node = (id: string, row: number, lane: number, parentNodeIds: string[], type = 'Combat') =>
  ({ id, row, lane, parentNodeIds, type });

describe('Médaillons vivants du Hall', () => {
  it.each([[1120, 620], [1440, 760]])('calibrates every opening on the actual room camera at %i × %i', (width, height) => {
    const slots = hallFloorLayout(Array.from({ length: 6 }, (_, index) => node('open-' + index, 0, index, [])));
    const camera = new PerspectiveCamera();
    frameHallInterior(camera, width, height);
    const centers = slots.slice(1).map(slot => {
      const expected = new Vector3(slot.x, HALL_FLOOR_Y, slot.z).project(camera);
      const screen = projectHallFloor(slot, width / height);
      expect(screen.x).toBeCloseTo(50 + expected.x * 50);
      expect(screen.y).toBeCloseTo(50 - expected.y * 50);
      expect(screen.x).toBeGreaterThan(10);
      expect(screen.x).toBeLessThan(90);
      return screen.x * width / 100;
    });
    expect(centers).toHaveLength(6);
    expect(centers.slice(1).every((x, i) => x - centers[i]! > 70)).toBe(true);
  });

  it('lights only the selected approach and server links to its direct continuations', () => {
    const layout = hallFloorLayout([
      node('a', 0, 0, []), node('b', 0, 1, []),
      node('c', 1, 0, ['a', 'b']), node('d', 1, 1, ['a']), node('e', 1, 2, ['b']),
      node('exit', 2, 0, ['c', 'd', 'e'], 'Exit'),
    ]);
    const state = { current: 'start', reachable: ['a', 'b'], hovered: 'a', preview: ['c','d'] };
    const displayed = hallFloorLinks(layout).filter(({from,to}) => hallTrailTone(from.id,to.id,state) === 'highlight')
      .map(({from,to}) => [from.id,to.id]);
    expect(displayed).toEqual([['start','a'],['a','c'],['a','d']]);
    expect(hallTrailTone('b','e',state)).toBe('hidden');
    expect(hallTrailTone('start','b',state)).toBe('reachable');
    expect(hallTrailTone('c','exit',state)).toBe('hidden');
  });

  it('uses the confirmed enemy key only for clickable choices, and caches shared geometry by species', () => {
    const hall = new Group();
    const figure = vi.fn(() => new Group());
    const art = createHallFloorMedallions(hall, hallFloorLayout([
      node('a', 0, 0, []), node('b', 0, 1, []), node('c', 1, 0, ['a']),
    ]), figure);
    try {
      const state = { current: 'start', reachable: ['a','b'], hovered: 'a', preview: ['c'] };
      expect(art.update(state)).toBe(true);
      expect(figure).not.toHaveBeenCalled();
      const withForecasts = {
        ...state, encounters: [
          { nodeId: 'a', enemyKey:'canon.enemy.majordome', rarity:'Rare' },
          { nodeId: 'b', enemyKey:'canon.enemy.majordome', rarity:'Legendary' },
          { nodeId: 'c', enemyKey:'canon.enemy.porteur-plateau', rarity:'Common' },
        ],
      };
      expect(art.update(withForecasts)).toBe(true);
      expect(figure).toHaveBeenCalledExactlyOnceWith('canon.enemy.majordome');
      const name = 'Aperçu canon.enemy.majordome';
      const a = hall.getObjectByName('Nœud a')?.getObjectByName(name);
      const b = hall.getObjectByName('Nœud b')?.getObjectByName(name);
      expect(a).toBeDefined();
      expect(b).toBeDefined();
      expect(a).not.toBe(b);
      expect(hall.getObjectByName('Nœud c')?.getObjectByName('Aperçu canon.enemy.porteur-plateau')).toBeUndefined();
      expect(art.update(withForecasts)).toBe(false);
      art.update({ ...withForecasts, current:'a', reachable:['c'], visited:['start','a'], hovered:null, preview:[] });
      expect(figure).toHaveBeenCalledWith('canon.enemy.porteur-plateau');
      expect(hall.getObjectByName('Nœud a')?.getObjectByName(name)).toBeUndefined();
    } finally { art.dispose(); }
    expect(hall.children).toHaveLength(0);
  });
});
