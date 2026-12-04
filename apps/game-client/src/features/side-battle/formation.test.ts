import { describe, expect, it } from 'vitest';
import { PerspectiveCamera, Vector3 } from 'three';
import { createHallBattle, playAction } from './battle';
import { cameraFor, combatMotion, enemyFormations, fieldOfView, fighterPosition, projectFormation } from './formation';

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

  it('separates the three enemies without changing party size in world units', () => {
    for (const aspect of [4 / 3, 16 / 9, 21 / 9]) {
      const original = projectFormation(fighters, aspect);
      for (const formation of enemyFormations.slice(1)) {
        const points = projectFormation(fighters, aspect, formation.id);
        for (const hero of fighters.filter(f => f.side === 'ally')) {
          expect(fighterPosition(fighters, hero, formation.id).scale).toBe(fighterPosition(fighters, hero).scale);
          if (formation.id === 'diagonal') expect(points[hero.id]).toEqual(original[hero.id]);
        }
        const enemies = fighters.filter(f => f.side === 'enemy');
        for (const fighter of enemies) {
          if (fighter.id !== 'watcher' || formation.id !== 'depth')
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

  it('opens a visible gap and preserves the Veilleur’s scale in the wide composition', () => {
    const aspect = 16 / 9;
    const points = projectFormation(fighters, aspect, 'depth');
    const nearestEnemyEdge = Math.min(...['clay', 'watcher', 'mask'].map(id => points[id]!.x - points[id]!.width! / 2));
    expect(nearestEnemyEdge - (points.pilgrim!.x + points.pilgrim!.width! / 2)).toBeGreaterThan(16);
    const height = (id: string) => points[id]!.feet - points[id]!.y;
    expect(height('watcher')).toBeGreaterThan(height('clay') * 1.75);
    expect(points.watcher!.feet).toBeLessThan(points.clay!.y);
  });

  it('moves a fighter on the ground in every view after a real rank change', () => {
    const moved = playAction(createHallBattle(), 'move', 'back');
    for (const {id} of enemyFormations) {
      const before = projectFormation(fighters, 16 / 9, id);
      const after = projectFormation(moved.fighters, 16 / 9, id);
      expect(after.pilgrim!.feet).toBeLessThan(before.pilgrim!.feet);
      expect(after.watcher).toEqual(before.watcher);
    }
  });

  it('aligns click areas to both camera geometries', () => {
    const aspect = 16 / 9;
    for (const layout of enemyFormations) {
      const {height, distanceZ, aim} = cameraFor(layout.id);
      const camera = new PerspectiveCamera(fieldOfView(aspect, layout.id), aspect, .1, 55);
      camera.position.set(0, height, distanceZ);
      camera.lookAt(0, aim, 0);
      camera.updateMatrixWorld();
      const points = projectFormation(fighters, aspect, layout.id);
      for (const f of fighters) {
        const {x, z, scale, head} = fighterPosition(fighters, f, layout.id);
        const screen = (y: number) => 50 - 50 * new Vector3(x, y, z).project(camera).y;
        expect(points[f.id]!.y).toBeCloseTo(screen(head * scale), 8);
        expect(points[f.id]!.feet).toBeCloseTo(screen(.05), 8);
      }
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
