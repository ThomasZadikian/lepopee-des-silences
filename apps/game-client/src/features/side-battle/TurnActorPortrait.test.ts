// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import type { Fighter } from './battle';
import { asSvgPath, profileDesigns } from './figureProfiles';
import TurnActorPortrait from './TurnActorPortrait.vue';

function fighter(figure: string, side: Fighter['side']): Fighter {
  return { id: figure, name: 'Combattant', side, figure } as Fighter;
}

describe('portrait en pied de début de tour', () => {
  it.each([
    ['mina', 'mina-figure'],
    ['mane-canon', 'mane-figure'],
    ['porteur', 'porteur-figure'],
    ['thomas', 'thomas-figure'],
  ])('uses the entire approved illustration for %s', (figure, name) => {
    const view = mount(TurnActorPortrait, { props: { fighter: fighter(figure, 'ally') } });
    expect(view.get('img').attributes('src')).toContain(name);
    expect(view.find('svg').exists()).toBe(false);
    view.unmount();
  });

  it.each([
    ['veilleur-tapis', 'veilleur'],
    ['veilleur-lanterne', 'veilleur-lanterne'],
    ['porteur-plateau', 'porteur-plateau'],
    ['sentinelle-seuil', 'sentinelle'],
    ['majordome', 'majordome'],
  ])('uses the full-length illustration with a bounded fallback for %s', async (figure, asset) => {
    const view = mount(TurnActorPortrait, { props: { fighter: fighter(figure, 'enemy') } });
    expect(view.get('img').attributes('src')).toContain(`${asset}-figure`);
    expect(view.find('svg').exists()).toBe(false);
    await view.get('img').trigger('error');
    const layers = profileDesigns[figure]!.layers;
    const [left, top, width, height] = view.get('svg').attributes('viewBox').split(' ').map(Number) as [number, number, number, number];
    expect(view.find('img').exists()).toBe(false);
    expect(view.findAll('svg path').map(path => path.attributes('d'))).toEqual(layers.map(asSvgPath));
    for (const { outline } of layers) {
      for (const [x, y] of outline) {
        expect(x).toBeGreaterThan(left);
        expect(x).toBeLessThan(left + width);
        expect(-y).toBeGreaterThan(top);
        expect(-y).toBeLessThan(top + height);
      }
    }
    view.unmount();
  });

  it.each(['missing-figure', '__proto__', 'mina'])('uses a generic enemy rather than the wrong hero for %s', (figure) => {
    const view = mount(TurnActorPortrait, { props: { fighter: fighter(figure, 'enemy') } });
    expect(view.find('img').exists()).toBe(false);
    expect(view.get('svg path').attributes('d')).toBe(asSvgPath(profileDesigns['unknown-enemy']!.layers[0]!));
    view.unmount();
  });

  it('shows the corresponding procedural figure if the image fails without suppressing the next portrait', async () => {
    const view = mount(TurnActorPortrait, { props: { fighter: fighter('mina', 'ally') } });
    await view.get('img').trigger('error');
    expect(view.get('svg path').attributes('d')).toBe(asSvgPath(profileDesigns.mina!.layers[0]!));
    await view.setProps({ fighter: fighter('thomas', 'ally') });
    expect(view.get('img').attributes('src')).toContain('thomas-figure');
    view.unmount();
  });
});
