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

  it('uses the four authored Hall faces and keeps a broken image out of other tiles', async () => {
    const figures = [
      ['veilleur-tapis', 'veilleur'],
      ['veilleur-lanterne', 'veilleur-lanterne'],
      ['porteur-plateau', 'porteur-plateau'],
      ['sentinelle-seuil', 'sentinelle'],
      ['majordome', 'majordome'],
    ];
    const fighters = figures.map(([figure]) => ({ id: figure, name: 'Ennemi', side: 'enemy', figure })) as Fighter[];
    const view = mount(BattleInitiative, { props: { fighters, roster: fighters, round: 1 } });
    for (const [figure, asset] of figures) {
      expect(view.get(`[data-unit="${figure}"] img`).attributes('src')).toContain(`${asset}-face`);
    }
    await view.get('[data-unit="majordome"] img').trigger('error');
    expect(view.get('[data-unit="majordome"] svg path').exists()).toBe(true);
    expect(view.get('[data-unit="veilleur-lanterne"] img').exists()).toBe(true);
    view.unmount();
  });
});
