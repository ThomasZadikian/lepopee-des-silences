import { describe, expect, it } from 'vitest';
import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { paintBattleBeat, paintedPlacement, type PaintedBeat } from './paintedFxTracks';
import { paintedModule } from './paintedFxCatalog';
import { planTrayRebound, trayFlightPlacement } from './paintedTrayFlight';
import { plateauArtFor } from './plateauSignature';

const hit = (combatantId: string, extra?: Partial<TacticalImpactDto>): TacticalImpactDto =>
  ({ combatantId, vitalityDelta: 12, missed: false, defeated: false, ...extra });
const event: TacticalCombatEventDto = {
  kind: 'Skill', actorId: 'waiter', actorName: 'Porteur de Plateau', targetId: 'p',
  skillKey: 'skill.hall.plateau.grand-service', skillName: 'Grand service',
  threatenedTargetIds: ['p', 'mina'],
  impacts: [hit('p'), hit('guard', { sharedProtectionFor: ['p'] }), hit('mina')],
};
const from = { x: 78, y: 29, feet: 50, groundX: 78 }, to = { x: 35, y: 41, feet: 57, groundX: 35 };

describe('service du Porteur de Plateau', () => {
  it('shares the first throw and its hit without adding a bounce for Service rapide', () => {
    const single = { ...event, skillKey: 'skill.hall.plateau.service' };
    const tracks = (action: TacticalCombatEventDto, targetId: string) => paintBattleBeat({
      id: 1, start: 0, event: action, impact: { targetId, step: 0, at: 420 },
      pose: { actor: 'waiter', target: 'p', action: 'enemy', message: '', plateauArt: plateauArtFor(action) },
    }, [], [], true);
    expect(tracks(single, 'p')).toEqual(tracks(event, 'p'));
    expect(tracks(single, 'mina').some(track => track.contact)).toBe(false);
    expect(plateauArtFor(single)?.contactIds).toEqual(['p']);
    expect(planTrayRebound(single, ['p', 'mina'], 0, 420, () => 900)).toBeUndefined();
  });

  it('uses the existing read holds and completes before the actual intended secondary instead of bouncing to a protector', () => {
    const plan = planTrayRebound(event, ['p', 'guard', 'mina'], 0, 1000, () => 900);
    expect(plan).toEqual({ from: 'p', to: 'mina', start: 2370, delay: 1370, duration: 430, shorten: false });
    expect(planTrayRebound(event, ['p', 'guard', 'mina'], 1, 1000, () => 900)).toBeUndefined();
    expect(planTrayRebound(event, ['mina', 'p'], 1, 1000, () => 900)).toBeUndefined();
    expect(planTrayRebound({ ...event, threatenedTargetIds: ['p', 'guard'] }, ['p', 'guard'], 0, 1000, () => 900)).toBeUndefined();
  });

  it('does not simulate a physical bounce if the first target avoids it, and does not fake second contact on a miss', () => {
    expect(planTrayRebound({ ...event, impacts: [hit('p', { dodged: true }), hit('mina')] },
      ['p', 'mina'], 0, 1000, () => 900)).toBeUndefined();
    expect(planTrayRebound({ ...event, impacts: [hit('p', { vitalityDelta: 0, guardAbsorbed: 7 }), hit('mina', { missed: true })] },
      ['p', 'mina'], 0, 1000, () => 900)?.shorten).toBe(true);
  });

  it('paints a moving curved sweep behind the tray with an exact endpoint at the hit and a shorter miss', () => {
    const first = trayFlightPlacement('throw', from, to, 1000, 600, 0, false, true)!;
    const middle = trayFlightPlacement('throw', from, to, 1000, 600, .5, false, true)!;
    const last = trayFlightPlacement('throw', from, to, 1000, 600, 1, false, true)!;
    const sweep = trayFlightPlacement('throw-sweep', from, to, 1000, 600, .5, false, true)!;
    const miss = trayFlightPlacement('rebound', from, to, 1000, 600, 1, true, true)!;
    expect(first.x).toBe(780);
    expect(last.x).toBe(350);
    expect(middle.y).toBeLessThan((first.y + last.y) / 2);
    expect(sweep.x).toBeGreaterThan(middle.x);
    expect(sweep.w).toBeLessThan(Math.abs(first.x - last.x) / 2);
    expect(miss.x).toBeGreaterThan(last.x);
    expect(trayFlightPlacement('rebound-sweep', from, to, 1000, 600, .65, false, false)).toBeUndefined();
  });

  it('layers a physical departure and preserves the existing impact after one authored rebound cast', () => {
    const pose: PaintedBeat['pose'] = {
      actor: 'waiter', target: 'p', action: 'enemy', message: '', plateauArt: plateauArtFor(event),
      timing: { durationMs: 760, contactMs: 420 },
    };
    const beat = { id: 1, event, pose, start: 0 };
    const initial = paintBattleBeat(beat, [], [], true);
    expect(initial.filter(track => track.trayTravel).map(track => track.trayTravel)).toEqual(['throw-sweep','throw']);
    const rebound = planTrayRebound(event, ['p', 'mina'], 0, 420, () => 900)!;
    const during = paintBattleBeat({ ...beat, trayRebound: rebound, impact: { targetId: 'p', step: 0, at: 420 } }, [], [], true);
    const flight = during.find(track => track.trayTravel === 'rebound')!;
    expect(flight).toMatchObject({ source: 'p', target: 'mina', start: 890, duration: 430 });
    const waiting = paintedPlacement(flight, paintedModule('tray')!, { p: from, mina: to }, 1000, 600, 0);
    expect(waiting?.opacity).toBe(0);
    const contact = paintBattleBeat({ ...beat, trayRebound: rebound, impact: { targetId: 'mina', step: 1, at: 1320 } }, [], [], true);
    expect(contact.some(track => track.module === 'hit' && track.contact && track.start === 1320)).toBe(true);
    expect(contact.some(track => track.module === 'ricochet' && track.phase === 'impact')).toBe(false);
  });
});
