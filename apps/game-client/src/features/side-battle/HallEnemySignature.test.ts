// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import BattleTalentStageEffect from './BattleTalentStageEffect.vue';

const point = { x: 30, groundX: 31, y: 33, feet: 60, fxScale: .89 };
const source = { x: 79, groundX: 78, y: 30, feet: 54, fxScale: .82 };

describe('Hall enemy signature renderer', () => {
  it('keeps Révérence’s light low to the floor between the actual actor and recipient', () => {
    const view = mount(BattleTalentStageEffect, { props: {
      cue: { kind: 'hall-signature', variant: 'bow-inspire', anchorId: 'escort', sourceId: 'steward', id: 1 },
      point, trailFrom: source, animated: true,
    } });
    const signature = view.get('[data-hall-signature="bow-inspire"]');
    expect(signature.get('.hall-ribbon').attributes('d')).toMatch(/^M780 324Q.*310 360$/);
    expect(signature.get('.hall-rings').element.parentElement?.getAttribute('transform')).toBe('translate(310 360) scale(0.89)');
    expect(signature.find('.hall-fear').exists()).toBe(false);
    expect(signature.findAll('.hall-fleck')).toHaveLength(5);
    view.unmount();
  });

  it('keeps the two cup outcomes distinct and readable without animations', async () => {
    const view = mount(BattleTalentStageEffect, { props: {
      cue: { kind: 'hall-signature', variant: 'tea-restore', anchorId: 'escort', id: 1 },
      point, animated: false,
    } });
    expect(view.get('.hall-porcelain').exists()).toBe(true);
    expect(view.get('.hall-steam').exists()).toBe(true);
    expect(view.find('.hall-splash').exists()).toBe(false);
    await view.setProps({ cue: { kind: 'hall-signature', variant: 'tea-scald', anchorId: 'guest', id: 2 } });
    expect(view.find('.hall-steam').exists()).toBe(false);
    expect(view.get('.hall-splash').exists()).toBe(true);
    expect(view.get('[data-hall-signature]').classes()).not.toContain('hall-enemy-signature--animated');
    view.unmount();
  });
});
