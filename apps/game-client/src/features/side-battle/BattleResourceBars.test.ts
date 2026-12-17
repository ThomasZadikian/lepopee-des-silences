// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import BattleResourceBars from './BattleResourceBars.vue';
import type { Fighter } from './battle';

const mina: Fighter = { id:'mina', name:'Mina', side:'ally', figure:'mina', rank:'front',
  hp:58, maxHp:100, guard:10, mana:81, maxMana:110 };

describe('jauges du combat', () => {
  it('superpose la garde à hauteur de son pourcentage des PV max, pas des PV restants', async () => {
    const view = mount(BattleResourceBars, { props:{fighter:mina} });
    expect(view.get('[data-guard-overlay]').attributes('style')).toContain('width: 10%');
    expect(view.get('[data-guard-overlay]').attributes('aria-label')).toBe('Garde : 10 points');
    expect(view.text()).toContain('58 PV');
    expect(view.text()).toContain('81/110 mana');
    expect(view.text()).not.toContain('10 garde');
    await view.setProps({ fighter:{...mina, guard:150} });
    expect(view.get('[data-guard-overlay]').attributes('style')).toContain('width: 100%');
    expect(view.get('[data-guard-overlay]').attributes('aria-label')).toBe('Garde : 150 points');
    await view.setProps({ fighter:{...mina, guard:0} });
    expect(view.find('[data-guard-overlay]').exists()).toBe(false);
  });

  it('ne révèle ni PV, ni garde, ni mana si la fiche est masquée', () => {
    const view = mount(BattleResourceBars,{props:{fighter:{...mina,side:'enemy',obscuredDossier:true}}});
    expect(view.text()).toBe('??? PV');
    expect(view.find('meter').exists()).toBe(false);
    expect(view.find('[data-guard-overlay]').exists()).toBe(false);
  });
});
