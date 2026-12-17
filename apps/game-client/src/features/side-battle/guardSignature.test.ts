import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { guardSignatureEffects } from './guardSignature';

const impact = (combatantId: string, patch: Partial<TacticalImpactDto> = {}): TacticalImpactDto => ({
  combatantId, vitalityDelta: 0, defeated: false, missed: false, ...patch,
});
const action = (skillKey: string, impacts: TacticalImpactDto[], patch: Partial<TacticalCombatEventDto> = {}): TacticalCombatEventDto => ({
  kind: 'Skill', actorId: 'actor', actorName: 'Actor', skillName: skillKey, skillKey, impacts, ...patch,
});

describe('guard animation routing', () => {
  it.each(['action.basic.guard', 'skill.basic.guard'])('raises a shield for real %s guard gain, not an empty guard', key => {
    expect(guardSignatureEffects(action(key, [impact('actor', { guardGranted: 8 }), impact('irrelevant')]))).toEqual([
      { kind: 'guard-signature', variant: 'raise', anchorId: 'actor' },
    ]);
    expect(guardSignatureEffects(action(key, [impact('actor')]))).toEqual([]);
  });

  it('marks a confirmed catch without inventing protection on a miss, dodge or immunity', () => {
    const cues = guardSignatureEffects(action('enemy.attack', [
      impact('protected', { guardAbsorbed: 7 }), impact('also-hurt', { guardAbsorbed: 3, vitalityDelta: 8 }),
      impact('missed', { guardAbsorbed: 2, missed: true }), impact('sidestep', { guardAbsorbed: 2, dodged: true }),
      impact('immune', { guardAbsorbed: 1, effectiveness: 'Immune' }), impact('just-damage', { vitalityDelta: 9 }),
      impact('protected', { guardAbsorbed: 1 }),
    ]));
    expect(cues).toEqual([
      { kind: 'guard-signature', variant: 'catch', anchorId: 'protected', sourceId: 'actor' },
      { kind: 'guard-signature', variant: 'catch', anchorId: 'also-hurt', sourceId: 'actor' },
    ]);
  });

  it('distinguishes preparation, interception and complete cancellation at the recorded protector', () => {
    expect(guardSignatureEffects(action('skill.porteur.counter-guard', []))).toEqual([
      { kind: 'guard-signature', variant: 'brace', anchorId: 'actor' },
    ]);
    const redirect = { kind: 'CounterGuard' as const, protectedId: 'other', protectorId: 'porteur' };
    const clash = action('enemy.attack', [impact('porteur', { guardAbsorbed: 3 })], { allyRedirects: [redirect] });
    expect(guardSignatureEffects(clash)).toEqual([
      { kind: 'guard-signature', variant: 'interpose', anchorId: 'porteur', sourceId: 'actor' },
    ]);
    expect(guardSignatureEffects({ ...clash, impacts: [], allyRedirects: [{ ...redirect, isDamageCancelled: true }] })).toEqual([
      { kind: 'guard-signature', variant: 'cancel', anchorId: 'porteur', sourceId: 'actor' },
    ]);
  });
  it('distinguishes a server-confirmed Last Oath from regular preparation and Frénésie', () => {
    const oath = 'skill.porteur.last-oath';
    expect(guardSignatureEffects(action(oath, [impact('actor')]))).toEqual([]);
    const armed = { key: 'porteur.last-oath.armed', name: 'Dernier serment', kind: 'StatModifier' };
    expect(guardSignatureEffects(action(oath, [impact('actor', { appliedEffects: [armed] })]))).toEqual([
      { kind: 'guard-signature', variant: 'oath-raise', anchorId: 'actor' },
    ]);
    const redirect = { kind: 'CounterGuard' as const, protectedId: 'other', protectorId: 'porteur',
      isDamageCancelled: true, isHeroicCounterGuard: true };
    expect(guardSignatureEffects(action('enemy.attack', [], { allyRedirects: [redirect] }))).toEqual([
      { kind: 'guard-signature', variant: 'oath-cancel', anchorId: 'porteur', sourceId: 'actor' },
    ]);
  });

});
