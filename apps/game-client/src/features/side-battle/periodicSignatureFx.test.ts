import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { impactTalentEffects } from './talentStageEffects';

const impact = (effectKey: string, vitalityDelta: number, patch: Partial<TacticalImpactDto> = {}): TacticalImpactDto => ({
  combatantId: 'target', vitalityDelta, defeated: false, missed: false,
  periodicEffect: { effectKey, name: "Ce nom n’est pas utilisé", sourceIds: ['caster'] }, ...patch,
});
const tick = (...impacts: TacticalImpactDto[]): TacticalCombatEventDto => ({
  kind: 'Tick', actorId: 'target', actorName: 'Cible', skillKey: null, skillName: null, impacts,
});
describe('periodic signatures', () => {
  it('distinguishes coexisting visual families using only the actual effect key', () => {
    const event = tick(impact('hall.watcher.blue-fire', 8, { defeated: true }),
      impact('mane.compassion.regeneration.remainder', -2), impact('mane.compassion.regeneration', -4),
      impact('mina.gold.heal', -3));
    expect(impactTalentEffects(event)).toEqual([
      { kind: 'periodic-signature', anchorId: 'target', variant: 'blue-fire', offset: -1 },
      { kind: 'periodic-signature', anchorId: 'target', variant: 'compassion-heal', offset: 0 },
      { kind: 'periodic-signature', anchorId: 'target', variant: 'gold-heal', offset: 1 },
    ]);
  });
  it('handles absorbed damage without inventing a pulse for empty heals or no key', () => {
    expect(impactTalentEffects(tick(
      impact('mina.gold.damage', 0, { guardAbsorbed: 3 }), impact('mina.gold.heal', 0),
      impact('mane.compassion.burn', -6), impact('elsewhere', 7),
      impact('hall.watcher.blue-fire', 6, { periodicEffect: { name: 'Flamme bleue', sourceIds: [] } }),
    ))).toEqual([{ kind: 'periodic-signature', anchorId: 'target', variant: 'gold-burn', offset: 0 }]);
  });
  it('does not replay the periodic pulse when casting the originating spell', () => {
    expect(impactTalentEffects({ ...tick(impact('hall.watcher.blue-fire', 8)), kind: 'Skill',
      skillKey: 'skill.hall.watcher.lantern' })).toEqual([]);
  });
});
