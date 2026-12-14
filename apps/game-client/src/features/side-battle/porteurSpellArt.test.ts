import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { porteurMotionArt } from './porteurSpellArt';

const impact = (id: string, changes: Partial<TacticalImpactDto> = {}): TacticalImpactDto =>
  ({ combatantId: id, defeated: false, missed: false, vitalityDelta: 12, ...changes });
const event = (changes: Partial<TacticalCombatEventDto>): TacticalCombatEventDto =>
  ({ kind: 'Skill', actorId: 'porteur', actorName: 'Le Porteur', targetId: 'enemy1', impacts: [impact('enemy1')], ...changes });

describe('presentation of Porteur’s attacks', () => {
  it('distinguishes a passive Bond from the wider rank attack and from other leaping abilities', () => {
    expect(porteurMotionArt(event({ visual: 'leap', skillKey: 'skill.basic.strike' })))
      .toEqual({ variant: 'bond', contactIds: ['enemy1'] });
    expect(porteurMotionArt(event({ visual: 'leap', skillKey: 'boss.rotation' }))).toBeUndefined();
    expect(porteurMotionArt(event({ visual: 'leap', skillKey: 'skill.porteur.bond',
      impacts: [impact('enemy1'), impact('enemy2'), impact('enemy2'), impact('enemy3', { dodged: true }),
        impact('enemy4', { vitalityDelta: 0, guardAbsorbed: 7 }), impact('porteur')] })))
      .toEqual({ variant: 'rank-bond', contactIds: ['enemy1', 'enemy2', 'enemy4'] });
  });

  it('plays only the recorded Rafale beat and never shows a slash as a confirmed hit on immunity', () => {
    expect(porteurMotionArt(event({ skillKey: 'skill.porteur.rafale' }), 1))
      .toEqual({ variant: 'rafale', beat: 1, contactIds: ['enemy1'] });
    expect(porteurMotionArt(event({ skillKey: 'skill.porteur.rafale',
      impacts: [impact('enemy1', { vitalityDelta: 0, effectiveness: 'Immune' })] }), 2))
      .toEqual({ variant: 'rafale', beat: 2, contactIds: [] });
  });
});
