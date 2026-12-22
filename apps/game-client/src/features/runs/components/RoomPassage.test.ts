// @vitest-environment jsdom
import { flushPromises, mount, type VueWrapper } from '@vue/test-utils';
import { afterEach, beforeEach, describe, expect, it, vi } from 'vitest';
import RoomPassage from './RoomPassage.vue';
import { hallHimlitDialogue, hallHimlitOutroDialogue } from './cinematicDialogue';

const echo = {
  props: ['line', 'previous'],
  emits: ['advance'],
  template: `<button class="echo-test" data-dialogue-advance @click="$emit('advance')">{{ line.text }}</button>`,
};
const mountClip = (variant: 'passage' | 'opening' | 'rest' | 'hall-himlit' | 'hall-himlit-outro' = 'passage', motion = true) =>
  mount(RoomPassage, { props: { variant, motion }, global: { stubs: { PalaceDialogue: echo } } });
const lines = (view: VueWrapper) => view.findComponent(echo);
async function seek(view: VueWrapper, second: number) {
  const media = view.get('video');
  media.element.currentTime = second;
  await media.trigger('timeupdate');
}
async function advanceUntilClosed(view: VueWrapper) {
  for (let count = 0; count < 10 && lines(view).exists(); count++) {
    await view.get('.echo-test').trigger('click');
  }
  expect(lines(view).exists()).toBe(false);
}

