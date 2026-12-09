// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import type { CombatantStatusEffectDto } from '../combat/types/combatContracts';
import BattleConditionStrip from './BattleConditionStrip.vue';

const poison: CombatantStatusEffectDto = {
  key: 'poison', displayName: 'Poison', kind: 'DamageOverTime', stat: 'None', magnitude: 7,
  stacks: 2, perTickAmount: 5, signedPerTickAmount: -5, isMagnitudePercentOfBaseStat: false,
  ticksRemaining: 3, isPermanent: false, tickIntervalTurns: 1, nextTickInTurns: 1,
  sources: [{ actionName: 'Morsure', casterName: 'Vipère' }, { actionName: 'Piqûre', casterName: null }],
};
const regeneration: CombatantStatusEffectDto = {
  ...poison, key: 'regen', displayName: 'Régénération', kind: 'HealOverTime', stacks: 1, signedPerTickAmount: 5,
  tickIntervalTurns: 2, nextTickInTurns: 2, sources: [],
};

describe('active periodic effects on combat frames', () => {
  it('distinguishes signed DoT and HoT amounts without relying on color', () => {
    const view = mount(BattleConditionStrip, { props: { side: 'left', effects: [poison, regeneration] } });
    expect(view.get('.battle-conditions').attributes('data-edge')).toBe('left');
    expect(view.findAll('button').map(button => button.get('.condition-value').text())).toEqual(['◆ −5', '✚ +5']);
    expect(view.find('[role=tooltip]').exists()).toBe(false);
  });

  it('shows the remaining duration separately from damage, modifiers and stacks', async () => {
    const frenzy: CombatantStatusEffectDto = {
      ...poison, key: 'talent.porteur.frenesie', displayName: 'En frénésie', kind: 'StatModifier',
      stat: 'None', magnitude: 25, stacks: 1, ticksRemaining: 5001,
    };
    const silence: CombatantStatusEffectDto = {
      ...frenzy, key: 'silence', displayName: 'Silence', kind: 'Silence', ticksRemaining: 7500,
    };
    const indefinite = { ...silence, key: 'unknown', ticksRemaining: null };
    const permanent = { ...silence, key: 'permanent', isPermanent: true };
    const view = mount(BattleConditionStrip, { props: {
      side: 'left', effects: [frenzy, silence, poison, indefinite, permanent],
    } });
    const countdowns = () => view.findAll('.condition-countdown').map(badge => badge.text());
    expect(countdowns()).toEqual(['2 t', '3 t', '1 t']);
    expect(view.get('.condition-badge').attributes('aria-label')).toContain('2 activations restantes');
    expect(view.get('.condition-badge').text()).toContain('+25 %');
    await view.setProps({ effects: [{ ...frenzy, ticksRemaining: 2501 }, silence] });
    expect(countdowns()).toEqual(['1 t', '3 t']);
    await view.setProps({ effects: [{ ...frenzy, ticksRemaining: 1 }, silence] });
    expect(countdowns()).toEqual(['1 t', '3 t']);
    await view.setProps({ effects: [silence] });
    expect(countdowns()).toEqual(['3 t']);
  });

  it('shows all known stacked origins and exact cadence on hover', async () => {
    const view = mount(BattleConditionStrip, { props: { side: 'center', effects: [poison] } });
    await view.get('.condition').trigger('pointerenter');
    const tip = view.get('[role=tooltip]');
    expect(tip.text()).toContain('Poison ×2');
    expect(tip.text()).toContain('−5 PV par tour');
    expect(tip.text()).toContain('À la prochaine activation de la cible');
    expect(tip.findAll('.condition-source').map(source => source.text())).toEqual(['Morsure · par Vipère', 'Piqûre']);
    await view.get('.battle-conditions').trigger('pointerleave');
    expect(view.find('[role=tooltip]').exists()).toBe(false);
  });

  it('shows truthful alternate cadence and allows dismissal from the keyboard', async () => {
    const view = mount(BattleConditionStrip, { props: { side: 'right', effects: [regeneration] } });
    const badge = view.get('button');
    await badge.trigger('focus');
    const tip = view.get('[role=tooltip]');
    expect(badge.attributes('aria-describedby')).toBe(tip.attributes('id'));
    expect(tip.text()).toContain('+5 PV tous les 2 tours');
    expect(tip.text()).toContain('Dans 2 activations de la cible');
    expect(tip.text()).toContain('Origine non renseignée');
    await badge.trigger('keydown', { key: 'Escape' });
    expect(view.find('[role=tooltip]').exists()).toBe(false);
  });
  it('distinguishes buffs and debuffs with a signed stat, duration and known origin', async () => {
    const boost: CombatantStatusEffectDto = {
      ...poison, key: 'atk', displayName: 'Autorité', kind: 'StatModifier', stat: 'AttackPower', stacks: 1,
      magnitude: 18, isMagnitudePercentOfBaseStat: true, ticksRemaining: 5000,
      sources: [{ actionName: 'Discours du Hall', casterName: 'Majordome' }],
    };
    const silence: CombatantStatusEffectDto = {
      ...boost, key: 'silence', displayName: 'Silence', kind: 'Silence', stat: 'None', magnitude: 0,
    };
    const cost: CombatantStatusEffectDto = { ...boost, key: 'cost', stat: 'SkillCostReductionPercent', magnitude: -10 };
    const effects = [boost, silence, cost];
    const view = mount(BattleConditionStrip, { props: { side: 'center', effects } });
    expect(view.findAll('.condition').map(row => row.attributes('data-tone'))).toEqual(['buff', 'debuff', 'buff']);
    await view.findAll('button')[0]!.trigger('focus');
    const tip = view.get('[role=tooltip]').text();
    expect(tip).toContain('Attaque : +18%');
    expect(tip).toContain('2 tours restants');
    expect(tip).toContain('Discours du Hall · par Majordome');
    expect(tip).not.toContain('PV');
  });

  it('shows Hyper attentif in evasion points and Garde solidaire in reduced damage for two activations', async () => {
    const boost: CombatantStatusEffectDto = {
      ...poison, key: 'talent.porteur.bond.hyper-attentif', displayName: 'Hyper attentif', kind: 'StatModifier',
      stat: 'Evasion', magnitude: 10, stacks: 1, isMagnitudePercentOfBaseStat: false, ticksRemaining: 2501,
    };
    const solidarity: CombatantStatusEffectDto = {
      ...boost, key: 'talent.porteur.garde-solidaire', displayName: 'Garde solidaire',
      stat: 'IncomingDamageReductionPercent', magnitude: 25, ticksRemaining: 5001,
    };
    const view = mount(BattleConditionStrip, { props: { side: 'left', effects: [boost, solidarity] } });
    expect(view.findAll('button').map(button => button.get('.condition-value').text())).toEqual(['↑ +10 pts', '↑ −25 %']);
    await view.findAll('button')[0]!.trigger('focus');
    expect(view.get('[role=tooltip]').text()).toContain('Évasion : +10 pts');
    expect(view.get('[role=tooltip]').text()).toContain('Jusqu’à la fin de sa prochaine activation');
    await view.findAll('button')[1]!.trigger('focus');
    expect(view.get('[role=tooltip]').text()).toContain('Dégâts subis : −25 %');
    expect(view.get('[role=tooltip]').text()).toContain('2 activations restantes');
  });

  it('describes the real cumulative Déchaîné effects, both Frénésie multipliers and all of Dernier rempart', async () => {
    const buff: CombatantStatusEffectDto = {
      ...poison, key: 'talent.porteur.dechaine', displayName: 'Déchaîné', kind: 'StatModifier',
      stat: 'Speed', magnitude: 2, stacks: 3, isMagnitudePercentOfBaseStat: true, ticksRemaining: 5001,
    };
    const frenzy: CombatantStatusEffectDto = {
      ...buff, key: 'talent.porteur.frenesie', displayName: 'En frénésie', stat: 'None', magnitude: 25, stacks: 1,
    };
    const rempart: CombatantStatusEffectDto = {
      ...buff, key: 'talent.porteur.dernier-rempart', displayName: 'Dernier rempart',
      stat: 'IncomingDamageReductionPercent', magnitude: 20, stacks: 1, ticksRemaining: 12501,
    };
    const view = mount(BattleConditionStrip, { props: { side: 'left', effects: [buff, frenzy, rempart] } });
    expect(view.findAll('button').map(button => button.get('.condition-value').text())).toEqual(['↑ +6 %', '↑ +25 %', '↑ −20 %']);
    await view.findAll('button')[0]!.trigger('focus');
    expect(view.get('[role=tooltip]').text()).toContain('Dégâts infligés et vitesse de base : +6 % chacun (2 % par application)');
    await view.findAll('button')[1]!.trigger('focus');
    expect(view.get('[role=tooltip]').text()).toContain('Dégâts subis : +12,5 %');
    expect(view.get('[role=tooltip]').text()).toContain('2 activations restantes');
    await view.findAll('button')[2]!.trigger('focus');
    expect(view.get('[role=tooltip]').text()).toContain('PV maximum et défenses physique et magique de base : +25 %');
    expect(view.get('[role=tooltip]').text()).toContain('5 activations restantes');
  });

});
