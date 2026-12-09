import { PerspectiveCamera, Vector3 } from 'three';
import { describe, expect, it } from 'vitest';
import { profileDesigns } from '../side-battle/figureProfiles';
import { battleFigureFor } from '../side-battle/battleArtRegistry';
import { HALL_DECOR_ASPECT, projectHallDoorX } from './hallDecor';
import { isDeveloperIslandRoom } from './islandDecor';
import { createIslandBattleStage, createIslandInterior, frameIslandInterior } from './islandInterior';

describe('Developer Island scenery', () => {
  it('opts the developer world, not the Hall or open-pool rooms, into the terrace', () => {
    expect(isDeveloperIslandRoom('room.developer-island.hub')).toBe(true);
    expect(isDeveloperIslandRoom('room.halldentree')).toBe(false);
    expect(isDeveloperIslandRoom(undefined)).toBe(false);
  });

  it.each([1.62, HALL_DECOR_ASPECT, 2.45])('aligns the real thresholds with clickable exits at aspect %.2f', aspect => {
    const gates = [{ id: 'left', x: 38, y: 41 }, { id: 'right', x: 62, y: 41 }];
    const scene = createIslandInterior(gates);
    try {
      const camera = new PerspectiveCamera(42, aspect, .1, 120);
      frameIslandInterior(camera, aspect * 100, 100);
      scene.group.updateMatrixWorld(true);
      for (const gate of gates) {
        const arch = scene.group.getObjectByName('passage:' + gate.id)!;
        const threshold = arch.getWorldPosition(new Vector3()).project(camera);
        expect((1 + threshold.x) * 50).toBeCloseTo(projectHallDoorX(gate.x, aspect), 6);
        expect((1 - threshold.y) * 50).toBeCloseTo(gate.y, 6);
      }
    } finally { scene.dispose(); }
  });

  it('retains the architecture in the battle shot, cutting only the near-side dressing', () => {
    const scene = createIslandBattleStage([{ id: 'gate', x: 50, y: 41 }]);
    try {
      expect(scene.group.getObjectByName('Mer et falaises')?.visible).toBe(true);
      expect(scene.group.getObjectByName('Dallage calcaire et piste des essais')?.visible).toBe(true);
      expect(scene.group.getObjectByName('passage:gate')?.getObjectByName('threshold')).toBeDefined();
      expect(scene.group.getObjectByName('Mobilier du bord est')?.visible).toBe(false);
      expect(scene.group.getObjectByName('Mobilier du bord ouest')?.visible).toBe(true);
    } finally { scene.dispose(); }
  });

  it('selects separate shared procedural profiles for the mannequin and the warden', () => {
    const mannequin = battleFigureFor('developer.enemy.training-dummy', 'enemy');
    const warden = battleFigureFor('developer.enemy.training-warden', 'enemy');
    expect(mannequin).toBe('training-dummy');
    expect(battleFigureFor('developer.enemy.training-dummy.talents-v1.dummy-effroi-7', 'enemy',
      'developer.enemy.training-dummy')).toBe(mannequin);
    expect(warden).toBe('training-warden');
    expect(profileDesigns[mannequin]?.layers.map(layer => layer.name)).toContain('cible rouge');
    expect(profileDesigns[warden]?.layers.map(layer => layer.name)).toContain('visière de cuivre');
  });
});
