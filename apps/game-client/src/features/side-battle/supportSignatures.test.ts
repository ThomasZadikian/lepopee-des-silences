import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { impactTalentEffects, talentStageDuration } from './talentStageEffects';

const change = (combatantId: string, patch: Partial<TacticalImpactDto> = {}): TacticalImpactDto =>
  ({ combatantId, vitalityDelta: 0, defeated: false, missed: false, ...patch });
const move = (actorId: string, skillKey: string, impacts: TacticalImpactDto[] = [],
  patch: Partial<TacticalCombatEventDto> = {}): TacticalCombatEventDto =>
  ({ kind: 'Skill', actorId, actorName: actorId, skillKey, skillName: skillKey, impacts, ...patch });

describe('reinforcement and tactical support signatures', () => {
  it('draws Appel du Hall only at the server’s actual new unit, once per recorded arrival', () => {
    const call = (spawnedId?: string) => move('butler', 'skill.hall.butler.call', [], { spawnedId });
    expect(impactTalentEffects(call())).toEqual([]);
    expect(impactTalentEffects(call('entrant-1'))).toEqual([
      { kind: 'support-signature', anchorId: 'entrant-1', variant: 'arrival', sourceId: 'butler' },
    ]);
    const second = impactTalentEffects(call('entrant-2'));
    expect(second[0]?.anchorId).toBe('entrant-2');
    expect(second.map(talentStageDuration)).toEqual([949]);
    expect(impactTalentEffects(move('boss', 'skill.boss.summon', [], { spawnedId: 'other' }))).toEqual([]);
  });

  it('separates Alerte’s allied guard from the specific weakened status on studied enemies', () => {
    const cues = impactTalentEffects(move('thomas', 'skill.thomas.tactical-alert', [
      change('thomas', { guardGranted: 6 }), change('mina', { guardGranted: 6 }),
      change('marked', { appliedEffects: [{ key: 'thomas.alert.weakened', name: 'Alerte tactique', kind: 'Debuff' }] }),
      change('unknown'), change('another', { appliedEffects: [{ key: 'old', name: 'Autre', kind: 'Debuff' }] }),
    ]));
    expect(cues).toEqual([
      { kind: 'support-signature', anchorId: 'thomas', variant: 'alert-guard' },
      { kind: 'support-signature', anchorId: 'mina', variant: 'alert-guard', sourceId: 'thomas' },
      { kind: 'support-signature', anchorId: 'marked', variant: 'alert-weakened', sourceId: 'thomas' },
    ]);
  });

  it('ties mutual strike to the actual reacting ally and won’t render a false contact', () => {
    const cues = impactTalentEffects(move('mane', 'skill.thomas.mutual-strike', [
      change('immune', { effectiveness: 'Immune' }), change('missed', { missed: true }),
      change('hit', { guardAbsorbed: 7 }), change('not-hit'),
    ], { automatic: true }));
    expect(cues).toEqual([
      { kind: 'support-signature', anchorId: 'hit', variant: 'mutual-strike', sourceId: 'mane' },
    ]);
  });
});
