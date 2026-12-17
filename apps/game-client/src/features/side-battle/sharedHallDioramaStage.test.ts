import { Box3, PerspectiveCamera, Vector3 } from 'three';
import { describe, expect, it, vi } from 'vitest';
import { makeBattleFixture } from './battle.fixture';
import { battleCameraFor, fieldOfView, fighterPosition, projectFormation } from './formation';
import { entrancePose } from './poses';
import { combatRanks } from './ranks';
import { createHallDioramaBattleStage, HALL_BATTLE_ISLAND_SCALE } from './sharedHallStage';

vi.mock('three', async (importOriginal) => {
  const three = await importOriginal<typeof import('three')>();
  return {
    ...three,
    TextureLoader: class {
      load(_url: string, onLoad?: (texture: InstanceType<typeof three.Texture>) => void) {
        const texture = new three.Texture();
        if (onLoad) queueMicrotask(() => onLoad(texture));
        return texture;
      }
    },
  };
});

describe('combat sur le Hall suspendu', () => {
  it('uses the artwork cutaway across the aisle, without furniture covering combatants', async () => {
    const ready = vi.fn();
    const hall = createHallDioramaBattleStage(ready);
    try {
      const camera = new PerspectiveCamera();
      camera.position.set(0, 16, 25);
      camera.lookAt(0, 1.2, 0);
      camera.updateMatrixWorld();
      hall.update(camera, 0, 0);
      expect(hall.group.scale.toArray()).toEqual(Array(3).fill(HALL_BATTLE_ISLAND_SCALE));
      expect(hall.group.getObjectByName('hall-diorama-furniture')?.visible).toBe(false);
      expect(hall.group.getObjectByName('hall-diorama-wall-1')?.visible).toBe(true);
      expect(hall.group.getObjectByName('hall-diorama-wall-3')?.visible).toBe(false);
      expect(hall.group.getObjectByName('hall-diorama-wall-0')?.visible).toBe(false);
      const frontColumns = hall.group.getObjectByName('hall-diorama-island')?.children
        .filter(node => node.name.startsWith('hall-diorama-column-') && node.position.x > 0) ?? [];
      expect(frontColumns).toHaveLength(4);
      expect(frontColumns.every(column => !column.visible)).toBe(true);
      await Promise.resolve();
      expect(ready).toHaveBeenCalledOnce();
    } finally { hall.dispose(); }
  });

  it('keeps seven existing anchors, rank changes and entrance travel on the same floor', () => {
    const hall = createHallDioramaBattleStage();
    try {
      const floor = new Box3().setFromObject(hall.group.getObjectByName('hall-diorama-floor')!);
      expect(floor.max.y).toBeLessThan(.012);
      const { fighters } = makeBattleFixture();
      expect(fighters).toHaveLength(7);
      for (const rank of combatRanks) {
        for (const enlarged of [false, true]) {
          const lineup = fighters.map((fighter, index) => ({
            ...fighter, rank,
            level: enlarged && fighter.side === 'enemy' ? 7 : 1,
            isBoss: enlarged && index === 4,
          }));
          const { height, distanceZ, aim } = battleCameraFor(lineup);
          for (const aspect of [4 / 3, 16 / 9, 21 / 9]) {
            const perspective = new PerspectiveCamera(fieldOfView(aspect, lineup), aspect);
            perspective.position.set(0, height, distanceZ);
            perspective.lookAt(0, aim, 0);
            perspective.updateMatrixWorld();
            const anchors = projectFormation(lineup, aspect);
            for (const fighter of lineup) {
              const { x, z } = fighterPosition(lineup, fighter);
              const entrance = entrancePose(fighter.side, fighter.slot ?? 0, 0, fighter.figure);
              for (const [px, pz] of [[x, z], [x + entrance.x, z + entrance.z]] as const) {
                expect(px).toBeGreaterThan(floor.min.x + .5);
                expect(px).toBeLessThan(floor.max.x - .5);
                expect(pz).toBeGreaterThan(floor.min.z + .5);
                expect(pz).toBeLessThan(floor.max.z - .5);
              }
              const foot = new Vector3(x, .05, z).project(perspective);
              const point = anchors[fighter.id]!;
              expect(point.groundX).toBeCloseTo(50 + 50 * foot.x, 6);
              expect(point.feet).toBeCloseTo(50 - 50 * foot.y, 6);
              expect(point.x - point.width! / 2).toBeGreaterThan(0);
              expect(point.x + point.width! / 2).toBeLessThan(100);
            }
          }
        }
      }
    } finally { hall.dispose(); }
  });
});
