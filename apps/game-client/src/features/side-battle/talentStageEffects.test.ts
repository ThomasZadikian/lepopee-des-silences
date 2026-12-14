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

describe('choreography follows the resolved effect of the technique', () => {
  it('distinguishes Judgment’s green healing from the wave’s damage and ignores immunity', () => {
    const event = resolve('skill.mane.judgement');
    const template = event.impacts[0]!;
    event.impacts = [
      { ...template, combatantId: 'ally', vitalityDelta: -13 },
      { ...template, combatantId: 'struck', vitalityDelta: 20 },
      { ...template, combatantId: 'immune', effectiveness: 'Immune' },
    ];
    expect(castTalentEffect(event)).toEqual({ kind: 'judgement', anchorId: 'mane' });
    expect(impactTalentEffects(event)).toEqual([
      { kind: 'skill-art', anchorId: 'ally', variant: 'mend' },
      { kind: 'skill-art', anchorId: 'struck', variant: 'wave' },
    ]);
  });

  it.each([
    ['skill.thomas.erudition', 'scan'], ['skill.thomas.alteration', 'prism'],
    ['skill.porteur.dernier-rempart', 'ward'], ['skill.hall.watcher.lantern', 'lantern'],
    ['skill.hall.butler.tea', 'tea'], ['skill.hall.plateau.service', 'tray'],
    ['skill.mina.gold-experience', 'bloom'], ['skill.mina.the-world', 'binding'],
  ] as const)('gives %s a readable motif for a server-confirmed result', (key, variant) => {
    expect(impactTalentEffects(resolve(key, {
      appliedEffects: [{ key: 'applied', name: 'Appliqué', kind: 'Buff' }],
    }))).toEqual([{ kind: 'skill-art', anchorId: 'unit', variant }]);
  });

  it.each([{ vitalityDelta: 7 }, { missed: true }, { dodged: true }, { effectiveness: 'Immune' }] as const)(
    'reads the explicitly selected subject independently of damage: %j', flags => {
      const reading = {
        ...resolve('skill.thomas.analyst', { combatantId: 'incidental', ...flags }),
        targetId: 'subject',
      };
      expect(impactTalentEffects(reading)).toEqual([
        { kind: 'analyst-reading', anchorId: 'subject', readerId: 'mane' },
      ]);
    },
  );

  it('ties a mutual link to its real source and target', () => {
    expect(impactTalentEffects(resolve('skill.thomas.mutual-link', { guardGranted: 3 })))
      .toEqual([{ kind: 'skill-art', anchorId: 'unit', variant: 'link', sourceId: 'mane' }]);
  });

  it('does not slow the chained blows of Rafale or replace existing ground choreography', () => {
    expect(impactTalentEffects({ ...resolve('skill.porteur.rafale', { vitalityDelta: 9 }), visual: 'flurry' })).toEqual([]);
    expect(impactTalentEffects({ ...resolve('skill.hall.sentinel.seal.release', { vitalityDelta: 9 }), visual: 'magic' })).toEqual([]);
  });
});
