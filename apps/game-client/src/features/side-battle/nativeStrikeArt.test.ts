import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { nativeStrikeArt } from './nativeStrikeArt';
import { motionTiming } from './poses';

const target = (changes: Partial<TacticalImpactDto> = {}): TacticalImpactDto =>
  ({ combatantId: 'target', defeated: false, missed: false, vitalityDelta: 12, ...changes });
const cast = (changes: Partial<TacticalCombatEventDto> = {}): TacticalCombatEventDto => ({
  kind: 'Skill', actorId: 'hero', actorName: 'Héros', targetId: 'target',
  skillKey: 'action.basic.attack', skillName: 'Attaque', impacts: [target()], ...changes,
});

describe('native attack weapon signatures', () => {
  it.each(['fist', 'claw', 'sword', 'staff', 'sceptre', 'grimoire', 'magic'] as const)(
    'reads the actual server visual family for %s without changing the existing basic timing', (variant) => {
      expect(nativeStrikeArt(cast({ visual: variant }))).toEqual({ variant, contacts: ['target'] });
      expect(motionTiming(variant, false)).toEqual({ durationMs: 640, contactMs: 346 });
    },
  );

  it.each([{ missed: true }, { dodged: true }, { effectiveness: 'Immune' }] as const)(
    'still draws the attempt but never adds a contact burst for %j', flags => {
      expect(nativeStrikeArt(cast({ visual: 'fist', impacts: [target(flags)] })))
        .toEqual({ variant: 'fist', contacts: [] });
    },
  );

  it('draws contact with guard and leaves leap, guard, and technique traces untouched', () => {
    expect(nativeStrikeArt(cast({ visual: 'sword', impacts: [target({ vitalityDelta: 0, guardAbsorbed: 7 })] }))?.contacts)
      .toEqual(['target']);
    expect(nativeStrikeArt(cast({ visual: 'leap' }))).toBeUndefined();
    expect(nativeStrikeArt(cast({ skillKey: 'action.basic.guard', visual: 'guard' }))).toBeUndefined();
    expect(nativeStrikeArt(cast({ skillKey: 'skill.hall.plateau.service', visual: 'staff' }))).toBeUndefined();
  });
});
