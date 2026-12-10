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

  it('keeps the seal on the floor, without hiding unrelated Sentinel statuses', () => {
    const pending: CombatantStatusEffectDto = {
      ...poison, key: 'hall.sentinel.seal.pending', displayName: 'Dernière Porte', kind: 'StatModifier',
      stat: 'None', magnitude: 3, isPermanent: true, ticksRemaining: null,
    };
    const pressure = { ...pending, key: 'hall.sentinel.sommation.pressure', displayName: 'Sommation', magnitude: 1 };
    const view = mount(BattleConditionStrip, { props: { side: 'left', effects: [pending, pressure] } });
    expect(view.findAll('.condition-badge')).toHaveLength(1);
    expect(view.get('.condition-badge').attributes('aria-label')).toContain('Sommation');
    expect(view.text()).not.toContain('Dernière Porte');
    view.unmount();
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
    expect(view.get('.condition-badge').attributes('aria-label')).toContain('2 tours restants');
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
    expect(tip.text()).toContain('Au prochain tour de la cible');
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
    expect(tip.text()).toContain('Dans 2 tours de la cible');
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
    const cost: CombatantStatusEffectDto = { ...boost, key: 'cost', stat: 'SkillCostReductionPercent', magnitude: 10 };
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
    expect(view.get('[role=tooltip]').text()).toContain('Jusqu’à la fin de son prochain tour');
    await view.findAll('button')[1]!.trigger('focus');
    expect(view.get('[role=tooltip]').text()).toContain('Dégâts subis : −25 %');
    expect(view.get('[role=tooltip]').text()).toContain('2 tours restants');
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
    expect(view.get('[role=tooltip]').text()).toContain('2 tours restants');
    await view.findAll('button')[2]!.trigger('focus');
    expect(view.get('[role=tooltip]').text()).toContain('PV maximum et défenses physique et magique de base : +25 %');
    expect(view.get('[role=tooltip]').text()).toContain('5 tours restants');
  });

  it('uses the server’s signed values and units for every modified property', async () => {
    const mixed: CombatantStatusEffectDto = {
      ...poison, key: 'mixed', displayName: 'Élan dangereux', kind: 'StatModifier', stat: 'None', magnitude: 1,
      polarity: 'Mixed', sources: [{ actionName: 'Rafale', casterName: 'Le Porteur' }],
      detail: 'Actif tant que son armure tient.',
      modifiers: [
        { label: 'Dégâts infligés', value: 25, unit: 'Percent' },
        { label: 'Dégâts subis', value: 12.5, unit: 'Percent' },
        { label: 'Chance de critique', value: -7, unit: 'PercentagePoints' },
        { label: 'Défense physique', value: -2, unit: 'Flat' },
      ],
    };
    const view = mount(BattleConditionStrip, { props: { side: 'left', effects: [mixed] } });
    expect(view.get('.condition').attributes('data-tone')).toBe('state');
    await view.get('button').trigger('focus');
    const tip = view.get('[role=tooltip]').text();
    expect(tip).toContain('Dégâts infligés : +25 %');
    expect(tip).toContain('Dégâts subis : +12,5 %');
    expect(tip).toContain('Chance de critique : −7 pts');
    expect(tip).toContain('Défense physique : −2');
    expect(tip).not.toContain('Défense physique : −2 %');
    expect(tip).toContain('Actif tant que son armure tient.');
    expect(tip).toContain('Rafale · par Le Porteur');
    expect(tip).not.toContain('Modification de statistique');
  });

  it('keeps eight periodic effects in only two badges with amounts, sources and cadences separated', async () => {
    const effects = [
      poison, { ...poison, key: 'burn', displayName: 'Brûlure', signedPerTickAmount: -8,
        tickIntervalTurns: 3, nextTickInTurns: 3, sources: [{ actionName: 'Lanterne', casterName: 'Le Veilleur' }] },
      ...Array.from({ length: 3 }, (_, i) => ({ ...poison, key: `poison-${i}`, displayName: `Poison ${i + 2}` })),
      ...Array.from({ length: 3 }, (_, i) => ({ ...regeneration, key: `regen-${i}`, displayName: `Régénération ${i + 1}` })),
    ];
    const view = mount(BattleConditionStrip, { props: { side: 'right', effects } });
    const buttons = view.findAll('button');
    expect(buttons.map(button => button.get('.condition-value').text())).toEqual(['◆ ×5', '✚ ×3']);
    expect(buttons.map(button => button.attributes('aria-label'))).toEqual([
      'Dégâts continus · 5 effets actifs', 'Soins continus · 3 effets actifs',
    ]);
    await view.findAll('.condition')[0]!.trigger('pointerenter');
    let tip = view.get('[role=tooltip]');
    expect(tip.findAll('.condition-detail')).toHaveLength(5);
    expect(tip.text()).toContain('−5 PV par tour');
    expect(tip.text()).toContain('−8 PV tous les 3 tours');
    expect(tip.text()).toContain('Dans 3 tours de la cible');
    expect(tip.text()).toContain('Lanterne · par Le Veilleur');
    expect(tip.text()).not.toContain('−13 PV');
    expect(tip.text()).not.toContain('Régénération');
    await buttons[1]!.trigger('click');
    await view.get('.battle-conditions').trigger('pointerleave');
    tip = view.get('[role=tooltip]');
    expect(tip.findAll('.condition-detail')).toHaveLength(3);
    expect(tip.text()).toContain('+5 PV tous les 2 tours');
    expect(tip.text()).not.toContain('Poison');
    expect(tip.text()).not.toContain('+15 PV');
    await buttons[1]!.trigger('keydown', { key: 'Escape' });
    expect(view.find('[role=tooltip]').exists()).toBe(false);
  });

  it('lets a long grouped tooltip be scrolled with keyboard focus and closes it from an outside tap', async () => {
    const second = { ...poison, key: 'second', displayName: 'Deuxième poison' };
    const view = mount(BattleConditionStrip, { attachTo: document.body, props: { side: 'left', effects: [poison, second] } });
    try {
      const button = view.get('button');
      (button.element as HTMLElement).focus();
      await button.trigger('focus');
      const tip = view.get('[role=tooltip]');
      expect(tip.attributes('tabindex')).toBe('0');
      (tip.element as HTMLElement).focus();
      await tip.trigger('focusin');
      expect(view.find('[role=tooltip]').exists()).toBe(true);
      await button.trigger('click');
      document.body.dispatchEvent(new Event('pointerdown', { bubbles: true }));
      await view.vm.$nextTick();
      expect(view.find('[role=tooltip]').exists()).toBe(false);
    } finally {
      view.unmount();
    }
  });

  it('does not present a raw technical marker as a +1 buff', async () => {
    const marker: CombatantStatusEffectDto = {
      ...poison, key: 'watcher.test-marker', displayName: 'Regard marqué', kind: 'StatModifier', stat: 'None',
      magnitude: 1, stacks: 1, tickIntervalTurns: null, nextTickInTurns: null, sources: [],
    };
    const view = mount(BattleConditionStrip, { props: { side: 'left', effects: [marker] } });
    expect(view.get('.condition').attributes('data-tone')).toBe('state');
    expect(view.get('.condition-value').text()).toBe('•');
    await view.get('button').trigger('focus');
    expect(view.get('[role=tooltip]').text()).toContain('Regard marqué');
    expect(view.get('[role=tooltip]').text()).not.toContain('+1');
  });

});
