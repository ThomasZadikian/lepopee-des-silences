import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { castTalentEffect, impactTalentEffects, talentStageImpactHold } from './talentStageEffects';

const resolve = (skillKey: string, changes: Partial<TacticalImpactDto> = {}): TacticalCombatEventDto => ({
  kind: 'Skill', actorId: 'mane', actorName: 'Mané', skillKey, skillName: 'Technique', targetId: 'unit',
  impacts: [{ combatantId: 'unit', vitalityDelta: 0, defeated: false, missed: false, ...changes }],
});

describe('accents procéduraux des talents de Mané', () => {
  it.each([
    ['compassion', { vitalityDelta: -5 }, 'compassion-heal'],
    ['compassion', { guardAbsorbed: 7 }, 'compassion-damage'],
    ['vengeance', { appliedEffects: [{ key: 'armed', name: 'Vengeance prête', kind: 'Buff' }] }, 'vengeance'],
    ['pity', { vitalityDelta: 12 }, 'pity'],
    ['brotherly-love', { vitalityDelta: -4 }, 'brotherly-love'],
  ] as const)('uses the %s glyph without inventing extra gameplay targets', (key, changes, variant) => {
    const effects = impactTalentEffects(resolve(`skill.mane.${key}`, { ...changes,
      ...('appliedEffects' in changes ? {appliedEffects:[...changes.appliedEffects]} : {}) }));
    expect(effects).toEqual([{ kind: 'glyph', anchorId: 'unit', variant }]);
    expect(talentStageImpactHold(effects[0]!, true)).toBeGreaterThan(talentStageImpactHold(effects[0]!, false));
  });

  it.each([{ missed: true }, { effectiveness: 'Immune' }, { vitalityCapacityOnly: true }])(
    'does not show a glyph as a hit when %j', flags => {
      expect(impactTalentEffects(resolve('skill.mane.pity', { vitalityDelta: 1, ...flags }))).toEqual([]);
    },
  );
});


it('anchors the heroic slash to the actual attacker’s rank, not the caster whose Élan is consumed', () => {
  const skill = 'skill.porteur.last-oath';
  expect(castTalentEffect(resolve(skill))).toBeUndefined();
  expect(castTalentEffect({
    ...resolve(`${skill}.riposte`, { combatantId: 'porteur' }),
    actorId: 'porteur',
    threatenedTargetIds: ['unit', 'escort'],
  })).toEqual({ kind: 'last-oath', anchorId: 'unit', rowIds: ['unit', 'escort'] });
});


it('replays one source-to-ally accent per server-confirmed heroic guard gain', () => {
  const effects = impactTalentEffects({
    ...resolve('skill.porteur.last-oath.riposte'),
    heroicCues: [{ key: 'HeroicUnyielding', targetId: 'ally' }, { key: 'not-an-effect', targetId: 'other' }],
  });
  expect(effects).toEqual([{ kind: 'heroic-accent', anchorId: 'ally', sourceId: 'unit', variant: 'HeroicUnyielding' }]);
});
