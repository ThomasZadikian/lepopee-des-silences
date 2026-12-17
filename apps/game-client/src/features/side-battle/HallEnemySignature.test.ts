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

describe('Sentinelle technique visuals', () => {
  it('pins guard slabs to the unit’s feet, shows the directed shockwave and switches to fragments at Linteau', async () => {
    const view = mount(BattleTalentStageEffect, { props: {
      cue: { kind: 'hall-signature', variant: 'sentinel-assise', anchorId: 'sentinel', id: 1 },
      point, trailFrom: source, animated: false,
    } });
    const stone = view.get('[data-sentinel-technique="sentinel-assise"]');
    expect(stone.findAll('.sentinel-rising')).toHaveLength(4);
    expect(stone.get('.sentinel-dais').element.parentElement?.getAttribute('transform')).toBe('translate(310 360) scale(0.89)');
    expect(stone.classes()).not.toContain('sentinel-technique--animated');

    await view.setProps({ cue: { kind: 'hall-signature', variant: 'sentinel-wave', anchorId: 'guest', sourceId: 'sentinel', id: 2 } });
    const wave = view.get('[data-sentinel-technique="sentinel-wave"]');
    expect(wave.findAll('.sentinel-wave-tail')).toHaveLength(2);
    expect(wave.get('.sentinel-wave-front').element.parentElement?.getAttribute('transform')).toBe('scale(-1 1)');
    expect(wave.find('.sentinel-fragment').exists()).toBe(false);

    await view.setProps({ cue: { kind: 'hall-signature', variant: 'sentinel-lintel', anchorId: 'guest', sourceId: 'sentinel', id: 3 }, animated: true });
    const lintel = view.get('[data-sentinel-technique="sentinel-lintel"]');
    expect(lintel.classes()).toContain('sentinel-technique--animated');
    expect(lintel.findAll('.sentinel-fragment')).toHaveLength(6);
    expect(lintel.find('.sentinel-rising').exists()).toBe(false);
    view.unmount();
  });
});
