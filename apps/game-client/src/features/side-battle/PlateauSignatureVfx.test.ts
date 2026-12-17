// @vitest-environment jsdom
import { mount } from '@vue/test-utils';
import { describe, expect, it } from 'vitest';
import PlateauSignatureVfx from './PlateauSignatureVfx.vue';

const source = { x: 35, groundX: 35, y: 37, feet: 60, fxScale: .92 };
const target = { x: 73, groundX: 73, y: 39, feet: 63, fxScale: 1.12 };

describe('travel and ricochet tray artwork', () => {
  it('projects one physical tray to the real target and no spark before contact', () => {
    const tray = mount(PlateauSignatureVfx, { props: { variant: 'service', phase: 'cast',
      animated: true, source, target, duration: 450 } });
    expect(tray.find('.tray-metal').exists()).toBe(true);
    expect(tray.find('[data-plateau-contact]').exists()).toBe(false);
    expect(tray.get('svg').attributes('style')).toContain('--stop-0: 350px,');
    expect(tray.get('svg').attributes('style')).toContain('--stop-4: 730px,');
  });

  it('keeps continuation distinct from a hit or a rebound when the first target was missed', () => {
    const tray = mount(PlateauSignatureVfx, { props: { variant: 'grand', phase: 'impact',
      continuation: true, rebound: false, landed: false, animated: false, source, target, duration: 620 } });
    expect(tray.attributes('data-plateau-phase')).toBe('continuation');
    expect(tray.attributes('data-plateau-rebound')).toBeUndefined();
    expect(tray.classes()).not.toContain('plateau-signature--animated');
    expect(tray.findAll('.tray-spark')).toHaveLength(0);
  });

  it.each([['revers', '.tray-shatter'], ['renverse', '.tray-spill']] as const)(
    'gives %s a distinct hit shape with bounded particles', (variant, shape) => {
      const tray = mount(PlateauSignatureVfx, { props: { variant, phase: 'impact',
        landed: true, animated: true, target, duration: 620 } });
      expect(tray.find(shape).exists()).toBe(true);
      expect(tray.findAll('.tray-spark')).toHaveLength(7);
    },
  );
});
