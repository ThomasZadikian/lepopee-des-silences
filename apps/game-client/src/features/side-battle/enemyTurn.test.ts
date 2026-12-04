import { describe, expect, it } from 'vitest';
import { createHallBattle, playAction } from './battle';
import { chooseEnemyMove } from './enemyTurn';

describe('lecture de la décision du Veilleur', () => {
  it('is absent during hero turns and describes the unmodified attack', () => {
    const start = createHallBattle();
    expect(chooseEnemyMove(start)).toBeNull();
    const enemy = playAction(playAction(playAction(start, 'pass'), 'pass'), 'pass');
    expect(chooseEnemyMove(enemy)).toMatchObject({ label: 'Balayage', targetId: 'scribe', damage: 20 });
  });
  it('describes the exact attack already calculated for cover and interruption', () => {
    const guardian = playAction(createHallBattle(), 'pass');
    const scribe = playAction(guardian, 'cover', 'scribe');
    expect(chooseEnemyMove(playAction(scribe, 'pass'))).toMatchObject({ label: 'Frappe sur la garde', damage: 6 });
    const combined = playAction(scribe, 'interrupt', 'watcher');
    expect(chooseEnemyMove(combined)).toMatchObject({ label: 'Frappe entravée', damage: 3 });
    expect(playAction(combined, 'enemy').last?.message).toContain('−3 PV (couvert)');
  });
});