describe('RoomPassage', () => {
  beforeEach(() => {
    vi.spyOn(HTMLMediaElement.prototype, 'pause').mockImplementation(() => {});
  });
  afterEach(() => { vi.useRealTimers(); vi.restoreAllMocks(); });

  it.each(['playback', 'error', 'still'] as const)('shows both four-line Him’Lit exchanges once (%s)', async (mode) => {
    vi.useFakeTimers();
    const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined);
    const view = mountClip('hall-himlit', mode !== 'still');
    try {
      if (mode === 'playback') {
        expect(view.get('video').attributes('src')).toBe('/cinematics/hall-himlit-intro.mp4?v=4');
        expect(hallHimlitDialogue.map(cue => cue.atSeconds)).toEqual([4.5, 13.5]);
        await seek(view, hallHimlitDialogue[0]!.atSeconds - .1);
        expect(lines(view).exists()).toBe(false);
        await seek(view, hallHimlitDialogue[0]!.atSeconds + .01);
        await vi.advanceTimersByTimeAsync(60_000);
        expect(play).toHaveBeenCalledTimes(1);
      } else if (mode === 'error') await view.get('video').trigger('error');
      else expect(view.find('video').exists()).toBe(false);
      await view.vm.$nextTick();

      for (const [exchange, speakers] of [
        ['npc.himlit', 'npc.elise', 'porteur', 'mina'],
        ['npc.himlit', 'porteur', 'mane', 'thomas'],
      ].entries()) {
        for (const [index, speakerId] of speakers.entries()) {
          expect(lines(view).props('line')).toMatchObject({ speakerId, text: 'PLACEHOLDER' });
          expect(lines(view).props('previous')?.speakerId).toBe(speakers[index - 1]);
          const reverse = view.find('.room-passage__reverse');
          expect(reverse.exists()).toBe(mode === 'playback' && index >= (exchange ? 1 : 2));
          if (reverse.exists()) expect(reverse.attributes('src')).toContain('reverence-' + exchange);
          await view.get('.echo-test').trigger('click');
        }
        if (mode === 'playback') {
          expect(lines(view).exists()).toBe(false);
          expect(view.emitted('finish')).toBeUndefined();
          if (!exchange) {
            await seek(view, hallHimlitDialogue[1]!.atSeconds - .1);
            expect(lines(view).exists()).toBe(false);
            await seek(view, hallHimlitDialogue[1]!.atSeconds + .01);
          } else await view.get('video').trigger('ended');
        }
      }
      expect(view.emitted('finish')).toHaveLength(1);
      if (mode === 'still') expect(play).not.toHaveBeenCalled();
    } finally { view.unmount(); }
  });

  it.each([true, false])('plays both conclusion exchanges before finishing (motion=%s)', async (motion) => {
    const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined);
    const view = mountClip('hall-himlit-outro', motion);
    try {
      await view.vm.$nextTick();
      expect(view.get('dialog').attributes('data-hall-himlit-outro')).toBeDefined();
      expect(hallHimlitOutroDialogue.map(cue => cue.atSeconds)).toEqual([2.8, 9.0]);
      if (motion) expect(view.get('video').attributes('src')).toBe('/cinematics/hall-himlit-outro.mp4?v=5');
      if (!motion) expect(view.find('video').exists()).toBe(false);
      for (const [exchange, cue] of hallHimlitOutroDialogue.entries()) {
        if (motion) {
          expect(lines(view).exists()).toBe(false);
          await seek(view, cue.atSeconds - .05);
          expect(lines(view).exists()).toBe(false);
          await seek(view, cue.atSeconds + .05);
        }
        for (const [line, expected] of cue.lines.entries()) {
          expect(lines(view).props('line')).toMatchObject({ speakerId: expected.speakerId, text: 'PLACEHOLDER' });
          expect(lines(view).props('previous')?.speakerId).toBe(cue.lines[line - 1]?.speakerId);
          await view.get('.echo-test').trigger('click');
        }
        if (!exchange) expect(view.emitted('finish')).toBeUndefined();
      }
      if (motion) {
        expect(play).toHaveBeenCalledTimes(3);
        expect(view.emitted('finish')).toBeUndefined();
        await view.get('video').trigger('ended');
      } else expect(play).not.toHaveBeenCalled();
      expect(view.emitted('finish')).toEqual([[motion]]);
    } finally { view.unmount(); }
  });

  it('tries audio, then retries muted if autoplay policy blocks it', async () => {
    const play = vi.spyOn(HTMLMediaElement.prototype, 'play')
      .mockRejectedValueOnce(new DOMException('Blocked', 'NotAllowedError'))
      .mockResolvedValue(undefined);
    const view = mountClip();
    try {
      await flushPromises();
      expect(play).toHaveBeenCalledTimes(2);
      expect(view.get('video').element.muted).toBe(true);
      await view.get('video').trigger('playing');
      await seek(view, 3);
      await advanceUntilClosed(view);
      await view.get('video').trigger('ended');
      expect(view.emitted('finish')).toHaveLength(1);
    } finally { view.unmount(); }
  });

  it('presents the exchange on a still background if the film cannot play', async () => {
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue(undefined);
    const view = mountClip();
    try {
      await view.get('video').trigger('error');
      expect(lines(view).props('line').text).toBe('PLACEHOLDER');
      expect(lines(view).props('previous')).toBeUndefined();
      expect(view.get('video').attributes('hidden')).toBeDefined();
      expect(view.emitted('finish')).toBeUndefined();
      await advanceUntilClosed(view);
      await view.get('dialog').trigger('cancel');
      expect(view.emitted('finish')).toHaveLength(1);
    } finally { view.unmount(); }
  });

  it('shows the remaining exchange if media never starts or stalls after starting', async () => {
    vi.useFakeTimers();
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockImplementation(() => new Promise(() => {}));
    for (const starts of [false, true]) {
      const view = mountClip();
      try {
        if (starts) await view.get('video').trigger('playing');
        await vi.advanceTimersByTimeAsync(starts ? 4999 : 2199);
        expect(lines(view).exists()).toBe(false);
        await vi.advanceTimersByTimeAsync(1);
        expect(lines(view).props('line').text).toBe('PLACEHOLDER');
        await advanceUntilClosed(view);
        expect(view.emitted('finish')).toHaveLength(1);
      } finally { view.unmount(); }
    }
  });

  it('pauses the Palace V3 on the four portraits, resumes, and releases at natural completion', async () => {
    const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
    const pause = vi.mocked(HTMLMediaElement.prototype.pause);
    const view = mountClip('opening');
    try {
      const media = view.get('video');
      expect(media.attributes('src')).toContain('palace-opening.mp4');
      await media.trigger('playing');
      await seek(view, 6.44);
      expect(lines(view).exists()).toBe(false);
      await seek(view, 6.45);
      expect(pause).toHaveBeenCalledTimes(1);
      expect(lines(view).props('line')).toMatchObject({ speakerId: 'mina', text: 'PLACEHOLDER' });
      await advanceUntilClosed(view);
      expect(play).toHaveBeenCalledTimes(2);
      expect(media.element.currentTime).toBe(6.45);
      await seek(view, 13.94);
      expect(lines(view).exists()).toBe(false);
      expect(view.emitted('finish')).toBeUndefined();
      await media.trigger('ended');
      expect(view.emitted('finish')).toHaveLength(1);
    } finally { view.unmount(); }
  });

  it('pauses exactly once, remembers the preceding line, waits as long as needed, and resumes the same film', async () => {
    vi.useFakeTimers();
    const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
    const pause = vi.mocked(HTMLMediaElement.prototype.pause);
    const view = mountClip();
    try {
      const media = view.get('video');
      await media.trigger('playing');
      await seek(view, 1);
      expect(lines(view).exists()).toBe(false);
      await seek(view, 2.5);
      const first = lines(view).props('line');
      expect(first.text).toBe('PLACEHOLDER');
      expect(lines(view).props('previous')).toBeUndefined();
      expect(pause).toHaveBeenCalledTimes(1);
      await seek(view, 2.5);
      await media.trigger('playing'); // A queued browser event must not restart the watchdog.
      await vi.advanceTimersByTimeAsync(20000);
      expect(lines(view).props('line')).toEqual(first);
      expect(view.emitted('finish')).toBeUndefined();
      await view.get('.echo-test').trigger('click');
      expect(lines(view).props('previous')).toEqual(first);
      expect(lines(view).props('line').speakerId).not.toBe(first.speakerId);
      expect(play).toHaveBeenCalledTimes(1);
      await advanceUntilClosed(view);
      expect(view.get('video').element).toBe(media.element);
      expect(media.element.currentTime).toBe(2.5);
      expect(play).toHaveBeenCalledTimes(2);
      await seek(view, 3.5);
      expect(lines(view).exists()).toBe(false);
      expect(pause).toHaveBeenCalledTimes(1);
      await media.trigger('ended');
      expect(view.emitted('finish')).toHaveLength(1);
    } finally { view.unmount(); }
  });

  it('keeps already-read lines when media errors during a pause, resumes no failed media, and finishes once', async () => {
    const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
    const view = mountClip();
    try {
      await seek(view, 2.5);
      const first = lines(view).props('line');
      await view.get('video').trigger('error');
      expect(lines(view).props('line')).toEqual(first);
      await advanceUntilClosed(view);
      await view.get('video').trigger('ended');
      expect(play).toHaveBeenCalledTimes(1);
      expect(view.emitted('finish')).toHaveLength(1);
    } finally { view.unmount(); }
  });

  it.each(['cancel', 'click'] as const)('skips the whole presentation on %s while reading', async (event) => {
    const play = vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
    const view = mountClip();
    try {
      await seek(view, 2.5);
      expect(lines(view).exists()).toBe(true);
      await view.get(event === 'cancel' ? 'dialog' : '.room-passage__skip').trigger(event);
      await view.get('video').trigger('ended');
      expect(lines(view).exists()).toBe(false);
      expect(play).toHaveBeenCalledTimes(1);
      expect(view.emitted('finish')).toHaveLength(1);
    } finally { view.unmount(); }
  });

  it.each([
    ['groupe', 'porteur,mina,thomas,mane'],
    ['duo-porteur-mina', 'porteur,mina'],
    ['duo-thomas-mane', 'thomas,mane'],
    ['duo-porteur-mane', 'porteur,mane'],
    ['duo-mina-mane', 'mina,mane'],
    ['solo-porteur', 'porteur,porteur'],
    ['solo-mina', 'mina,mina'],
    ['solo-thomas', 'thomas,thomas'],
    ['solo-mane', 'mane,mane'],
  ].map(([id, speakers], index) => ({ id, speakers: speakers!.split(','), draw: (index + 0.5) / 9 })))(
    'can play $id with an exchange matching its cast and a stable selection',
    async ({ id, speakers, draw }) => {
      vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
      const random = vi.spyOn(Math, 'random').mockReturnValue(draw);
      const view = mountClip('rest');
      try {
        expect(view.get('dialog').attributes('data-rest-scene')).toBe(id);
        expect(view.get('video').attributes('src')).toContain('hall-rest-common.mp4');
        random.mockReturnValue((draw + 0.37) % 1);
        await view.get('video').trigger('playing');
        await seek(view, 3.69);
        expect(lines(view).exists()).toBe(false); // the full group and push-in are uninterrupted
        await seek(view, 3.70);
        expect(view.get('dialog').attributes('data-rest-phase')).toBe('dialogue');
        const figureCount = id === 'groupe' || id!.startsWith('solo-') ? 1 : 2;
        expect(view.findAll('[data-rest-camp-portrait]')).toHaveLength(figureCount);
        for (const speakerId of speakers) {
          expect(lines(view).props('line')).toMatchObject({
            speakerId,
            text: 'PLACEHOLDER',
            kind: id!.startsWith('solo-') ? 'thought' : 'speech',
          });
          expect(view.get('[data-rest-speaker=true]').attributes('data-rest-camp-portrait')).toBe(speakerId);
          await view.get('.echo-test').trigger('click');
        }
        expect(lines(view).exists()).toBe(false);
        expect(view.get('dialog').attributes('data-rest-phase')).toBe('outro');
        expect(view.find('[data-rest-camp-portrait]').exists()).toBe(false);
        expect(view.get('video').element.currentTime).toBe(3.70);
        expect(view.get('video').attributes('src')).toContain('hall-rest-common.mp4');
        expect(view.emitted('finish')).toBeUndefined();
        await view.get('video').trigger('ended');
        expect(view.emitted('finish')).toEqual([[true]]);
      } finally { view.unmount(); }
    },
  );

  it('renders the actual Echo within the overlay, with no history until the next line', async () => {
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
    const view = mount(RoomPassage);
    try {
      await seek(view, 2.5);
      const overlay = view.get('.room-passage__dialogue');
      expect(overlay.get('[data-dialogue-active]').text()).toContain('Le Porteur');
      expect(overlay.get('img').attributes('src')).toContain('porteur');
      expect(overlay.find('[data-dialogue-previous]').exists()).toBe(false);
      await overlay.get('[data-dialogue-advance]').trigger('click');
      expect(overlay.find('[data-dialogue-previous]').exists()).toBe(false);
      expect(overlay.get('[data-dialogue-text]').text()).toBe('PLACEHOLDER');
      await overlay.get('[data-dialogue-advance]').trigger('click');
      expect(overlay.get('[data-dialogue-previous]').text()).toContain('Le Porteur');
      expect(overlay.get('[data-dialogue-active]').text()).toContain('Mina');
      await overlay.get('[data-dialogue-advance]').trigger('click');
      expect(view.find('.room-passage__dialogue').exists()).toBe(true);
      await overlay.get('[data-dialogue-advance]').trigger('click');
      expect(view.find('.room-passage__dialogue').exists()).toBe(false);
    } finally { view.unmount(); }
  });

  it('lets keyboard focus enter the exchange and return to the skip button when reading ends', async () => {
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
    const view = mount(RoomPassage, { attachTo: document.body, global: { stubs: { PalaceDialogue: echo } } });
    try {
      await seek(view, 2.5);
      expect(document.activeElement).toBe(view.get('.echo-test').element);
      await advanceUntilClosed(view);
      expect(document.activeElement).toBe(view.get('.room-passage__skip').element);
    } finally { view.unmount(); }
  });

  it('offers the exchange once even when ended arrives before its final timeupdate', async () => {
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
    const view = mountClip();
    try {
      await view.get('video').trigger('ended');
      expect(lines(view).props('line').text).toBe('PLACEHOLDER');
      await advanceUntilClosed(view);
      expect(view.emitted('finish')).toHaveLength(1);
    } finally { view.unmount(); }
  });

  it('does not count repeated timeupdate events at the same time as playback progress', async () => {
    vi.useFakeTimers();
    vi.spyOn(HTMLMediaElement.prototype, 'play').mockResolvedValue();
    const view = mountClip('opening');
    try {
      const media = view.get('video');
      await media.trigger('playing');
      await vi.advanceTimersByTimeAsync(4999);
      await media.trigger('timeupdate');
      expect(lines(view).exists()).toBe(false);
      await vi.advanceTimersByTimeAsync(1);
      expect(lines(view).props('line').text).toBe('PLACEHOLDER');
      await advanceUntilClosed(view);
      expect(view.emitted('finish')).toHaveLength(1);
    } finally { view.unmount(); }
  });
});
