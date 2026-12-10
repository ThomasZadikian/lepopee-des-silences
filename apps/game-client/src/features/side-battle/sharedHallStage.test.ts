import { Box3, Vector3 } from 'three';
import { describe, expect, it } from 'vitest';
import { createHallInterior } from '../infinite-way/hallInterior';
import { fighterPosition } from './formation';
import { combatRanks } from './ranks';
import { createSharedHallStage } from './sharedHallStage';
import { battleFigureFor, battleFigureMetrics } from './battleArtRegistry';
import type { Fighter } from './battle';

describe('le combat occupe le tapis de la même pièce', () => {
  it('uses the same chairs, stairs and portal placements; cutting away does not move them', () => {
    const doors = [{ id: 'ouest', x: 39.5, y: 41 }, { id: 'est', x: 60.5, y: 41 }];
    const map = createHallInterior(doors);
    const battle = createSharedHallStage(doors);
    try {
      for (const name of ['Grande table', 'Guéridon', 'Escalier du fond', 'ouest', 'est'])
        expect(battle.group.getObjectByName(name)?.position.toArray())
          .toEqual(map.group.getObjectByName(name)?.position.toArray());
      expect(battle.group.getObjectByName('Quatre piliers')?.children.filter(column => column.visible)).toHaveLength(2);
      expect(map.group.getObjectByName('Quatre piliers')?.children.filter(column => column.visible)).toHaveLength(4);
    } finally { map.dispose(); battle.dispose(); }
  });

  it('keeps domestic furniture human-sized next to the unscaled Thomas rig', () => {
    const hall = createSharedHallStage([]);
    try {
      const room = hall.group;
      const thomas = battleFigureMetrics(battleFigureFor('character.thomas', 'ally'), 'ally');
      const height = thomas.scale * thomas.head;
      const box = (name: string) => new Box3().setFromObject(room.getObjectByName(name)!);
      const floor = room.position.y;
      const tabletop = (box('Plateau de table').max.y - floor) / height;
      const seat = (box('Assise de fauteuil').max.y - floor) / height;
      expect(tabletop).toBeGreaterThan(.39);
      expect(tabletop).toBeLessThan(.49);
      expect(seat).toBeGreaterThan(.24);
      expect(seat).toBeLessThan(.33);
      expect(box('Pilier').max.y - floor).toBeGreaterThan(height * 5);
      const carpet = box('Tapis bordeaux');
      expect(carpet.max.z - carpet.min.z).toBeLessThan(height * 5);
      expect(carpet.max.y).toBeLessThan(.012); // below the procedural feet/shadows
    } finally { hall.dispose(); }
  });

  it('fits a complete formation and its entrance on the floor, clear of pillars and the salon', () => {
    const hall = createSharedHallStage([{ id: 'destination', x: 50, y: 41 }]);
    try {
      const room = hall.group;
      const path = new Box3().setFromObject(room.getObjectByName('Dalles et tapis du seuil')!);
      const obstacles = ['Quatre piliers', 'Salon de thé', 'Escalier du fond']
        .flatMap(name => room.getObjectByName(name)!.children)
        .map(prop => new Box3().setFromObject(prop).expandByScalar(.24));
      for (const side of ['ally', 'enemy'] as const) {
        for (const rank of combatRanks) {
          for (let slot = 0; slot < (side === 'ally' ? 4 : 3); slot++) {
            const fighter = { id: `${side}-${slot}`, side, rank, slot, figure: battleFigureFor(undefined, side) } as Fighter;
            const { x, z } = fighterPosition([], fighter);
            for (const step of [0, (side === 'ally' ? -1 : 1) * 2.65]) {
              const point = new Vector3(x + step, .15, z);
              expect(point.x).toBeGreaterThan(path.min.x);
              expect(point.x).toBeLessThan(path.max.x);
              expect(point.z).toBeGreaterThan(path.min.z);
              expect(point.z).toBeLessThan(path.max.z);
              expect(obstacles.some(prop => prop.containsPoint(point))).toBe(false);
            }
          }
        }
      }
    } finally { hall.dispose(); }
  });
});
