// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import MannequinSpellVfx from './MannequinSpellVfx.vue';

const point = { x: 65, groundX: 65, y: 38, feet: 60, fxScale: .82 };

describe('Mannequin anchored wood effects', () => {
  it('anchors a bounded heavy burst on the floor and preserves a static art pose', () => {
    const view = mount(MannequinSpellVfx, { props: { point, variant: 'wood-strike', beat: 0, phase: 'impact', animated: false, duration: 640 } });
    expect(view.get('.wood-dust').element.parentElement?.getAttribute('transform')).toBe('translate(650 360) scale(0.82)');
    expect(view.findAll('.wood-chip')).toHaveLength(9);
    expect(view.classes()).not.toContain('mannequin-art--animated');
  });

  it('draws the recorded rotation beat around the moving actor without producing a hit', async () => {
    const view = mount(MannequinSpellVfx, { props: { point, variant: 'rotation', beat: 1, phase: 'pose', animated: true, duration: 540 } });
    const path = view.get('.rotation-arc').attributes('d');
    expect(view.attributes('data-mannequin-beat')).toBe('2');
    expect(view.find('.wood-chip-burst').exists()).toBe(false);
    await view.setProps({ beat: 2, point: { ...point, groundX: 52 } });
    expect(view.get('.rotation-arc').attributes('d')).not.toBe(path);
    expect(view.get('.wood-rotation').element.parentElement?.getAttribute('transform')).toMatch(/^translate\(520 /);
  });
});
