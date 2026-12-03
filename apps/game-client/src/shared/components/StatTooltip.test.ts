// @vitest-environment jsdom
import { describe, expect, it } from 'vitest';
import { mount } from '@vue/test-utils';
import StatTooltip from './StatTooltip.vue';

describe('StatTooltip', () => {
  it('renders the slot content', () => {
    const wrapper = mount(StatTooltip, {
      props: { text: 'Une description.' },
      slots: { default: '<span class="label">Vitesse</span>' },
    });

    expect(wrapper.find('.label').text()).toBe('Vitesse');
  });

  it('renders the tooltip text in a bubble', () => {
    const wrapper = mount(StatTooltip, {
      props: { text: 'Augmente les chances de coup critique.' },
      slots: { default: 'Focus' },
    });

    expect(wrapper.find('.stat-tooltip__bubble').text()).toBe(
      'Augmente les chances de coup critique.',
    );
  });

  it('defaults to top placement', () => {
    const wrapper = mount(StatTooltip, { props: { text: 'desc' }, slots: { default: 'Stat' } });
    expect(wrapper.classes()).toContain('stat-tooltip--top');
  });

  it('applies bottom placement when requested', () => {
    const wrapper = mount(StatTooltip, {
      props: { text: 'desc', placement: 'bottom' },
      slots: { default: 'Stat' },
    });
    expect(wrapper.classes()).toContain('stat-tooltip--bottom');
  });
});

it('uses a named button that describes the stat and supports pointer activation', async () => {
  const wrapper = mount(StatTooltip, { props: { text: 'Ressource de magie.' }, slots: { default: 'Mana' } });
  const button = wrapper.get('button');
  expect(button.text()).toBe('Mana');
  const tooltip = wrapper.get('[role="tooltip"]');
  expect(button.attributes('aria-describedby')).toBe(tooltip.attributes('id'));
  expect(tooltip.text()).toBe('Ressource de magie.');
  await button.trigger('click');
  expect(wrapper.classes()).toContain('stat-tooltip--pinned');
  await button.trigger('blur');
  expect(wrapper.classes()).not.toContain('stat-tooltip--pinned');
  wrapper.unmount();
});
