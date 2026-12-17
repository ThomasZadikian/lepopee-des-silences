import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { impactTalentEffects, talentStageDuration } from './talentStageEffects';

const impact = (combatantId: string, change: Partial<TacticalImpactDto> = {}): TacticalImpactDto => ({
  combatantId, vitalityDelta: 0, defeated: false, missed: false, ...change,
});
const effect = (key: string) => [{ key, name: key, kind: 'StatModifier' }];
const resolve = (key: string, impacts: TacticalImpactDto[]): TacticalCombatEventDto => ({
  kind: 'Skill', actorId: 'steward', actorName: 'Le Majordome', targetId: 'guest',
  skillKey: `skill.hall.butler.${key}`, skillName: 'Technique', impacts,
});

describe('Majordome signature staging', () => {
  it('distinguishes the gilded Révérence buff from the Effroi damage on each recorded recipient', () => {
    const event = resolve('bow-fear', [
      impact('steward', { appliedEffects: effect('hall.butler.inspired') }),
      impact('escort', { vitalityDelta: -6 }),
      impact('guest', { guardAbsorbed: 7 }),
      impact('other-guest', { effectiveness: 'Immune' }),
    ]);
    const cues = impactTalentEffects(event);
    expect(cues).toEqual([
      { kind: 'hall-signature', anchorId: 'steward', variant: 'bow-inspire' },
      { kind: 'hall-signature', anchorId: 'escort', sourceId: 'steward', variant: 'bow-inspire' },
      { kind: 'hall-signature', anchorId: 'guest', sourceId: 'steward', variant: 'bow-fear' },
    ]);
    expect(cues.map(talentStageDuration)).toEqual([949, 949, 949]);
  });

  it('serves warming tea at full HP, but only shows the scald on an actual hit', () => {
    const cups = impactTalentEffects(resolve('tea', [
      impact('escort', { appliedEffects: effect('hall.butler.tea-physical') }),
      impact('guest', { vitalityDelta: 12, appliedEffects: effect('hall.butler.tea-exposure') }),
      impact('missed', { vitalityDelta: 2, missed: true }),
      impact('dodge', { dodged: true }),
    ]));
    expect(cups).toEqual([
      { kind: 'hall-signature', anchorId: 'escort', sourceId: 'steward', variant: 'tea-restore' },
      { kind: 'hall-signature', anchorId: 'guest', sourceId: 'steward', variant: 'tea-scald' },
    ]);
  });

  it('does not imply a new heal/damage for a capacity-only change or unchanged target', () => {
    expect(impactTalentEffects(resolve('tea', [
      impact('guest', { vitalityCapacityOnly: true, vitalityDelta: 3 }), impact('escort'),
    ]))).toEqual([]);
  });
});

describe('Sentinelle technique staging', () => {
  function sentinel(key: string, impacts: TacticalImpactDto[]) {
    return { ...resolve(key, impacts), actorId: 'sentinel', skillKey: `skill.hall.sentinel.${key}` };
  }

  it('raises stone only when Assise actually granted guard', () => {
    const event = sentinel('assise', [impact('sentinel', { guardGranted: 8 }), impact('unused')]);
    expect(impactTalentEffects(event)).toEqual([
      { kind: 'hall-signature', anchorId: 'sentinel', variant: 'sentinel-assise' },
    ]);
    expect(impactTalentEffects(sentinel('assise', [impact('sentinel')]))).toEqual([]);
  });

  it.each([['wave', 'sentinel-wave'], ['lintel', 'sentinel-lintel']])(
    '%s renders exactly one signature on the actual recipient even if guard absorbed the blow', (key, variant) => {
      const event = sentinel(key, [
        impact('guest', { missed: true }), impact('dodge', { dodged: true }),
        impact('retired', { vitalityCapacityOnly: true, vitalityDelta: 7 }),
        impact('immune', { effectiveness: 'Immune' }), impact('hit', { guardAbsorbed: 7 }),
      ]);
      const cues = impactTalentEffects(event);
      expect(cues).toEqual([{ kind: 'hall-signature', anchorId: 'hit', sourceId: 'sentinel', variant }]);
      expect(cues.map(talentStageDuration)).toEqual([949]);
    });
});
