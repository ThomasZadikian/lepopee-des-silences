// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import SkillImpactArtwork from './SkillImpactArtwork.vue';
import type { BattleAnchors } from './formation';

const point = { x: 65, groundX: 65, y: 38, feet: 60 } as BattleAnchors[string];

describe('spell stage artwork', () => {
  it('draws a finite set of particles and a sweep for Thomas’s analysis, even with no motion', () => {
    const view = mount(SkillImpactArtwork, { props: { point, variant: 'scan', animated: false, duration: 950 } });
    expect(view.get('.art-scan').exists()).toBe(true);
    expect(view.findAll('.art-particle')).toHaveLength(10);
    expect(view.classes()).not.toContain('skill-art--animated');
    expect(view.find('.art-link').exists()).toBe(false);
  });

  it('uses the visual depth of the impact without changing the amount of scenery or particles', () => {
    const view = mount(SkillImpactArtwork, { props: { point: { ...point, fxScale: .82 }, variant: 'lantern', animated: true, duration: 950 } });
    expect(view.attributes('style')).toContain('--art-depth: 0.82');
    expect(view.findAll('.art-particle')).toHaveLength(10);
  });

  it('connects the original caster to the resolved target when anchors are available', () => {
    const view = mount(SkillImpactArtwork, { props: { point, variant: 'link', duration: 950,
      animated: true, trailFrom: { ...point, groundX: 25, y: 52, feet: 70 } } });
    expect(view.get('.art-link path').attributes('d')).toMatch(/^M250 .* 650 /);
    expect(view.classes()).toContain('skill-art--animated');
  });
});
