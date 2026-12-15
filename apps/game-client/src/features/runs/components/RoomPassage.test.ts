// @vitest-environment jsdom
import { flushPromises, mount } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import RoomPassage from './RoomPassage.vue';

describe('RoomPassage', () => {
  beforeEach(() => {
    vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
  });
  afterEach(() => { vi.useRealTimers(); vi.restoreAllMocks(); });

  it('tries audio, then retries muted if autoplay policy blocks it', async () => {
    const play = vi.spyOn(HTMLMediaElement.prototype, 'play')
      .mockRejectedValueOnce(new DOMException('Blocked', 'NotAllowedError'))
      .mockResolvedValueOnce(undefined);
    const view = mount(RoomPassage);
    try {
      await flushPromises();
      expect(play).toHaveBeenCalledTimes(2);
      expect(view.get('video').element.muted).toBe(true);
      await view.get('video').trigger('playing');
      await view.get('video').trigger('ended');
      expect(view.emitted('finish')).toHaveLength(1);
    } finally { view.unmount(); }
  });

  it('continues immediately on a media error rather than trapping the player', async () => {
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined);
    const view = mount(RoomPassage);
    try {
      await view.get('video').trigger('error');
      await view.get('button').trigger('click');
      expect(view.emitted('finish')).toHaveLength(1);
    } finally { view.unmount(); }
  });

  it('continues if media never starts or stalls after starting', async () => {
    vi.useFakeTimers();
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockImplementation(() => new Promise(() => {}));
    for (const starts of [false, true]) {
      const view = mount(RoomPassage);
      try {
        if (starts) await view.get('video').trigger('playing');
        vi.advanceTimersByTime(starts ? 6499 : 2199);
        expect(view.emitted('finish')).toBeUndefined();
        vi.advanceTimersByTime(1);
        expect(view.emitted('finish')).toHaveLength(1);
      } finally { view.unmount(); }
    }
  });
  it('plays the Palace film past 6.5 seconds and releases on natural completion', async () => {
    vi.useFakeTimers();
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
    const view = mount(RoomPassage, { props: { variant: 'opening' } });
    try {
      const media = view.get('video');
      expect(media.attributes('src')).toContain('palace-opening.mp4');
      await media.trigger('playing');
      for (let second = 1; second <= 21; second++) {
        vi.advanceTimersByTime(1000);
        media.element.currentTime = second;
        await media.trigger('timeupdate');
        expect(view.emitted('finish')).toBeUndefined();
      }
      await media.trigger('ended');
      expect(view.emitted('finish')).toHaveLength(1);
    } finally { view.unmount(); }
  });

  it.each([
    ['groupe', 'cinematics/hall-rest.mp4'],
    ['duo-porteur-mina', 'cinematics/hall-rest/duo-porteur-mina.mp4'],
    ['duo-thomas-mane', 'cinematics/hall-rest/duo-thomas-mane.mp4'],
    ['duo-porteur-mane', 'cinematics/hall-rest/duo-porteur-mane.mp4'],
    ['duo-mina-mane', 'cinematics/hall-rest/duo-mina-mane.mp4'],
    ['solo-porteur', 'cinematics/hall-rest/solo-porteur.mp4'],
    ['solo-mina', 'cinematics/hall-rest/solo-mina.mp4'],
    ['solo-thomas', 'cinematics/hall-rest/solo-thomas.mp4'],
    ['solo-mane', 'cinematics/hall-rest/solo-mane.mp4'],
  ].map(([id, path], index) => ({ id, path, draw: (index + 0.5) / 9 })))(
    'can play $id without changing the selection mid-clip',
    async ({ id, path, draw }) => {
      vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
      const random = vi.spyOn(Math, 'random').mockReturnValue(draw);
      const view = mount(RoomPassage, { props: { variant: 'rest' } });
      try {
        expect(view.get('dialog').attributes('data-rest-scene')).toBe(id);
        expect(view.get('video').attributes('src')).toContain(path!);
        random.mockReturnValue((draw + 0.37) % 1);
        await view.get('video').trigger('playing');
        view.get('video').element.currentTime = 1;
        await view.get('video').trigger('timeupdate');
        expect(view.get('video').attributes('src')).toContain(path!);
      } finally { view.unmount(); }
    },
  );

  it('releases the opening if playback freezes even with repeated timeupdate events', async () => {
    vi.useFakeTimers();
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
    const view = mount(RoomPassage, { props: { variant: 'opening' } });
    try {
      const media = view.get('video');
      await media.trigger('playing');
      vi.advanceTimersByTime(4999);
      await media.trigger('timeupdate');
      expect(view.emitted('finish')).toBeUndefined();
      vi.advanceTimersByTime(1);
      expect(view.emitted('finish')).toHaveLength(1);
    } finally { view.unmount(); }
  });

});
