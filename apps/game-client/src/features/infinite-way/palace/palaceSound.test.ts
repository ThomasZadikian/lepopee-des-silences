// @vitest-environment jsdom
import { afterEach, describe, expect, it, vi } from 'vitest';
import { palaceSound } from './palaceSound';

function audioFixture(initialState: AudioContextState = 'running') {
  const tones: { type: string; frequency: { value: number }; start: ReturnType<typeof vi.fn>; stop: ReturnType<typeof vi.fn> }[] = [];
  const gains: { gain: { value: number; setTargetAtTime: ReturnType<typeof vi.fn> } }[] = [];
  const audio = {
    state: initialState,
    currentTime: 0,
    destination: {},
    resume: vi.fn().mockRejectedValue(new Error('Audio permission needs an interaction')),
    close: vi.fn().mockResolvedValue(undefined),
    createGain() {
      const gain = {
        gain: {
          value: 0, setTargetAtTime: vi.fn(), setValueAtTime: vi.fn(),
          linearRampToValueAtTime: vi.fn(), exponentialRampToValueAtTime: vi.fn(),
        },
        connect: vi.fn(function (this: unknown) { return this; }),
      };
      gains.push(gain);
      return gain;
    },
    createOscillator() {
      const tone = {
        type: 'sine',
        frequency: { value: 0 },
        connect: vi.fn((envelope) => envelope),
        start: vi.fn(),
        stop: vi.fn(),
      };
      tones.push(tone);
      return tone;
    },
  };
  const constructor = vi.fn(function () { return audio; });
  vi.stubGlobal('AudioContext', constructor);
  return { audio, tones, gains, constructor };
}

afterEach(() => {
  vi.useRealTimers();
  vi.unstubAllGlobals();
});

describe('ambiance du Palais', () => {
  it('does not open an audio context for muted or unknown moods', () => {
    const { constructor } = audioFixture();
    const sound = palaceSound();
    sound.play('deuil', 0);
    sound.play('absent', .5);
    expect(constructor).not.toHaveBeenCalled();
    vi.stubGlobal('AudioContext', undefined);
    expect(() => sound.play('deuil', .5)).not.toThrow();
    sound.dispose();
  });

  it('updates volume without restarting the current motif and clears the next phrase on mute', async () => {
    vi.useFakeTimers();
    const { audio, tones, gains, constructor } = audioFixture();
    const sound = palaceSound();
    try {
      sound.play('fete', .5);
      expect(tones).toHaveLength(18);
      expect(gains[0]!.gain.value).toBeCloseTo(.07);
      sound.play('fete', .75);
      expect(tones).toHaveLength(18);
      expect(constructor).toHaveBeenCalledOnce();
      expect(gains[0]!.gain.setTargetAtTime).toHaveBeenCalledWith(.75 * .14, 0, .06);
      await vi.advanceTimersByTimeAsync(8000);
      expect(tones).toHaveLength(36);
      sound.play('fete', 0);
      expect(gains[0]!.gain.setTargetAtTime).toHaveBeenLastCalledWith(0, 0, .04);
      await vi.advanceTimersByTimeAsync(16000);
      expect(tones).toHaveLength(36);
    } finally { sound.dispose(); }
    expect(audio.close).toHaveBeenCalledOnce();
  });

  it('switches mood without layering previous phrases and leaves closed audio alone', async () => {
    vi.useFakeTimers();
    const { audio, tones, gains } = audioFixture();
    const sound = palaceSound();
    try {
      sound.play('hostile', 1);
      expect(tones).toHaveLength(12);
      expect(tones.every(tone => tone.type === 'triangle')).toBe(true);
      sound.play('assoupi', 1);
      expect(tones).toHaveLength(24);
      expect(tones[12]!.type).toBe('sine');
      expect(tones[15]!.start.mock.calls[0]![0]).toBeCloseTo(1.75);
      expect(gains[0]!.gain.setTargetAtTime).toHaveBeenLastCalledWith(0, 0, .04);
      audio.state = 'closed';
      await vi.advanceTimersByTimeAsync(16000);
      expect(tones).toHaveLength(24);
    } finally { sound.dispose(); }
  });

  it('waits for a suspended audio context without turning refusal into a client error', async () => {
    vi.useFakeTimers();
    const { audio, tones } = audioFixture('suspended');
    const sound = palaceSound();
    try {
      sound.play('curieux', .5);
      expect(audio.resume).toHaveBeenCalledOnce();
      expect(tones).toHaveLength(0);
      audio.state = 'running';
      await vi.advanceTimersByTimeAsync(16000);
      expect(tones).toHaveLength(12);
    } finally { sound.dispose(); }
  });
});
