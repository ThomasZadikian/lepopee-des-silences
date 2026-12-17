// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import BattleReadingTrace from './BattleReadingTrace.vue';

const subject = { x: 76, groundX: 75, y: 38, feet: 58, fxScale: .90 };
const reader = { x: 27, groundX: 26, y: 48, feet: 70, fxScale: 1.10 };

describe('reading trace', () => {
  it('sends a bounded stream from subject to reader, with perspective and staggered entries', () => {
    const view = mount(BattleReadingTrace, { props: { subject, reader, animated: true, duration: 1430 } });
    const flights = view.findAll('.reading-flight animateMotion');
    expect(flights).toHaveLength(7);
    expect(flights[0]!.attributes('path')).toMatch(/^M760 .*Q.* 281 /);
    expect(parseInt(flights[6]!.attributes('begin'))).toBeGreaterThan(parseInt(flights[0]!.attributes('begin')));
    const perspective = view.get('.reading-flight text animate');
    expect(Number(perspective.attributes('to'))).toBeGreaterThan(Number(perspective.attributes('from')));
    view.unmount();
  });

  it('shows the source and collected words without moving anything in still mode', () => {
    const view = mount(BattleReadingTrace, { props: { subject, reader, animated: false, duration: 1430 } });
    expect(view.get('.reading-book').exists()).toBe(true);
    expect(view.get('.reading-still').text()).toContain('mémoire');
    expect(view.find('animateMotion').exists()).toBe(false);
    expect(view.find('animate').exists()).toBe(false);
    view.unmount();
  });

  it.each(['erudition', 'synthesis'] as const)('leaves the Analyste wording intact while giving %s its own folios', variant => {
    const view = mount(BattleReadingTrace, { props: { subject, reader, animated: false, duration: 1430, variant } });
    expect(view.attributes('data-reading-variant')).toBe(variant);
    expect(view.find(variant === 'erudition' ? '.reading-folios' : '.reading-fold').exists()).toBe(true);
    expect(view.get('.reading-still').text()).toContain(variant === 'erudition' ? 'marge' : 'rapport');
    view.unmount();
  });

});
