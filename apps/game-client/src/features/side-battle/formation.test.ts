import { describe, expect, it } from 'vitest';
import { PerspectiveCamera, Vector3 } from 'three';
import { createHallBattle, playAction } from './battle';
import { cameraAim, cameraDistance, cameraHeight, combatMotion, enemyFormations, fieldOfView, fighterPosition, projectFormation } from './formation';

const { fighters } = createHallBattle();
const pilgrim = fighters[0]!, scribe = fighters[2]!, watcher = fighters[4]!;

describe('formation du combat de profil', () => {
  it('puts smaller heroes on staggered ground ranks with room to select them', () => {
    const near = fighterPosition(fighters, pilgrim), far = fighterPosition(fighters, scribe);
    expect(near.scale).toBeLessThan(.8);
    expect(near.x).toBeGreaterThan(far.x);
    expect(near.z - far.z).toBeGreaterThan(2.5);
    for (const aspect of [4 / 3, 16 / 9, 21 / 9]) {
      const points = projectFormation(fighters, aspect);
      expect(points.pilgrim!.feet).toBeGreaterThan(points.scribe!.feet + 7);
      expect(points.pilgrim!.width).toBeGreaterThan(points.scribe!.width!);
      for (const pair of [[pilgrim, fighters[1]!], [fighters[1]!, scribe], [scribe, fighters[3]!]]) {
        const [right, left] = pair.map(fighter => points[fighter.id]!);
        expect(right!.x - right!.width! / 2).toBeGreaterThan(left!.x + left!.width! / 2);
      }
      expect(points.watcher!.feet).toBeGreaterThan(points.clay!.feet);
      expect(points.clay!.feet).toBeGreaterThan(points.mask!.feet);
      for (const point of Object.values(points)) {
        expect(point.x - point.width! / 2).toBeGreaterThan(0);
        expect(point.x + point.width! / 2).toBeLessThan(100);
      }
    }
  });

  it('separates the three enemies in X or depth without shifting the party or scaling the models', () => {
    for (const aspect of [4 / 3, 16 / 9, 21 / 9]) {
      const original = projectFormation(fighters, aspect);
      for (const formation of enemyFormations.slice(1)) {
        const points = projectFormation(fighters, aspect, formation.id);
        for (const hero of fighters.filter(f => f.side === 'ally')) expect(points[hero.id]).toEqual(original[hero.id]);
        const enemies = fighters.filter(f => f.side === 'enemy');
        for (const fighter of enemies) {
          expect(fighterPosition(fighters, fighter, formation.id).scale).toBe(fighterPosition(fighters, fighter).scale);
          expect(points[fighter.id]!.x + points[fighter.id]!.width! / 2).toBeLessThan(100);
        }
        for (const [a, b] of [[points.watcher!, points.clay!], [points.watcher!, points.mask!], [points.clay!, points.mask!]]) {
          const horizontalGap = Math.abs(a!.x - b!.x) - (a!.width! + b!.width!) / 2;
          const depthGap = Math.max(a!.y - b!.feet, b!.y - a!.feet);
          expect(Math.max(horizontalGap, depthGap)).toBeGreaterThan(0);
        }
      }
    }
  });

  it('aligns the click area with the perspective renderer', () => {
    const aspect = 16 / 9;
    const camera = new PerspectiveCamera(fieldOfView(aspect), aspect, .1, 50);
    camera.position.set(0, cameraHeight, cameraDistance);
    camera.lookAt(0, cameraAim, 0);
    camera.updateMatrixWorld();
    const points = projectFormation(fighters, aspect);
    for (const f of fighters) {
      const {x, z, scale, head} = fighterPosition(fighters, f);
      const screen = (y: number) => 50 - 50 * new Vector3(x, y, z).project(camera).y;
      expect(points[f.id]!.y).toBeCloseTo(screen(head * scale), 8);
      expect(points[f.id]!.feet).toBeCloseTo(screen(.05), 8);
    }
  });

  it('lunges into the target’s depth, recoils after contact and returns to rest', () => {
    const action = playAction(createHallBattle(), 'strike', watcher.id).last;
    const origin = fighterPosition(fighters, pilgrim), target = fighterPosition(fighters, watcher);
    const lunge = combatMotion(action, origin, target, .42);
    expect(lunge.x).toBeGreaterThan(.8);
    expect(lunge.z).toBeLessThan(0);
    expect(lunge.recoil).toBe(0);
    expect(combatMotion(action, origin, target, .72).recoil).toBeGreaterThan(0);
    const rest = combatMotion(action, origin, target, 1);
    expect(Math.abs(rest.x) + Math.abs(rest.z) + Math.abs(rest.tilt) + Math.abs(rest.recoil)).toBe(0);
    const cover = combatMotion({actor:'guardian',target:'pilgrim',action:'cover',message:''}, origin, target, .5);
    expect(cover.x).toBe(0);
    expect(cover.tilt).toBeLessThan(0);
  });
});
