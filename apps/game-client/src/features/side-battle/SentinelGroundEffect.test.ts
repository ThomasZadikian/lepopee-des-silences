// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import { defineComponent, type PropType } from 'vue';
import SentinelGroundEffect from './SentinelGroundEffect.vue';

const lane = { far: { x: 27, y: 52 }, near: { x: 20, y: 87 } };
const pendingPath = 'M26 53L25 61L24 75M25 61L22 69';
const SvgStage = defineComponent({
  components: { SentinelGroundEffect },
  props: {
    phase: { type: String as PropType<'pending' | 'fracture'>, required: true },
    motion: Boolean,
  },
  setup: () => ({ lane, pendingPath }),
  template: '<svg><SentinelGroundEffect :lane="lane" :pending-path="pendingPath" :phase="phase" :motion="motion" /></svg>',
});

describe('les marques au sol de la Sentinelle', () => {
  it('dessine une fissure d’attente déjà projetée, sans ancien losange ni secousse', () => {
    const view = mount(SvgStage, { props: { phase: 'pending', motion: true } });
    expect(view.get('.seal-ground').attributes('transform')).toBeUndefined();
    expect(view.get('.seal-ground').attributes('aria-hidden')).toBe('true');
    expect(view.get('.seal-pending-line').attributes('d')).toBe(pendingPath);
    expect(view.get('.seal-pending-halo').attributes('d')).toBe(pendingPath);
    expect(view.find('.seal-field,.seal-crack').exists()).toBe(false);
    expect(view.get('.seal-ground').attributes('data-motion')).toBe('true');
  });

  it('garde la ligne de fissure lisible sans pulsation quand le mouvement est coupé', () => {
    const view = mount(SvgStage, { props: { phase: 'pending', motion: false } });
    expect(view.get('.seal-pending-line').attributes('d')).toBe(pendingPath);
    expect(view.find('.seal-pending-halo').exists()).toBe(false);
  });

  it('conserve la fissure de déclenchement et son cadrage approuvés', async () => {
    const view = mount(SvgStage, { props: { phase: 'pending', motion: true } });
    await view.setProps({ phase: 'fracture', motion: false });
    expect(view.find('.seal-pending-line').exists()).toBe(false);
    expect(view.get('.seal-ground').attributes('transform')).toBe('matrix(1 0 -0.07 0.35 27 52)');
    expect(view.get('.seal-crack').attributes('pathLength')).toBe('1');
    expect(view.get('.seal-crack').attributes('d')).toContain('M0 5 -.8 15 .5 26');
    expect(view.get('.seal-ground').attributes('data-motion')).toBe('false');
  });
});
