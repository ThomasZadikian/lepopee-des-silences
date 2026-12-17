import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { plateauArtFor, trayDepth, trayFlight } from './plateauSignature';

const hit = (combatantId: string, changes: Partial<TacticalImpactDto> = {}): TacticalImpactDto =>
  ({ combatantId, defeated: false, missed: false, vitalityDelta: 12, ...changes });
const cast = (id: string, changes: Partial<TacticalCombatEventDto> = {}): TacticalCombatEventDto => ({
  kind: 'Skill', actorId: 'waiter', actorName: 'Porteur de Plateau', targetId: 'hero1',
  skillKey: `skill.hall.plateau.${id}`, skillName: id, impacts: [hit('hero1')], ...changes,
});
const a = { x: 25, groundX: 26, y: 38, feet: 50, fxScale: .7 };
const b = { x: 75, groundX: 76, y: 40, feet: 65, fxScale: 1.25 };

describe('Porteur de Plateau signatures', () => {
  it('lets the tray fly on a miss without declaring a local contact', () => {
    expect(plateauArtFor(cast('service', { impacts: [hit('hero1', { missed: true })] })))
      .toEqual({ variant: 'service', primaryId: 'hero1', contactIds: [] });
  });

  it('uses the intended secondary target, never a body that was only sharing damage', () => {
    expect(plateauArtFor(cast('grand-service', {
      threatenedTargetIds: ['hero1', 'hero2'],
      impacts: [hit('hero1', { dodged: true }), hit('guard-sharing'), hit('hero2', { vitalityDelta: 0, guardAbsorbed: 7 })],
    }))).toEqual({ variant: 'grand', primaryId: 'hero1', secondaryId: 'hero2', contactIds: ['guard-sharing', 'hero2'] });
    expect(plateauArtFor(cast('grand-service', {
      impacts: [hit('hero1'), hit('guard-sharing')],
    }))?.secondaryId).toBeUndefined();
  });

  it('holds a defensive tray on the caster without inventing a rank or target', () => {
    expect(plateauArtFor(cast('step', { targetId: 'waiter', impacts: [] })))
      .toEqual({ variant: 'step', primaryId: 'waiter', contactIds: [] });
  });

  it('connects actual anchors with a stronger arc only on a real rebound', () => {
    const direct = trayFlight(a, b), ricochet = trayFlight(a, b, true);
    expect(direct.stops[0]).toEqual(direct.from);
    expect(direct.stops.at(-1)).toEqual(direct.to);
    expect(ricochet.stops[2]!.y).toBeLessThan(direct.stops[2]!.y);
    expect(trayDepth(a)).toBeLessThan(trayDepth(b));
  });
});
