import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { impactTalentEffects, talentStageImpactHold } from './talentStageEffects';

const impact = (changes: Partial<TacticalImpactDto> = {}): TacticalImpactDto => ({
  combatantId: 'target', vitalityDelta: 0, defeated: false, missed: false, ...changes,
});
const action = (skill: string, impacts: TacticalImpactDto[], visual = 'staff'): TacticalCombatEventDto => ({
  kind: 'Skill', skillKey: `skill.training.dummy.${skill}`, actorId: 'dummy', actorName: 'Mannequin d’essai',
  skillName: 'Technique', targetId: 'target', impacts, visual,
});

describe('signature des mannequins d’essai', () => {
  it('resonates on each confirmed recipient of Grincement, even if the guard absorbs its damage', () => {
    const effects = impactTalentEffects(action('creak', [
      impact({ vitalityDelta: 8 }), impact({ combatantId: 'guard', guardAbsorbed: 7 }),
      impact({ combatantId: 'immune', effectiveness: 'Immune' }), impact({ combatantId: 'dodge', dodged: true }),
    ]));
    expect(effects).toEqual([
      { kind: 'training-signature', anchorId: 'target', variant: 'creak' },
      { kind: 'training-signature', anchorId: 'guard', variant: 'creak' },
    ]);
    // Do not change the existing per-target replay/readout pacing.
    expect(talentStageImpactHold(effects[0]!, true)).toBeLessThan(900);
    expect(talentStageImpactHold(effects[0]!, false)).toBeLessThan(620);
  });

  it('only locks braces when Arc-bouté actually grants guard', () => {
    expect(impactTalentEffects(action('brace', [
      impact({ combatantId: 'dummy', guardGranted: 6 }), impact({ combatantId: 'other' }),
    ], 'guard'))).toEqual([{ kind: 'training-signature', anchorId: 'dummy', variant: 'brace' }]);
    expect(impactTalentEffects(action('brace', [impact({ vitalityDelta: -3 })], 'guard'))).toEqual([]);
  });

  it.each([
    ['spring', 'guard', { guardGranted: 18 }, 'spring-guard'],
    ['spring', 'staff', { vitalityDelta: 7 }, 'spring-fear'],
    ['spring', 'fist', { vitalityDelta: 7 }, 'spring-break'],
    ['sweep', 'fist', { vitalityDelta: 7 }, 'sweep'],
    ['strike', 'fist', { vitalityDelta: 7 }, 'strike'],
  ] as const)('uses the correct %s silhouette for %s', (skill, visual, result, variant) => {
    expect(impactTalentEffects(action(skill, [impact(result)], visual))).toEqual([
      { kind: 'training-signature', anchorId: 'target', variant },
    ]);
    expect(impactTalentEffects(action(skill, [impact({ ...result, missed: true })], visual))).toEqual([]);
  });
});
