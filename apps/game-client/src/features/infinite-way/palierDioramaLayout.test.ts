import { describe, expect, it } from 'vitest';
import { layoutPalierDiorama, palierOpenDoors, PALIER_TOME } from './palierDioramaLayout';
import type { NodeDto } from '../runs/types/runTypes';

function node(id: string, type: string, row: number, lane: number, parentNodeIds: string[], exitDestinationRoomKey?: string) {
  return { id, type, row, lane, parentNodeIds, exitDestinationRoomKey } satisfies Pick<NodeDto, 'id' | 'type' | 'row' | 'lane' | 'parentNodeIds' | 'exitDestinationRoomKey'>;
}
const east = node('meditation', 'Exit', 3, 0, ['book'], 'room.meditation');
const west = node('corridors', 'Exit', 3, 1, ['book'], 'room.couloirs');
const boss = node('book', 'RoomBoss', 2, 0, ['rest-a', 'rest-b']);
const points = [
  node('rest-b', 'Rest', 0, 1, ['start']),
  node('rest-a', 'Rest', 0, 0, ['start']),
  boss, east, west,
];

describe('placement du Palier', () => {
  it('conserve le graphe généré, l’escalier puis les voies jusqu’au Tome', () => {
    const floor = layoutPalierDiorama(points);
    const byId = Object.fromEntries(floor.map(point => [point.id, point]));
    expect(byId.start!.z).toBeGreaterThan(byId['rest-a']!.z);
    expect(byId['rest-a']!.rest).toBe(true);
    expect(byId['rest-a']!.x).toBeLessThan(0);
    expect(byId['rest-b']!.x).toBeGreaterThan(0);
    expect(byId.book).toMatchObject({ x: 0, parents: ['rest-a', 'rest-b'] });
    expect(byId.book!.z).toBeGreaterThan(PALIER_TOME.z);
    expect(byId.corridors).toMatchObject({ exit: true, x: -7.6, parents: ['book'] });
    expect(byId.meditation).toMatchObject({ exit: true, x: 7.6, parents: ['book'] });
  });

  it('utilise les clés Catalogue plutôt que les positions et ouvre les portes indépendamment', () => {
    const floor = layoutPalierDiorama(points);
    expect(palierOpenDoors(floor, ['book'])).toEqual([0, 0]);
    expect(palierOpenDoors(floor, ['meditation'])).toEqual([0, 1]);
    expect(palierOpenDoors(floor, ['corridors'])).toEqual([1, 0]);
    expect(palierOpenDoors(floor, ['corridors', 'meditation'])).toEqual([1, 1]);
  });

  it('laisse les deux portes fermées pour le repli réel vers le Hall', () => {
    const fallback = node('return', 'Exit', 3, 0, ['book'], 'room.halldentree');
    const floor = layoutPalierDiorama([...points, fallback]);
    expect(floor.find(point => point.id === 'return')).toMatchObject({ z: 8.88, exit: true });
    expect(palierOpenDoors(floor, ['return'])).toEqual([0, 0]);
  });

  it('garde une concentration de choix lisible à la même rangée sans écraser un nœud', () => {
    const many = Array.from({ length: 6 }, (_, index) => node(`n${index}`, 'Combat', 0, index, []));
    const ordinary = layoutPalierDiorama(many).filter(point => point.id !== 'start');
    expect(new Set(ordinary.map(p => p.x)).size).toBe(6);
    expect(ordinary.every(p => Math.abs(p.x) < 9)).toBe(true);
    expect(ordinary.every(p => p.parents[0] === 'start')).toBe(true);
  });
});
