import { describe, expect, it } from 'vitest';
import { PerspectiveCamera, Vector3 } from 'three';
import { createHallBattle, legalTargets, playAction } from './battle';
import { battleCamera, combatMotion, fieldOfView, fighterPosition, projectFormation, projectRankLanes } from './formation';
import { combatRanks } from './ranks';

const aspect = 16 / 9;
const { fighters } = createHallBattle();
const pilgrim = fighters[0]!, scribe = fighters[2]!, watcher = fighters[4]!;

describe('formation du combat de profil', () => {
  it('uses the same straight ground lane for any fighter at the same rank', () => {
    for (const rank of combatRanks) {
      const lineup = fighters.map(fighter => ({ ...fighter, rank }));
      const ally = lineup.filter(f => f.side === 'ally').map(f => fighterPosition(lineup, f));
      const enemy = lineup.filter(f => f.side === 'enemy').map(f => fighterPosition(lineup, f));
      expect(new Set(ally.map(p => p.x)).size).toBe(1);
      expect(new Set(enemy.map(p => p.x)).size).toBe(1);
      expect(ally[0]!.x).toBe(-enemy[0]!.x);
      expect(new Set(ally.map(p => p.z)).size).toBe(4);
      expect(new Set(enemy.map(p => p.z)).size).toBe(3);
      for (const screenAspect of [4 / 3, 16 / 9, 21 / 9]) {
        const points = projectFormation(lineup, screenAspect);
        for (const f of lineup) {
          const point = points[f.id]!;
          const {near, far} = projectRankLanes(screenAspect).find(lane => lane.side === f.side && lane.rank === rank)!;
          const groundX = far.x + (near.x - far.x) * (point.feet - far.y) / (near.y - far.y);
          expect(point.groundX).toBeCloseTo(groundX, 8);
          expect(point.x - point.width! / 2).toBeGreaterThan(0);
          expect(point.x + point.width! / 2).toBeLessThan(100);
          expect(point.y).toBeGreaterThan(0);
          expect(point.feet).toBeLessThan(100);
        }
        for (const side of ['ally', 'enemy']) {
          const slots = lineup.filter(f => f.side === side).map(f => points[f.id]!).sort((a, b) => a.feet - b.feet);
          slots.slice(1).forEach((slot, i) => expect(slot.y).toBeGreaterThan(slots[i]!.feet));
        }
      }
    }
  });

  it('frames both teams with a more distant camera and smaller models', () => {
    expect(battleCamera.distanceZ).toBeGreaterThan(17.6);
    expect(fighterPosition(fighters, pilgrim).scale).toBeLessThan(.61);
    expect(fighterPosition(fighters, watcher).scale).toBeLessThan(.92);
    const points = projectFormation(fighters, aspect);
    const closestAlly = Math.max(...fighters.filter(f => f.side === 'ally').map(f => points[f.id]!.x + points[f.id]!.width! / 2));
    const closestEnemy = Math.min(...fighters.filter(f => f.side === 'enemy').map(f => points[f.id]!.x - points[f.id]!.width! / 2));
    expect(closestEnemy - closestAlly).toBeGreaterThan(17);
  });

  it('changing rank moves the character to a different lane and changes its reach', () => {
    const initial = createHallBattle();
    expect(legalTargets(initial, 'strike').map(f => f.id)).toContain(watcher.id);
    const moved = playAction(initial, 'move', 'back');
    const before = fighterPosition(initial.fighters, pilgrim);
    const after = fighterPosition(moved.fighters, moved.fighters[0]!);
    expect(after.x).toBe(fighterPosition(moved.fighters, scribe).x);
    expect(after.x).toBeLessThan(before.x);
    expect(after.z).toBe(before.z);
    const later = { ...moved, cursor: initial.cursor };
    expect(legalTargets(later, 'strike').map(f => f.id)).toEqual(['clay']);
  });

  it('aligns the click areas and rank guides to the perspective camera', () => {
    const {height, distanceZ, aim} = battleCamera;
    const camera = new PerspectiveCamera(fieldOfView(aspect), aspect, .1, 64);
    camera.position.set(0, height, distanceZ);
    camera.lookAt(0, aim, 0);
    camera.updateMatrixWorld();
    const points = projectFormation(fighters, aspect);
    for (const f of fighters) {
      const {x, z, scale, head} = fighterPosition(fighters, f);
      const screen = (y: number) => 50 - 50 * new Vector3(x, y, z).project(camera).y;
      expect(points[f.id]!.y).toBeCloseTo(screen(head * scale), 8);
      expect(points[f.id]!.feet).toBeCloseTo(screen(.05), 8);
    }
    const lane = projectRankLanes(aspect).find(l => l.side === 'enemy' && l.rank === watcher.rank)!;
    const world = new Vector3(fighterPosition(fighters, watcher).x, .05, 5.85).project(camera);
    expect(lane.near.x).toBeCloseTo(50 + 50 * world.x, 8);
    expect(lane.near.y).toBeCloseTo(50 - 50 * world.y, 8);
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
