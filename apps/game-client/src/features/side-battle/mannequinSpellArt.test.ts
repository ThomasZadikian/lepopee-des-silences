import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { mannequinSpellArt } from './mannequinSpellArt';

const impact = (combatantId: string, changes: Partial<TacticalImpactDto> = {}): TacticalImpactDto =>
  ({ combatantId, defeated: false, missed: false, vitalityDelta: 12, ...changes });
const cast = (id: string, changes: Partial<TacticalCombatEventDto> = {}): TacticalCombatEventDto => ({
  kind: 'Skill', actorId: 'boss', actorName: 'Grand mannequin', targetId: 'hero1',
  skillKey: `skill.training.boss.${id}`, skillName: id, impacts: [impact('hero1')], ...changes,
});

describe('Grand Mannequin replay artwork', () => {
  it('distinguishes massive wood strikes, sweeps and the existing entrance/quake', () => {
    expect(mannequinSpellArt(cast('strike'))?.variant).toBe('wood-strike');
    expect(mannequinSpellArt(cast('sweep'))?.variant).toBe('wood-sweep');
    expect(mannequinSpellArt(cast('tremor', { visual: 'quake' }))).toBeUndefined();
    expect(mannequinSpellArt(cast('entrance', { visual: 'quake' }))).toBeUndefined();
  });

  it.each([['spin', 0], ['spin-hit', 1], ['spin-last', 2]] as const)(
    'takes the %s rotation beat from the server and excludes missed, dodged and immune targets', (visual, beat) => {
      expect(mannequinSpellArt(cast('rotation', { visual, impacts: [impact('dodged', { dodged: true }),
        impact('absorbed', { vitalityDelta: 0, guardAbsorbed: 7 }), impact('immune', { effectiveness: 'Immune' }),
        impact('missed', { missed: true }), impact('boss')] })))
        .toEqual({ variant: 'rotation', beat, contacts: ['absorbed'] });
    },
  );

  it('places the slow mark only on the documented recipient, not every target of the spinning pose', () => {
    expect(mannequinSpellArt(cast('rotation.slow', { visual: 'magic',
      impacts: [impact('front', { vitalityDelta: 0,
        appliedEffects: [{ key: 'training.boss.rotation.slow', name: 'Ralentissement', kind: 'StatModifier' }] }),
        impact('other', { vitalityDelta: 0 })] })))
      .toEqual({ variant: 'rotation-slow', beat: 0, contacts: ['front'] });
  });
});
