import { beforeEach, describe, expect, it, vi } from 'vitest';

import { gameEngineApi } from '../../../shared/api/gameEngineApi';
import { combatApi } from './combatApi';

vi.mock('../../../shared/api/gameEngineApi', () => ({
  gameEngineApi: {
    get: vi.fn(),
    post: vi.fn(),
  },
}));

describe('combatApi', () => {
  beforeEach(() => {
    vi.clearAllMocks();
  });

  it('sends an explicit vitality-sacrifice confirmation with a tactical skill', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});

    await combatApi.useTacticalSkill('run-1', 'skill.ultimate', 'target-1', true, 'actor-1');

    expect(gameEngineApi.post).toHaveBeenCalledWith(
      '/api/v2/runs/run-1/tactical-combat/skill',
      {
        skillKey: 'skill.ultimate',
        targetCombatantId: 'target-1',
        actorId: 'actor-1',
        confirmVitalitySacrifice: true,
      },
    );
  });

  it('sends the rank and expected active actor for side movement', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});

    await combatApi.moveTacticalRank('run-1', 'back', 'actor-1');

    expect(gameEngineApi.post).toHaveBeenCalledWith(
      '/api/v2/runs/run-1/tactical-combat/rank', { rank: 'back', actorId: 'actor-1' },
    );
  });

  it('binds passing and fleeing to the expected actor in real combat', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValue({});
    await combatApi.endTacticalTurn('run-1', 'actor-1');
    await combatApi.flee('run-1', 'actor-1');
    expect(gameEngineApi.post).toHaveBeenNthCalledWith(
      1, '/api/v2/runs/run-1/tactical-combat/end-turn?actorId=actor-1', {},
    );
    expect(gameEngineApi.post).toHaveBeenNthCalledWith(
      2, '/api/v2/runs/run-1/tactical-combat/flee', { actorId: 'actor-1' },
    );
  });

  it('identifies the item’s target by combatant ID, not by position', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await combatApi.useTacticalItem('run-1', 'vial', 'target-1', 'actor-1');
    expect(gameEngineApi.post).toHaveBeenCalledWith(
      '/api/v2/runs/run-1/tactical-combat/item',
      { itemId: 'vial', targetCombatantId: 'target-1', actorId: 'actor-1' },
    );
  });

  it('arms the signature using only the active actor', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await combatApi.armCounterGuard('run-1', 'actor-1');
    expect(gameEngineApi.post).toHaveBeenCalledWith(
      '/api/v2/runs/run-1/tactical-combat/counter-guard', { actorId: 'actor-1' },
    );
  });

  it('sends a Mobile Guard rank without any ally target', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});
    await combatApi.armCounterGuard('run-1', 'actor-1', 'back');
    expect(gameEngineApi.post).toHaveBeenCalledWith(
      '/api/v2/runs/run-1/tactical-combat/counter-guard', { actorId: 'actor-1', destinationRank: 'back' },
    );
  });

  it('does not confirm a sacrifice implicitly', async () => {
    vi.mocked(gameEngineApi.post).mockResolvedValueOnce({});

    await combatApi.useTacticalSkill('run-1', 'skill.basic.strike', 'target-1', false, 'actor-1');

    expect(gameEngineApi.post).toHaveBeenCalledWith(
      '/api/v2/runs/run-1/tactical-combat/skill',
      expect.objectContaining({ confirmVitalitySacrifice: false }),
    );
  });
});
