import { computed, onScopeDispose, ref } from 'vue';
import { allowsPalaceCinematic } from '../infinite-way/motionPreference';

export function useDialogueMotion(setting: () => boolean | undefined) {
  const media = typeof window !== 'undefined' ? window.matchMedia?.('(prefers-reduced-motion: reduce)') : undefined;
  const reduced = ref(media?.matches ?? false);
  const onChange = (event: MediaQueryListEvent) => { reduced.value = event.matches; };
  media?.addEventListener?.('change', onChange);
  onScopeDispose(() => media?.removeEventListener?.('change', onChange));
  return computed(() => !reduced.value && (setting() ?? (typeof window !== 'undefined' && allowsPalaceCinematic())));
}

/** Reveal whole graphemes, keeping timed combat barks readable before their cue ends. */
export function revealDialogueText(text: string, compact: boolean, update: (shown: string, done: boolean) => void) {
  const ends = typeof Intl.Segmenter === 'function'
    ? Array.from(new Intl.Segmenter('fr', { granularity: 'grapheme' }).segment(text), ({ index, segment }) => index + segment.length)
    : Array.from(text).reduce<number[]>((positions, character) => {
      positions.push((positions.at(-1) ?? 0) + character.length);
      return positions;
    }, []);
  const duration = Math.min(ends.length * (compact ? 17 : 30), compact ? 640 : 3600);
  const start = Date.now();
  const interval = Math.min(compact ? 17 : 30, duration);
  const timer = setInterval(() => {
    const elapsed = Date.now() - start;
    if (elapsed >= duration) {
      cancel();
      update(text, true);
    } else {
      const shown = Math.floor(elapsed / duration * ends.length);
      update(shown ? text.slice(0, ends[shown - 1]) : '', false);
    }
  }, interval);
  function cancel() { clearInterval(timer); }
  return cancel;
}
