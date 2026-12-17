// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import HallCombatBackdrop from './HallCombatBackdrop.vue';

describe('HallCombatBackdrop', () => {
  it('switches to the illustration only on load and restores the ordinary stage if it fails', async () => {
    const view = mount(HallCombatBackdrop, { props: { dimmed: false } });
    expect(view.attributes('data-hall-combat-backdrop')).toBe('loading');
    expect(view.get('img').attributes('alt')).toBe('');
    await view.get('img').trigger('load');
    expect(view.attributes('data-hall-combat-backdrop')).toBe('vitraux');
    expect(view.emitted('ready')).toEqual([[true]]);
    await view.get('img').trigger('error');
    expect(view.attributes('data-hall-combat-backdrop')).toBe('loading');
    expect(view.emitted('ready')).toEqual([[true], [false]]);
  });

  it('scopes sconce dimming to the decorative layer', async () => {
    const view = mount(HallCombatBackdrop, { props: { dimmed: false } });
    expect(view.attributes('data-dimmed')).toBeUndefined();
    await view.setProps({ dimmed: true });
    expect(view.attributes('data-dimmed')).toBe('true');
  });
});
