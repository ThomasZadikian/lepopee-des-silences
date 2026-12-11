// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';

import RoomClimateEffects from '../features/room-climate/RoomClimateEffects.vue';

describe('RoomClimateEffects', () => {
  it('does not render an overlay when no climate is active', () => {
    const wrapper = mount(RoomClimateEffects, { props: { climate: null } });

    expect(wrapper.find('[data-climate-effect]').exists()).toBe(false);
  });

  it('renders rain particles for Rain climate', () => {
    const wrapper = mount(RoomClimateEffects, { props: { climate: 'Rain' } });

    expect(wrapper.find('[data-climate-effect="Rain"]').exists()).toBe(true);
    expect(wrapper.find('.rce-root--rain').exists()).toBe(true);
    expect(wrapper.findAll('.rce-rain-drop').length).toBe(42);
  });

  it.each(['exploration', 'combat'] as const)('renders the same heatwave atmosphere in %s, even without motion', async (surface) => {
    const wrapper = mount(RoomClimateEffects, {
      props: { climate: { type: 'Heatwave', displayName: 'Canicule' }, surface },
    });

    const heatwave = wrapper.get('[data-climate-effect="Heatwave"]');
    expect(heatwave.attributes('data-weather-layer')).toBe(surface);
    expect(heatwave.classes()).toContain('rce-root--heatwave');
    expect(heatwave.classes()).not.toContain('rce-root--still');

    await wrapper.setProps({ motion: false });
    expect(heatwave.classes()).toContain('rce-root--still');
    expect(heatwave.find('.rce-heat-beams').exists()).toBe(true);
    expect(heatwave.find('.rce-heat-shimmer').exists()).toBe(true);
    expect(heatwave.find('.rce-heat-reflection').exists()).toBe(true);
    expect(heatwave.findAll('.rce-heat-mote')).toHaveLength(15);
  });

  it('renders grey and hail variants without exposing gameplay coefficients', () => {
    const greyWrapper = mount(RoomClimateEffects, { props: { climate: 'Grey' } });
    const hailWrapper = mount(RoomClimateEffects, { props: { climate: 'Hail' } });

    expect(greyWrapper.find('.rce-root--grey').exists()).toBe(true);
    expect(greyWrapper.findAll('.rce-grey-wisp').length).toBe(9);
    expect(hailWrapper.find('.rce-root--hail').exists()).toBe(true);
    expect(hailWrapper.findAll('.rce-hail-stone').length).toBe(28);
    expect(greyWrapper.text()).not.toContain('0.9');
    expect(hailWrapper.text()).not.toContain('25%');
  });

  it.each([
    ['Grey', '.rce-grey-wisp'],
    ['Rain', '.rce-ripple'],
    ['Heatwave', '.rce-heat-shimmer'],
    ['Hail', '.rce-hail-stone'],
    ['Accalmie', '.rce-light-rays'],
    ['Brume', '.rce-fog-bank'],
    ['Orage', '.rce-storm-fork'],
    ['PluieDeCendres', '.rce-ash-flake'],
    ['PluieViolacee', '.rce-violet-drop'],
  ])('renders a distinct decorative effect for %s', (climate, detail) => {
    const view = mount(RoomClimateEffects, { props: { climate } });
    expect(view.get('[data-climate-effect]').attributes('aria-hidden')).toBe('true');
    expect(view.find(detail).exists()).toBe(true);
    expect(view.findAll('.rce-particle').length).toBeLessThan(48);
    view.unmount();
  });

  it('retains the same weather scene when animations are disabled', async () => {
    const view = mount(RoomClimateEffects, { props: { climate: 'PluieViolacee' } });
    expect(view.find('.rce-root--still').exists()).toBe(false);
    await view.setProps({ motion: false });
    expect(view.get('[data-climate-effect="PluieViolacee"]').classes()).toContain('rce-root--still');
    expect(view.find('.rce-violet-drop').exists()).toBe(true);
    view.unmount();
  });

  it('ignores unknown climate types', () => {
    const wrapper = mount(RoomClimateEffects, { props: { climate: 'Fog' } });

    expect(wrapper.find('[data-climate-effect]').exists()).toBe(false);
  });
});
