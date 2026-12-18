// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import PalierArrivalCinematic from './PalierArrivalCinematic.vue';
import { PALIER_ARRIVAL_TEXT } from './palierArrivalTiming';

const { build, dispose, draw } = vi.hoisted(() => ({ build: vi.fn(), dispose: vi.fn(), draw: vi.fn() }));
vi.mock('./palierArrivalScene', () => ({ createPalierArrivalScene: build }));

beforeEach(() => {
  vi.clearAllMocks();
  build.mockReset().mockResolvedValue({ dispose, draw });
});
afterEach(() => vi.unstubAllGlobals());

describe('cinématique d’arrivée du Palier', () => {
  it('joue le plan fixe sans WebGL en mouvement réduit et ne termine qu’une fois', async () => {
    const view = mount(PalierArrivalCinematic, { props: { motion: false } });
    try {
      await flushPromises();
      expect(view.get('[data-palier-arrival="still"]').find('p').text()).toBe(PALIER_ARRIVAL_TEXT);
      expect(build).not.toHaveBeenCalled();
      const button = view.get('[data-palier-arrival-continue]');
      expect(button.text()).toBe('Continuer');
      await button.trigger('keydown', { key: 'Escape' });
      await button.trigger('click');
      expect(view.emitted('complete')).toEqual([[]]);
    } finally { view.unmount(); }
  });

  it('remplace WebGL par le rendu illustré quand la scène échoue, puis laisse passer', async () => {
    build.mockRejectedValue(new Error('WebGL absent'));
    const view = mount(PalierArrivalCinematic, { props: { motion: true } });
    try {
      await flushPromises();
      expect(view.get('[data-palier-arrival="illustrated"]')).toBeDefined();
      await view.get('[data-palier-arrival-continue]').trigger('click');
      expect(view.emitted('complete')).toEqual([[]]);
    } finally { view.unmount(); }
  });

  it('révèle progressivement un texte séparé du Tome, y compris avec WebGL', async () => {
    let frame: FrameRequestCallback | undefined;
    vi.stubGlobal('requestAnimationFrame', vi.fn((cb: FrameRequestCallback) => { frame = cb; return 1; }));
    const view = mount(PalierArrivalCinematic, { props: { motion: true } });
    try {
      await flushPromises();
      expect(view.get('[data-palier-arrival="three"]')).toBeDefined();
      frame?.(100);
      expect(view.find('[data-palier-arrival-caption]').exists()).toBe(false);
      frame?.(9_000);
      await view.vm.$nextTick();
      const visibleText = view.get('[data-palier-arrival-caption]').text();
      expect(visibleText).toBe(PALIER_ARRIVAL_TEXT.slice(0, visibleText.length));
      expect(visibleText.length).toBeGreaterThan(10);
      expect(visibleText.length).toBeLessThan(PALIER_ARRIVAL_TEXT.length);
      frame?.(12_100);
      await view.vm.$nextTick();
      expect(view.get('[data-palier-arrival-caption]').text()).toBe(PALIER_ARRIVAL_TEXT);
      frame?.(15_100);
      await view.vm.$nextTick();
      expect(view.find('[data-palier-arrival-caption]').exists()).toBe(false);
    } finally { view.unmount(); }
  });

  it('libère la caméra et émet une seule fin quand les animations sont coupées', async () => {
    const view = mount(PalierArrivalCinematic, { props: { motion: true } });
    try {
      await flushPromises();
      expect(view.get('[data-palier-arrival="three"]')).toBeDefined();
      await view.setProps({ motion: false });
      await view.get('[data-palier-arrival-continue]').trigger('click');
      expect(dispose).toHaveBeenCalledTimes(1);
      expect(view.emitted('complete')).toEqual([[]]);
    } finally { view.unmount(); }
  });
});
