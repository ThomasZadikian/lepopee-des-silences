// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import BattleTalentStageEffect from './BattleTalentStageEffect.vue';

const point = { x: 65, groundX: 64, y: 29, feet: 54, fxScale: .82 };
const source = { x: 78, groundX: 79, y: 32, feet: 60, fxScale: .91 };

describe('support marks on the combat stage', () => {
  it('places the arrival arch at the real reinforcement’s feet and traces the caller’s position', () => {
    const view = mount(BattleTalentStageEffect, { props: {
      cue: { kind: 'support-signature', variant: 'arrival', anchorId: 'escort', sourceId: 'steward', id: 1 },
      point, trailFrom: source, animated: true,
    } });
    const fx = view.get('[data-support-fx="arrival"]');
    expect(fx.get('.support-arches').element.parentElement?.getAttribute('transform')).toBe('translate(640 324) scale(0.82)');
    expect(fx.get('.support-thread').attributes('d')).toMatch(/^M790 360Q.*640 324$/);
    expect(fx.classes()).toContain('support-fx--animated');
    view.unmount();
  });

  it('shows a still tactical weakening marker without the shield or arrival arch', () => {
    const view = mount(BattleTalentStageEffect, { props: {
      cue: { kind: 'support-signature', variant: 'alert-weakened', anchorId: 'opponent', id: 2 },
      point, animated: false,
    } });
    const fx = view.get('[data-support-fx="alert-weakened"]');
    expect(fx.get('.support-warning').exists()).toBe(true);
    expect(fx.find('.support-arches').exists()).toBe(false);
    expect(fx.find('.support-thread').exists()).toBe(false);
    expect(fx.classes()).not.toContain('support-fx--animated');
    view.unmount();
  });
});
