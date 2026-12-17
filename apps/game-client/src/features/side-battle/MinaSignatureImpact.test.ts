// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import MinaSignatureImpact from './MinaSignatureImpact.vue';
import { minaEchoSkillKey, minaGoldSkillKey, minaSignatureImpact } from './minaSignatureImpact';
import type { CombatantStatusEffectDto, TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';

const far = { x: 74, groundX: 73, y: 29, feet: 43, fxScale: .8 };
const near = { x: 21, groundX: 22, y: 52, feet: 81, fxScale: 1.15 };
const event = (skillKey: string): TacticalCombatEventDto => ({ kind: 'Skill', actorId: 'mina', actorName: 'Mina', targetId: 'foe',
  skillKey, skillName: 'Compétence', impacts: [] });
const result = (key?: string, combatantId = 'foe'): TacticalImpactDto => ({ combatantId,
  vitalityDelta: 0, defeated: false, missed: false, appliedEffects: key ? [{ key, name: key, kind: 'Buff' }] : [] });

describe('Mina signature presentation', () => {
  it('only arms the miniature for a confirmed placement, never for a periodic trace or unrelated hit', () => {
    expect(minaSignatureImpact(event(minaEchoSkillKey), result('mina.miniature'))).toBe('echo-armed');
    expect(minaSignatureImpact(event(minaEchoSkillKey), result('mina.miniature.trace'))).toBeUndefined();
    expect(minaSignatureImpact({ ...event(minaEchoSkillKey), kind: 'Tick' }, result('mina.miniature'))).toBeUndefined();
    expect(minaSignatureImpact(event(minaEchoSkillKey), { ...result(), vitalityDelta: 9 })).toBeUndefined();
  });

  it('uses the confirmed gold status, not HP delta, external target or its apparent side', () => {
    const cast = event(minaGoldSkillKey);
    expect(minaSignatureImpact(cast, result('mina.gold.heal', 'full-health'))).toBe('gold-heal');
    expect(minaSignatureImpact(cast, result('mina.gold.damage'))).toBe('gold-damage');
    expect(minaSignatureImpact(cast, result('mina.gold.guard', 'mina'))).toBe('gold-guard');
    expect(minaSignatureImpact(cast, result('mina.gold.guard'))).toBeUndefined();
    expect(minaSignatureImpact(cast, { ...result(), dodged: true })).toBeUndefined();
    expect(minaSignatureImpact(cast, { ...result(), vitalityDelta: -30 })).toBeUndefined();
  });

  it('shows a stacking gold recast even when only the periodic magnitude changes', () => {
    const gold = (magnitude: number): CombatantStatusEffectDto => ({ key: 'mina.gold.damage', displayName: 'Sillage d’or',
      kind: 'DamageOverTime', stat: 'None', magnitude, stacks: 1, isMagnitudePercentOfBaseStat: false, perTickAmount: magnitude,
      ticksRemaining: null, isPermanent: true });
    const cast = event(minaGoldSkillKey);
    const stacked = { ...result(), periodicEffectsBefore: [gold(2)], periodicEffectsAfter: [gold(4)] };
    expect(minaSignatureImpact(cast, stacked)).toBe('gold-damage');
    expect(minaSignatureImpact(cast, { ...stacked, periodicEffectsAfter: [gold(2)] })).toBeUndefined();
    expect(minaSignatureImpact(cast, { ...stacked, periodicEffectsAfter: [] })).toBeUndefined();
  });

  it('puts a small watchful silhouette by the target’s feet with at most three sparks', () => {
    const view = mount(MinaSignatureImpact, { props: { point: far, variant: 'echo-armed', animated: true, duration: 950 } });
    expect(view.get('.echo-eye').exists()).toBe(true);
    expect(view.get('.echo-pulse ellipse').exists()).toBe(true);
    expect(view.findAll('.signature-seed')).toHaveLength(3);
    expect(view.attributes('style')).toContain('--mina-x: 75.56%;');
    expect(view.attributes('style')).toContain('--mina-feet: 43%;');
    expect(view.attributes('style')).toContain('--mina-depth: 0.8;');
    expect(view.attributes('style')).toContain('--mina-span: 950ms;');
    expect(view.attributes('aria-hidden')).toBe('true');
    expect(view.classes()).toContain('animated');
    view.unmount();
  });

  it.each([
    ['gold-heal', '.heal-form', '.gold-petal'],
    ['gold-damage', '.damage-form', '.gold-thorn'],
    ['gold-guard', '.guard-form', '.ward-front'],
  ] as const)('shows a distinct static %s silhouette and projected ground', (variant, form, detail) => {
    const view = mount(MinaSignatureImpact, { props: { point: near, variant, animated: false, duration: 920 } });
    expect(view.get(`${form} ${detail}`).exists()).toBe(true);
    expect(view.get('.floor-mark').exists()).toBe(true);
    expect(view.findAll('.gold-form')).toHaveLength(1);
    expect(view.find('.echo-eye').exists()).toBe(false);
    expect(view.findAll('.signature-seed')).toHaveLength(6);
    expect(view.attributes('style')).toContain('--mina-x: 22%;');
    expect(view.attributes('style')).toContain('--mina-feet: 81%;');
    expect(view.classes()).not.toContain('animated');
    view.unmount();
  });
});
