// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import type { Fighter } from './battle';
import BattleInitiative from './BattleInitiative.vue';

describe('Portraits de la frise de combat', () => {
  it('uses the fixed hero illustration without assigning it to enemies', async () => {
    const fighters = [
      { id: 'm', name: 'Mina', side: 'ally', figure: 'mina' },
      { id: 'g', name: 'Mané', side: 'ally', figure: 'mane-canon' },
      { id: 't', name: 'Thomas', side: 'ally', figure: 'thomas' },
      { id: 'e', name: 'Ennemi', side: 'enemy', figure: 'porteur' },
    ] as Fighter[];
    const view = mount(BattleInitiative, { props: { fighters, roster: fighters, round: 1, activeId: 'm' } });
    expect(view.get('[data-unit="m"] img').attributes('src')).toContain('mina-face');
    expect(view.get('[data-unit="t"] img').attributes('src')).toContain('thomas-face');
    expect(view.get('[data-unit="g"] img').attributes('src')).toContain('mane-face');
    expect(view.get('[data-unit="e"] svg').exists()).toBe(true);
    expect(view.get('[data-unit="m"]').attributes('aria-current')).toBe('step');
    await view.get('[data-unit="m"] img').trigger('error');
    expect(view.get('[data-unit="m"] svg').exists()).toBe(true);
    expect(view.get('[data-unit="t"] img').exists()).toBe(true);
    view.unmount();
  });
});
