// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import ManeSpellSignature from './ManeSpellSignature.vue';

const point = { x: 74, groundX: 76, y: 38, feet: 58, fxScale: .9 };
const defaults = { point, duration: 1300, animated: true };

describe('Mané’s signature animations', () => {
  it('distinguishes arming a ward from a resolved Vengeance strike', async () => {
    const view = mount(ManeSpellSignature, { props: { ...defaults, variant: 'vengeance-armed' } });
    expect(view.get('.signature-ward').exists()).toBe(true);
    expect(view.find('.signature-strike').exists()).toBe(false);
    await view.setProps({ variant: 'vengeance-retaliation' });
    expect(view.find('.signature-ward').exists()).toBe(false);
    expect(view.get('.signature-strike').exists()).toBe(true);
    view.unmount();
  });

  it('projects Pitié at the recipient, uses their depth, and limits particles', () => {
    const view = mount(ManeSpellSignature, { props: { ...defaults, variant: 'pity' } });
    expect(view.get('.signature-contact').attributes('transform')).toBe('translate(760 300) scale(0.9)');
    expect(view.get('.signature-needle').exists()).toBe(true);
    expect(view.findAll('.signature-dust')).toHaveLength(6);
    expect(view.attributes('aria-hidden')).toBe('true');
    view.unmount();
  });

  it('keeps the protection and strengthening signs of Amour fraternel in still mode', () => {
    const view = mount(ManeSpellSignature, {
      props: { ...defaults, variant: 'brotherly-love', animated: false },
    });
    expect(view.classes()).not.toContain('mane-signature--animated');
    expect(view.get('.signature-embrace').exists()).toBe(true);
    expect(view.get('.signature-renewal').exists()).toBe(true);
    expect(view.get('.signature-strength').exists()).toBe(true);
    expect(view.find('animate').exists()).toBe(false);
    view.unmount();
  });
});
