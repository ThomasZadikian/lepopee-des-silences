import { describe, expect, it } from 'vitest';
import { layoutPalierDiorama, palierOpenDoors, palierRouteHints, PALIER_FURNITURE, PALIER_MERCHANT, PALIER_ORBIT, PALIER_TOME } from './palierDioramaLayout';
import { createHallDioramaCamera, placeHallDioramaCamera, projectHallDioramaPoint } from './hallDioramaLayout';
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

  it('aère les rangées de la traversée complète et garde les choix dans le cadrage d’entrée', () => {
    const rows = [4, 5, 3, 3, 3, 3, 3, 3].map((count, row) => Array.from({ length: count }, (_, lane) =>
      node(`n-${row}-${lane}`, row === 7 && lane === 1 ? 'RoomBoss' : row === 0 && lane === 0 ? 'Rest' : 'Combat',
        row, lane, row ? [`n-${row - 1}-${lane % 3}`] : [])));
    const floor = layoutPalierDiorama(rows.flat());
    const ordinary = rows.map((_, row) => floor.filter(point => point.row === row && !point.tome));
    for (let row = 1; row < ordinary.length; row++)
      expect(ordinary[row - 1]![0]!.z - ordinary[row]![0]!.z).toBeGreaterThan(1.65);
    for (const choices of ordinary)
      expect(choices.at(-1)!.x - choices[0]!.x).toBeGreaterThanOrEqual(12);
    for (const point of ordinary[0]!)
      expect(Math.hypot(point.x - PALIER_MERCHANT.x, point.z - PALIER_MERCHANT.z)).toBeGreaterThan(1.8);
    for (const aspect of [4 / 3, 16 / 9, 21 / 9]) {
      const cam = createHallDioramaCamera(aspect, PALIER_ORBIT);
      placeHallDioramaCamera(cam, PALIER_ORBIT, undefined, 0, true);
      const project = (point: {x: number; z: number}) => projectHallDioramaPoint(cam, point)!;
      for (const point of [...floor, PALIER_MERCHANT]) {
        const { x, y } = project(point);
        expect(x).toBeGreaterThan(16);
        expect(x).toBeLessThan(84);
        expect(y).toBeGreaterThan(14);
        expect(y).toBeLessThan(84);
      }
      const merchant = project(PALIER_MERCHANT);
      const entryRest = project(ordinary[0]![0]!);
      // A shared vertical slice makes the camp look attached to the cart.
      expect(aspect * (entryRest.x - merchant.x)).toBeGreaterThan(6.5);
      expect(project(ordinary[0]![0]!).y - project(ordinary.at(-1)![0]!).y).toBeGreaterThan(aspect < 1.5 ? 18.5 : 23);
    }
  });

  it('amène les trois nouvelles voies à leur destination en dégageant le feu de camp', () => {
    const lanes = [2, 5, 8];
    const rows = Array.from({ length: 5 }, (_, row) => lanes.map(lane =>
      node(`${row}-${lane}`, row === 0 && lane === 2 ? 'Rest' : 'Combat',
        row, lane, row ? [`${row - 1}-${lane}`] : [])));
    const westExit = node('couloirs', 'Exit', 5, 2, ['4-2', '4-5'], 'room.couloirs');
    const eastExit = node('meditation', 'Exit', 5, 8, ['4-8', '4-5'], 'room.meditation');
    const floor = layoutPalierDiorama([...rows.flat(), westExit, eastExit]);
    const byId = Object.fromEntries(floor.map(point => [point.id, point]));
    expect(byId['0-2']!.x).toBeCloseTo(-5.35);
    expect(byId['0-5']!.x).toBe(0);
    expect(byId['0-8']!.x).toBeGreaterThan(5);
    expect(byId['4-2']!.x).toBe(byId.couloirs!.x);
    expect(byId['4-8']!.x).toBe(byId.meditation!.x);
    expect(byId['4-5']).toMatchObject({ x: 0, z: -6.08, parents: ['3-5'] });
    expect(byId['4-5']!.tome).toBeUndefined(); // ordinary combat until the boss is authored
    expect(byId.couloirs!.parents).toEqual(['4-2', '4-5']);
    expect(byId.meditation!.parents).toEqual(['4-8', '4-5']);
    const hints = palierRouteHints([...rows.flat(), westExit, eastExit]);
    expect([...hints.values()]).toEqual(['Gauche · Couloirs', 'Centre · Au pied du Tome · Choix de la sortie', 'Droite · Méditation']);
    const fallback = node('return', 'Exit', 5, 5, ['4-8', '4-5'], 'room.halldentree');
    expect(palierRouteHints([...rows.flat(), westExit, fallback]).get(8)).toBe('Droite · Retour au Hall');
    expect(palierRouteHints(points).size).toBe(0);
  });

  it('garde le mobilier hors des voies et des trésors, même près des portes', () => {
    // Conservatively bound each supplied, rotated plane by its horizontal reach.
    const textureAspect = { library: 362 / 421, desk: 346 / 367, bench: 479 / 367 };
    const routeHalfWidth = 7.6, treasureOffset = .86;
    for (const prop of PALIER_FURNITURE) {
      const halfProjectedWidth = prop.height * textureAspect[prop.art] * Math.abs(Math.cos(prop.yaw)) / 2;
      expect(Math.abs(prop.x) - halfProjectedWidth).toBeGreaterThan(routeHalfWidth + treasureOffset + .5);
    }

  });

  it('garde une concentration de choix lisible à la même rangée sans écraser un nœud', () => {
    const many = Array.from({ length: 6 }, (_, index) => node(`n${index}`, 'Combat', 0, index, []));
    const ordinary = layoutPalierDiorama(many).filter(point => point.id !== 'start');
    expect(new Set(ordinary.map(p => p.x)).size).toBe(6);
    expect(ordinary.every(p => Math.abs(p.x) < 9)).toBe(true);
    expect(ordinary.every(p => p.parents[0] === 'start')).toBe(true);
  });
});
