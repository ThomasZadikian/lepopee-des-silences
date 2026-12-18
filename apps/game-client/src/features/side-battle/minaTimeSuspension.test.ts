// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it, vi } from 'vitest';
import type { CombatantStatusEffectDto, TacticalCombatEventDto } from '../combat/types/combatContracts';
import type { Fighter } from './battle';
import { paintedModule } from './paintedFxCatalog';
import { paintBattleBeat } from './paintedFxTracks';
import { createSuspensionClock, isTimeSuspended, thawedByReplay, timeSuspensionGeometry } from './minaTimeSuspension';
import MinaSuspendedTargets from './MinaSuspendedTargets.vue';
import MinaTimeSuspension from './MinaTimeSuspension.vue';

const stop = (kind: CombatantStatusEffectDto['kind']): CombatantStatusEffectDto => ({
  key:'mina.world.stop', kind, displayName:'', stat:'', magnitude:0, stacks:1, ticksRemaining:1,
  isPermanent:false, isMagnitudePercentOfBaseStat:false, perTickAmount:0,
});
const fighter = (id: string, kind?: CombatantStatusEffectDto['kind'], hp = 90): Fighter => ({
  id, side: id === 'mina' ? 'ally' : 'enemy', hp, maxHp:90, name:id, rank:'middle', figure:id,
  ...(kind && { otherEffects:[stop(kind)] }),
});
const a = { x: 22, groundX: 24, y: 29, feet: 50, width: 7, fxScale: .9 };
const b = { x: 70, groundX: 71, y: 52, feet: 74, width: 8, fxScale: 1.1 };
const pts = { mina:a, a:b, b, c:b };

describe('Temps dérobé visual handshake', () => {
  it('distinguishes confirmed paralysis from the route-wide range buff, unrelated stun and KO', () => {
    expect(isTimeSuspended(fighter('mina', 'SkillGrant'))).toBe(false);
    expect(isTimeSuspended(fighter('b', 'Stun', 0))).toBe(false);
    expect(isTimeSuspended({ ...fighter('b'), otherEffects:[{...stop('Stun'),key:'other'}] })).toBe(false);
    expect(isTimeSuspended(fighter('a', 'Stun'))).toBe(true);
    expect(thawedByReplay([fighter('a','Stun'),fighter('b','Stun'),fighter('mina','SkillGrant'),fighter('c','Stun')],
      [fighter('a'),fighter('b',undefined,0),fighter('mina')])).toEqual(['a']);
  });
  it('pauses only the confirmed unit’s idle time and resumes without resetting its phase', () => {
    const clock = createSuspensionClock(), active = fighter('a'), held = fighter('a','Stun'), unaffected = fighter('b');
    expect(clock.at(active, 100)).toBe(100);
    expect(clock.at(held, 150)).toBe(150);
    expect(clock.at(held, 450)).toBe(150);
    expect(clock.at(unaffected, 450)).toBe(450);
    expect(clock.at(active, 510)).toBe(150);
    expect(clock.at(active, 550)).toBe(190);
    clock.retain([]);
    expect(clock.at(active, 600)).toBe(600);
  });
  it('uses a centered dial with a low, perspective-scaled ripple, even at depth', () => {
    const far = timeSuspensionGeometry(a), near = timeSuspensionGeometry(b);
    expect(far.x).toBeGreaterThan(a.groundX * 10);
    expect(near.x).toBeLessThan(b.groundX * 10);
    expect(far.floor).toBeGreaterThan(far.y + 90);
    expect(near.floor).toBeGreaterThan(far.floor);
    expect(near.width).toBeGreaterThan(far.width);
    const view = mount(MinaTimeSuspension,{ props:{ point:a, duration:1480, animated:false } });
    expect(view.get('.time-dial').findAll('path.hour-tick')).toHaveLength(12);
    expect(view.find('.clock-floor').exists()).toBe(true);
    expect(view.find('.animated').exists()).toBe(false);
    expect(view.find('img').exists()).toBe(false);
  });
  it('shows local freeze and a single short thaw on sequential replay, even without atlas or motion', async () => {
    vi.useFakeTimers();
    const initial = [fighter('mina','SkillGrant'),fighter('a'),fighter('b'),fighter('c')];
    const view = mount(MinaSuspendedTargets,{ props:{ fighters:initial, points:pts, animated:false } });
    expect(view.find('[data-time-suspension]').exists()).toBe(false);
    await view.setProps({fighters:[initial[0]!,fighter('a','Stun'),fighter('b'),fighter('c')]});
    expect(view.findAll('[data-time-suspension=hold]').map(el=>el.attributes('data-time-target'))).toEqual(['a']);
    await view.setProps({fighters:[initial[0]!,fighter('a','Stun'),fighter('b','Stun'),fighter('c')]});
    expect(view.findAll('[data-time-suspension=hold]').map(el=>el.attributes('data-time-target'))).toEqual(['a','b']);
    await view.setProps({fighters:[fighter('mina'),fighter('a'),fighter('b','Stun'),fighter('c')]});
    expect(view.findAll('[data-time-suspension=thaw]').map(el=>el.attributes('data-time-target'))).toEqual(['a']);
    expect(view.findAll('[data-time-suspension=hold]').map(el=>el.attributes('data-time-target'))).toEqual(['b']);
    await vi.advanceTimersByTimeAsync(421);
    expect(view.find('[data-time-suspension=thaw]').exists()).toBe(false);
    await view.setProps({fighters:[fighter('mina'),fighter('a'),fighter('b',undefined,0),fighter('c')]});
    expect(view.find('[data-time-suspension]').exists()).toBe(false);
    view.unmount();
    vi.useRealTimers();
  });
  it('never pairs a second atlas clock or a generic mistaken release with the authored cues', () => {
    const impact = { combatantId:'b', vitalityDelta:0, defeated:false, missed:false,
      nonVitalityEffectsBefore:[stop('Stun')], nonVitalityEffectsAfter:[] };
    const cast: TacticalCombatEventDto = { kind:'Skill', actorId:'mina', actorName:'Mina',
      skillKey:'skill.mina.the-world', skillName:'Temps dérobé', impacts:[impact] };
    const pose = { actor:'mina', target:'mina', message:'', action:'cover' as const };
    expect(paintedModule('clock')).toBeDefined(); // Atlas pack remains intact for comparison/production.
    expect(paintBattleBeat({ id:1, start:0, event:cast, pose }, [], [], true)).toEqual([]);
    expect(paintBattleBeat({ id:2, start:0, event:{...cast, kind:'Tick', skillKey:null}, pose,
      impact:{targetId:'b', step:0, at:180} }, [], [], true)).toEqual([]);
  });
});
