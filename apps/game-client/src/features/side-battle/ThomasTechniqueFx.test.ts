// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import BattleTalentStageEffect from './BattleTalentStageEffect.vue';

const point = { x: 30, groundX: 31, y: 33, feet: 60, fxScale: .89 };
const source = { x: 79, groundX: 78, y: 30, feet: 54, fxScale: .82 };

describe('Thomas’s secondary techniques', () => {
  it('joins real partners at their own depth without motion when disabled', () => {
    const view = mount(BattleTalentStageEffect, { props: {
      cue: { kind: 'thomas-signature', variant: 'link', anchorId: 'mina', sourceId: 'thomas', id: 1 },
      point, trailFrom: source, animated: false,
    } });
    const effect = view.get('[data-thomas-fx="link"]');
    expect(effect.classes()).not.toContain('thomas-technique--animated');
    expect(effect.findAll('.bond-seal')).toHaveLength(2);
    expect(effect.findAll('.bond-strand').map(line => line.attributes('d'))).toEqual([
      expect.stringMatching(/^M780 269\.28 C.*310 298\.44$/),
      expect.stringMatching(/^M780 269\.28 C.*310 298\.44$/),
    ]);
    expect(effect.findAll('.bond-reflection').map(line => line.element.parentElement?.getAttribute('transform')))
      .toEqual(['translate(780 324) scale(0.82)', 'translate(310 360) scale(0.89)']);
    expect(effect.find('.transmute-facet').exists()).toBe(false);
  });

  it('keeps the prism and neutral glyph at the changed recipient, not the caster', () => {
    const view = mount(BattleTalentStageEffect, { props: {
      cue: { kind: 'thomas-signature', variant: 'alteration', anchorId: 'watcher', sourceId: 'thomas', id: 2 },
      point, trailFrom: source, animated: true,
    } });
    const effect = view.get('[data-thomas-fx="alteration"]');
    expect(effect.classes()).toContain('thomas-technique--animated');
    expect(effect.findAll('.transmute-facet')).toHaveLength(3);
    expect(effect.get('.transmute-sign').element.parentElement?.getAttribute('transform'))
      .toBe('translate(310 298.44) scale(0.89)');
    expect(effect.find('.bond-strand').exists()).toBe(false);
  });
});
