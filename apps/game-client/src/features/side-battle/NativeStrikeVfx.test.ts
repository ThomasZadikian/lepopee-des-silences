// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import NativeStrikeVfx from './NativeStrikeVfx.vue';

const origin = { x: 30, groundX: 30, y: 35, feet: 50, fxScale: .82 };
const target = { x: 61, groundX: 61, y: 46, feet: 75, fxScale: 1.24 };

describe('native attack stage strokes', () => {
  it('gives staff and sceptre different props, at actual anchors, with bounded effects', async () => {
    const view = mount(NativeStrikeVfx, { props: { point: origin, origin, target, variant: 'staff', phase: 'pose', duration: 346, animated: true } });
    const gesture = view.get('.native-gesture .weapon-shape').attributes('d');
    expect(view.get('svg').attributes('style')).toContain('--target-x: 610px');
    expect(view.find('.strike-contact').exists()).toBe(false);
    await view.setProps({ variant: 'sceptre' });
    expect(view.get('.native-gesture .weapon-shape').attributes('d')).not.toBe(gesture);
  });

  it('shows a stable sword contact in still mode with seven short sparks', () => {
    const view = mount(NativeStrikeVfx, { props: { point: target, origin, target, variant: 'sword', phase: 'impact', duration: 540, animated: false } });
    expect(view.get('.strike-contact').exists()).toBe(true);
    expect(view.findAll('.strike-chip')).toHaveLength(7);
    expect(view.find('.native-shot').exists()).toBe(false);
    expect(view.classes()).not.toContain('native-art--animated');
  });
});
