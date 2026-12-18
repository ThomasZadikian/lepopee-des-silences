// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import PalierArrivalCinematic from './PalierArrivalCinematic.vue';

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
      const shot = view.get('[data-palier-arrival="still"]');
      expect(shot.find('.illustrated__book').exists()).toBe(true);
      expect(shot.text()).toBe('Continuer');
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

  it('présente le Tome dans un plan WebGL sans narration à l’écran', async () => {
    let frame: FrameRequestCallback | undefined;
    vi.stubGlobal('requestAnimationFrame', vi.fn((cb: FrameRequestCallback) => { frame = cb; return 1; }));
    const view = mount(PalierArrivalCinematic, { props: { motion: true } });
    try {
      await flushPromises();
      const shot = view.get('[data-palier-arrival="three"]');
      frame?.(100);
      frame?.(8_000);
      await view.vm.$nextTick();
      expect(shot.text()).toBe('Passer');
      expect(shot.attributes('data-palier-arrival-phase')).toBe('tome');
      expect(draw.mock.lastCall?.[0].phase).toBe('tome');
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
