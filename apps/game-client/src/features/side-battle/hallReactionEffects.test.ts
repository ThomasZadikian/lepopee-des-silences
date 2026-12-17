import { formationMotion, sampleFormationMotion } from './tacticalFormation';
import { describe, expect, it } from 'vitest';
import type { CombatantStatusEffectDto, TacticalCombatEventDto } from '../combat/types/combatContracts';
import { impactTalentEffects } from './talentStageEffects';
import { projectActionFrame, projectFormation } from './formation';
import { makeBattleFixture } from './battle.fixture';

const step: TacticalCombatEventDto = { kind: 'Move', automatic: true, actorId: 'target', actorName: 'Cible',
  rank: 'front', previousRank: 'back', skillKey: null, skillName: null, impacts: [] };

const status = (key: string, magnitude: number) => ({ key, magnitude } as CombatantStatusEffectDto);
describe('confirmed Hall reactions', () => {
  it('only links a real forced pull to its actual Watcher', () => {
    expect(impactTalentEffects({ ...step, watcherPullSourceId: 'watcher' })).toEqual([
      { kind: 'watcher-pull', anchorId: 'target', sourceId: 'watcher' },
    ]);
    expect(impactTalentEffects(step)).toEqual([]);
    expect(impactTalentEffects({ ...step, watcherPullSourceId: 'watcher', previousRank: 'front' })).toEqual([]);
  });

  it('moves smoothly from the old to the new rank in projected fallback', () => {
    const roster = makeBattleFixture().fighters.map(f => f.id === 'pilgrim' ? { ...f, rank: 'front' as const } : f);
    const before = roster.map(f => f.id === 'pilgrim' ? { ...f, rank: 'back' as const } : f);
    const old = projectFormation(before, 16 / 9).pilgrim!;
    const move = formationMotion(before, roster, 100);
    const frame = (ratio: number) => sampleFormationMotion(move, 100 + 420 * ratio);
    const cue = { actor: 'pilgrim', target: 'pilgrim', action: 'move', message: '', watcherPull: true, previousRank: 'back' } as const;
    const start = projectActionFrame(roster, 16 / 9, cue, 0, undefined, undefined, frame(0)).points.pilgrim!;
    const mid = projectActionFrame(roster, 16 / 9, cue, .5, undefined, undefined, frame(.5)).points.pilgrim!;
    const end = projectFormation(roster, 16 / 9).pilgrim!;
    expect(start.groundX).toBeCloseTo(old.groundX);
    expect(mid.groundX).toBeGreaterThan(old.groundX);
    expect(mid.groundX).toBeLessThan(end.groundX);
    expect(projectActionFrame(roster, 16 / 9, cue, 1).points.pilgrim).toEqual(end);
  });

  it('notes Entourage only when confirmed stacks increase; angry needs the attack bonuses', () => {
    const base = { combatantId: 'butler', vitalityDelta: 0, defeated: false, missed: false,
      nonVitalityEffectsBefore: [status('hall.butler.loss', 5)], nonVitalityEffectsAfter: [status('hall.butler.loss', 10)] };
    const tick: TacticalCombatEventDto = { ...step, kind: 'Tick', impacts: [base] };
    expect(impactTalentEffects(tick)).toEqual([{ kind: 'butler-entourage', anchorId: 'butler', strengthened: false }]);
    expect(impactTalentEffects({ ...tick, impacts: [{ ...base, nonVitalityEffectsBefore: base.nonVitalityEffectsAfter }] })).toEqual([]);
    expect(impactTalentEffects({ ...tick, kind: 'Skill', impacts: [{ ...base, nonVitalityEffectsAfter: [
      ...base.nonVitalityEffectsAfter, status('hall.butler.loss-physical', 5)] }] }))
      .toEqual([{ kind: 'butler-entourage', anchorId: 'butler', strengthened: true }]);
  });
});
