// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import PorteurSpellArtwork from './PorteurSpellArtwork.vue';

const point = { x: 65, groundX: 65, y: 38, feet: 60, fxScale: .82 };
const source = { x: 28, groundX: 28, y: 48, feet: 73, fxScale: 1.15 };

describe('Porteur spell artworks', () => {
  it('uses the existing timing and actual anchors for a rank leap, without particles on a missed target', () => {
    const view = mount(PorteurSpellArtwork, { props: { point, source, variant: 'rank-bond',
      contacts: [], contact: 770, duration: 1440, animated: true } });
    expect(view.get('.vault-filament').attributes('d')).toMatch(/^M280 .* 650 /);
    expect(view.get('.landing').element.parentElement?.getAttribute('transform')).toBe('translate(650 360) scale(0.82)');
    expect(view.get('svg').attributes('style')).toContain('--release: 670ms');
    expect(view.findAll('[data-porteur-contact]')).toHaveLength(0);
    const impact = mount(PorteurSpellArtwork, { props: { point, variant: 'rank-bond',
      contacts: [point], animated: true, impactOnly: true, duration: 620 } });
    expect(impact.findAll('[data-porteur-contact]')).toHaveLength(1);
    expect(impact.findAll('.spark')).toHaveLength(8);
    expect(impact.find('.landing').exists()).toBe(false);
  });

  it.each([['bastion', '.bastion-keystone'], ['frenzy', '.frenzy-halo']] as const)(
    'renders the %s silhouette even when animations are disabled', (variant, selector) => {
      const view = mount(PorteurSpellArtwork, { props: { point, variant, duration: 949, animated: false } });
      expect(view.find(selector).exists()).toBe(true);
      expect(view.classes()).not.toContain('porteur-art--motion');
    },
  );
});
