import { palaceExpressionSources } from './palaceDialogue';

const pending = new Map<string, HTMLImageElement>();
const warmed = new Set<string>();

/** Start requests before the first line without pausing playback or interactions. */
export function preloadDialogueExpressions(speakerIds: Iterable<string>) {
  if (typeof Image === 'undefined') return;
  for (const speakerId of speakerIds) {
    for (const source of palaceExpressionSources(speakerId)) {
      if (warmed.has(source) || pending.has(source)) continue;
      const image = new Image();
      pending.set(source, image);
      image.decoding = 'async';
      image.onload = () => {
        pending.delete(source);
        warmed.add(source);
      };
      image.onerror = () => { pending.delete(source); };
      image.src = source;
    }
  }
}
