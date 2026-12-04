import { describe, expect, it } from 'vitest';
import { createHallBattle, currentActor, intentFor, legalTargets, maxHallEnemies, previewThreat, playAction, type Battle } from './battle';

function step(battle: Battle, action: Parameters<typeof playAction>[1], target?: string) {
  return playAction(battle, action, target);
}
describe('combat de profil du Hall', () => {
  it('starts with four allies and caps simultaneous enemies at three and does not advance on an invalid target', () => {
    const start = createHallBattle();
    expect(start.fighters.filter(f => f.side === 'ally')).toHaveLength(4);
    expect(legalTargets(start, 'strike').map(f => f.id)).toEqual(['watcher', 'clay', 'mask']);
    expect(createHallBattle(99).fighters.filter(f => f.side === 'enemy')).toHaveLength(maxHallEnemies);
    expect(createHallBattle(0).fighters.filter(f => f.side === 'enemy')).toHaveLength(1);
    expect(currentActor(start)?.id).toBe('pilgrim');
    expect(step(start, 'strike', 'pilgrim')).toBe(start);
    expect(currentActor(step(start, 'strike', 'watcher'))?.id).toBe('guardian');
  });
  it('announces the attack, reduces it with cover and spends cover on impact', () => {
    let b = step(createHallBattle(1), 'strike', 'watcher');
    const target = intentFor(b)!.target;
    b = step(b, 'cover', target);
    b = step(b, 'strike', 'watcher');
    expect(currentActor(b)?.id).toBe('wayfinder');
    b = step(b, 'pass');
    expect(currentActor(b)?.id).toBe('watcher');
    const hp = b.fighters.find(f => f.id === target)!.hp;
    b = step(b, 'enemy');
    expect(b.fighters.find(f => f.id === target)!.hp).toBe(hp - 6);
    expect(b.covered).toBeNull();
    expect(b.round).toBe(2);
  });
  it('lets the Scribe break an announced attack without cancelling the enemy turn', () => {
    let b = step(createHallBattle(1), 'strike', 'watcher');
    b = step(b, 'strike', 'watcher');
    b = step(b, 'interrupt', 'watcher');
    expect(intentFor(b)?.damage).toBe(7);
    b = step(step(b, 'pass'), 'enemy');
    expect(b.fighters.find(f => f.id === 'scribe')?.hp).toBe(15);
  });
  it('skips K.O. allies, announces a living target and terminates on defeat', () => {
    let b = createHallBattle();
    let seenKO = false;
    for (let i = 0; i < 80 && b.outcome === 'active'; i++) {
      const actor = currentActor(b)!;
      expect(actor.hp).toBeGreaterThan(0);
      if (actor.side === 'enemy') {
        expect(b.fighters.find(f => f.id === intentFor(b)?.target)!.hp).toBeGreaterThan(0);
        b = step(b, 'enemy');
        seenKO ||= b.fighters.some(f => f.side === 'ally' && f.hp === 0);
      } else {
        b = step(b, 'pass');
      }
    }
    expect(seenKO).toBe(true);
    expect(b.outcome).toBe('defeat');
    expect(currentActor(b)).toBeNull();
    expect(step(b, 'enemy')).toBe(b);
  });
  it('forecasts the real impact of covering the announced target, without spending the turn', () => {
    const b = step(createHallBattle(), 'strike', 'watcher');
    expect(previewThreat(b, 'cover', 'pilgrim')?.damage).toBe(20);
    expect(previewThreat(b, 'cover', 'scribe')).toMatchObject({ raw: 20, damage: 6, protected: true });
    expect(currentActor(b)?.id).toBe('guardian');
    expect(b.covered).toBeNull();
    const covered = step(b, 'cover', 'scribe');
    expect(previewThreat(covered, 'interrupt', 'watcher')?.damage).toBe(3);
  });
  it('forecasts and resolves the acting enemy, and skips a defeated enemy', () => {
    let b = createHallBattle();
    b = step(b, 'strike', 'clay');
    b = step(b, 'strike', 'clay');
    expect(legalTargets(b, 'interrupt').map(f => f.id)).toEqual(['watcher', 'mask']);
    expect(previewThreat(b, 'interrupt', 'mask')).toMatchObject({ raw: 9, damage: 3, target: 'pilgrim' });
    b = step(b, 'interrupt', 'mask');
    b = step(b, 'pass');
    expect(intentFor(b)).toMatchObject({ target: 'scribe', damage: 20 });
    b = step(b, 'enemy');
    expect(currentActor(b)?.id).toBe('mask');
    expect(intentFor(b)).toMatchObject({ target: 'pilgrim', damage: 3 });
    b = step(b, 'enemy');
    expect(b.fighters.find(f => f.id === 'pilgrim')?.hp).toBe(31);
    expect(b.round).toBe(2);
  });
  it('can win and retry independently', () => {
    const start = createHallBattle();
    let b = start;
    for (let i = 0; i < 30 && b.outcome === 'active'; i++) {
      b = currentActor(b)?.side === 'ally' ? step(b, 'strike', legalTargets(b, 'strike')[0]?.id) : step(b, 'enemy');
    }
    expect(b.outcome).toBe('victory');
    expect(createHallBattle()).toEqual(start);
    expect(start.fighters.find(f => f.id === 'watcher')!.hp).toBeGreaterThan(0);
  });
});
