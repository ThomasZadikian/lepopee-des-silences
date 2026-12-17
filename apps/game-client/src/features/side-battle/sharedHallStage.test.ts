import { Box3, Vector3 } from 'three';
import { describe, expect, it } from 'vitest';
import { createHallInterior } from '../infinite-way/hallInterior';
import { fighterPosition } from './formation';
import { combatRanks } from './ranks';
import { createSharedHallStage } from './sharedHallStage';
import { battleFigureFor } from './battleArtRegistry';
import type { Fighter } from './battle';

describe('le combat occupe la galerie de la même pièce', () => {
  it('uses the same chairs, stairs and portal placements; cutting away does not move them', () => {
    const doors = [{ id: 'ouest', x: 39.5, y: 41 }, { id: 'est', x: 60.5, y: 41 }];
    const map = createHallInterior(doors);
    const battle = createSharedHallStage(doors);
    try {
      expect(battle.group.scale.toArray()).toEqual([1, 1, 1]);
      expect(battle.group.position.y).toBe(0);
      expect(battle.group.getObjectByName('Plafond de la Galerie')?.visible).toBe(false);
      expect(map.group.getObjectByName('Plafond de la Galerie')?.visible).toBe(true);
      for (const name of ['Grande table', 'Guéridon', 'Escalier du fond', 'ouest', 'est'])
        expect(battle.group.getObjectByName(name)?.position.toArray())
          .toEqual(map.group.getObjectByName(name)?.position.toArray());
      expect(battle.group.getObjectByName('Quatre piliers')?.children.filter(column => column.visible)).toHaveLength(2);
      expect(map.group.getObjectByName('Quatre piliers')?.children.filter(column => column.visible)).toHaveLength(4);
    } finally { map.dispose(); battle.dispose(); }
  });

  it('fits a complete formation and its entrance on the floor, clear of pillars and the salon', () => {
    const hall = createSharedHallStage([{ id: 'destination', x: 50, y: 41 }]);
    try {
      const room = hall.group;
      const path = new Box3().setFromObject(room.getObjectByName('Dalles et tapis du seuil')!);
      const obstacles = ['Quatre piliers', 'Salon de thé', 'Escalier du fond']
        .flatMap(name => room.getObjectByName(name)!.children)
        .map(prop => new Box3().setFromObject(prop).expandByScalar(.24));
      const formation = (rank: Fighter['rank'], enlarged: boolean) => (['ally', 'enemy'] as const).flatMap(side =>
        Array.from({ length: side === 'ally' ? 4 : 3 }, (_, slot) => ({
          id: `${side}-${slot}`, side, rank, slot, hp: 100, maxHp: 100, level: side === 'enemy' && enlarged ? 7 : 1,
          isBoss: side === 'enemy' && enlarged && slot === 0,
          figure: battleFigureFor(side === 'enemy' && enlarged && slot === 0 ? 'canon.enemy.majordome' : undefined, side),
        }) as Fighter));
      for (const rank of combatRanks) {
        for (const enlarged of [false, true]) {
          const fighters = formation(rank, enlarged);
          for (const fighter of fighters) {
            const { x, z } = fighterPosition(fighters, fighter);
            for (const step of [0, (fighter.side === 'ally' ? -1 : 1) * 2.65]) {
              const point = new Vector3(x + step, .15, z);
              expect(point.x).toBeGreaterThan(path.min.x);
              expect(point.x).toBeLessThan(path.max.x);
              expect(point.z).toBeGreaterThan(path.min.z);
              expect(point.z).toBeLessThan(path.max.z);
              expect(obstacles.some(prop => prop.containsPoint(point)), `${fighter.id} ${rank} at ${point.toArray()}`).toBe(false);
            }
          }
        }
      }
    } finally { hall.dispose(); }
  });
});
