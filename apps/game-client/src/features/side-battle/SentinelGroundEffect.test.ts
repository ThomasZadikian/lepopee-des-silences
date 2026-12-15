// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import { defineComponent, type PropType } from 'vue';
import SentinelGroundEffect from './SentinelGroundEffect.vue';

const lane = { far: { x: 27, y: 52 }, near: { x: 20, y: 87 } };
const SvgStage = defineComponent({
  components: { SentinelGroundEffect },
  props: {
    phase: { type: String as PropType<'pending' | 'fracture'>, required: true },
    motion: Boolean,
  },
  setup: () => ({ lane }),
  template: '<svg><SentinelGroundEffect :lane="lane" :phase="phase" :motion="motion" /></svg>',
});

describe('les marques au sol de la Sentinelle', () => {
  it('dessine un sceau en attente sur l’axe du rang sans fissure', () => {
    const view = mount(SvgStage, { props: { phase: 'pending', motion: true } });
    expect(view.get('.seal-ground').attributes('transform')).toBe('matrix(1 0 -0.07 0.35 27 52)');
    expect(view.get('.seal-ground').attributes('aria-hidden')).toBe('true');
    expect(view.get('.seal-glyph').exists()).toBe(true);
    expect(view.get('.seal-charge').attributes('pathLength')).toBe('1');
    expect(view.findAll('.seal-rune')).toHaveLength(6);
    expect(view.find('.seal-crack').exists()).toBe(false);
    expect(view.get('.seal-ground').attributes('data-motion')).toBe('true');
  });

  it('garde une gravure lisible sans balayage animé quand le mouvement est coupé', () => {
    const view = mount(SvgStage, { props: { phase: 'pending', motion: false } });
    expect(view.get('.seal-detail').exists()).toBe(true);
    expect(view.find('.seal-charge').exists()).toBe(false);
  });

  it('remplace le sceau par une fissure lisible, sans mouvement si désactivé', async () => {
    const view = mount(SvgStage, { props: { phase: 'pending', motion: true } });
    await view.setProps({ phase: 'fracture', motion: false });
    expect(view.find('.seal-glyph').exists()).toBe(false);
    expect(view.get('.seal-crack').attributes('pathLength')).toBe('1');
    expect(view.get('.seal-ground').attributes('data-motion')).toBe('false');
  });
});
