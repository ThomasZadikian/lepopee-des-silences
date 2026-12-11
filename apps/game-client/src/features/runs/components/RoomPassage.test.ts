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
});
