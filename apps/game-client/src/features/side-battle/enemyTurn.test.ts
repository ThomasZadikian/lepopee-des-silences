import { describe, expect, it } from 'vitest';
import { createHallBattle, playAction } from './battle';
import { chooseEnemyMove } from './enemyTurn';

describe('lecture de la décision du Veilleur', () => {
  it('is absent during hero turns and describes the unmodified attack', () => {
    const start = createHallBattle();
    expect(chooseEnemyMove(start)).toBeNull();
    const enemy = playAction(playAction(playAction(playAction(start, 'pass'), 'pass'), 'pass'), 'pass');
    expect(chooseEnemyMove(enemy)).toMatchObject({ label: 'Balayage', targetId: 'pilgrim', damage: 20 });
  });
  it('describes the exact attack already calculated for cover and interruption', () => {
    const guardian = playAction(createHallBattle(), 'pass');
    const scribe = playAction(guardian, 'cover', 'pilgrim');
    expect(chooseEnemyMove(playAction(playAction(scribe, 'pass'), 'pass'))).toMatchObject({ label: 'Frappe sur la garde', damage: 6 });
    const combined = playAction(playAction(scribe, 'interrupt', 'watcher'), 'pass');
    expect(chooseEnemyMove(combined)).toMatchObject({ label: 'Frappe entravée', damage: 3 });
    const clay = playAction(combined, 'enemy');
    expect(clay.last?.message).toContain('−3 PV (couvert)');
    expect(chooseEnemyMove(clay)).toMatchObject({ label: 'Percussion', damage: 7 });
    expect(chooseEnemyMove(playAction(clay, 'enemy'))).toMatchObject({ label: 'Écho creux', damage: 9, targetId: 'pilgrim' });
  });
  it('announces a movement rather than inventing a target if the Veilleur cannot reach', () => {
    const start = playAction(createHallBattle(), 'move', 'back');
    const watcher = [0, 1, 2].reduce(state => playAction(state, 'pass'), start);
    expect(chooseEnemyMove(watcher)).toMatchObject({ label: 'Avancer · Milieu', targetId: null, damage: null });
  });
});
