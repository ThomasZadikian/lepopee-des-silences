// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import PalierArrivalCinematic from './PalierArrivalCinematic.vue';

const control = '[data-palier-arrival-continue]';
const open = (motion = true) => mount(PalierArrivalCinematic, { props: { motion } });
beforeEach(() => {
  vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined);
  vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
});
afterEach(() => { vi.useRealTimers(); vi.restoreAllMocks(); vi.unstubAllGlobals(); });

describe('cinématique d’arrivée du Palier', () => {
  it('joue le film dans un seul lecteur et émet la fin une seule fois', async () => {
    const view = open();
    try {
      expect(view.get('[data-palier-arrival="video"]').text()).toBe('Passer');
      const video = view.get('video');
      expect(video.attributes('src')).toContain('palier-arrival-v2.mp4');
      expect(video.element.muted).toBe(true);
      expect(video.attributes('playsinline')).toBeDefined();
      expect(view.find('canvas').exists()).toBe(false);
      expect(view.find('img').exists()).toBe(false);
      await video.trigger('playing');
      expect(view.emitted('complete')).toBeUndefined();
      await video.trigger('ended');
      await view.get(control).trigger('click');
      expect(view.emitted('complete')).toEqual([[]]);
    } finally { view.unmount(); }
  });

  it.each(['option', 'système', 'erreur', 'autoplay', 'démarrage bloqué', 'lecture bloquée'] as const)(
    'montre un plan fixe, sans rejouer le diorama (%s)', async (mode) => {
      vi.useFakeTimers();
      if (mode === 'système') vi.stubGlobal('matchMedia', () => ({ matches: true }));
      if (mode === 'autoplay') vi.mocked(HTMLMediaElement.prototype.play).mockRejectedValue(new Error('Autoplay bloqué'));
      const view = open(mode !== 'option');
      try {
        if (mode === 'erreur') await view.get('video').trigger('error');
        if (mode === 'démarrage bloqué') await vi.advanceTimersByTimeAsync(6500);
        if (mode === 'lecture bloquée') {
          const video = view.get('video');
          await video.trigger('playing');
          await vi.advanceTimersByTimeAsync(4500);
          video.element.currentTime = 3.9;
          await video.trigger('timeupdate');
          await vi.advanceTimersByTimeAsync(4900);
          expect(view.find('video').exists()).toBe(true);
          await vi.advanceTimersByTimeAsync(100);
        }
        await flushPromises();
        expect(view.get('[data-palier-arrival="still"]').find('img').exists()).toBe(true);
        expect(view.find('video').exists()).toBe(false);
        expect(view.get(control).text()).toBe('Continuer');
        expect(view.emitted('complete')).toBeUndefined();
        await view.get(control).trigger('keydown', { key: 'Escape' });
        await view.get(control).trigger('click');
        expect(view.emitted('complete')).toEqual([[]]);
      } finally { view.unmount(); }
    },
  );

  it('arrête le film si les animations sont coupées pendant la scène', async () => {
    const view = open();
    try {
      await view.setProps({ motion: false });
      await view.get(control).trigger('click');
      expect(HTMLMediaElement.prototype.pause).toHaveBeenCalledTimes(1);
      expect(view.emitted('complete')).toEqual([[]]);
    } finally { view.unmount(); }
  });

  it('passe au plan fixe si la préférence système change pendant la lecture', async () => {
    const target = new EventTarget() as EventTarget & { matches: boolean };
    target.matches = false;
    vi.stubGlobal('matchMedia', () => target);
    const view = open();
    try {
      target.matches = true;
      target.dispatchEvent(new Event('change'));
      await flushPromises();
      expect(view.get('[data-palier-arrival="still"]').text()).toBe('Continuer');
      expect(view.find('video').exists()).toBe(false);
      expect(view.emitted('complete')).toBeUndefined();
    } finally { view.unmount(); }
  });
});
