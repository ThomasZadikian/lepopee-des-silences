import type { PalaceDialogueLine } from '../../dialogue/palaceDialogue';
import { HALL_REST_TIMING, type HallRestSceneId } from './hallRestScenes';

export interface CinematicDialogueCue {
  /** The earliest playback position at which the whole exchange pauses the film. */
  atSeconds: number;
  lines: readonly [PalaceDialogueLine, ...PalaceDialogueLine[]];
}

type Hero = 'porteur' | 'mina' | 'thomas' | 'mane';
function placeholder(
  speakerId: Hero,
  expression: 'neutral' | 'pensive' | 'alert' | 'reassuring',
  kind: 'speech' | 'thought' = 'speech',
): PalaceDialogueLine {
  return { speakerId, text: 'PLACEHOLDER', expression, kind };
}

function thoughts(speaker: Hero): CinematicDialogueCue {
  return {
    atSeconds: HALL_REST_TIMING.dialogueAtSeconds,
    lines: [placeholder(speaker, 'pensive', 'thought'), placeholder(speaker, 'reassuring', 'thought')],
  };
}

/** Timecodes refer to the current MP4s, not wall-clock seconds or animation settings. */
export const roomPassageDialogue: readonly CinematicDialogueCue[] = [{
  atSeconds: 2,
  lines: [placeholder('porteur', 'neutral'), placeholder('mina', 'alert')],
}];

export const palaceOpeningDialogue: readonly CinematicDialogueCue[] = [{
  atSeconds: 7.5,
  lines: [placeholder('mina', 'alert'), placeholder('thomas', 'pensive'), placeholder('mane', 'reassuring'), placeholder('porteur', 'neutral')],
}];

export const hallRestDialogue: Record<HallRestSceneId, readonly CinematicDialogueCue[]> = {
  groupe: [{
    atSeconds: HALL_REST_TIMING.dialogueAtSeconds,
    lines: [placeholder('porteur', 'neutral'), placeholder('mina', 'reassuring'), placeholder('thomas', 'pensive'), placeholder('mane', 'reassuring')],
  }],
  'duo-porteur-mina': [{
    atSeconds: HALL_REST_TIMING.dialogueAtSeconds,
    lines: [placeholder('porteur', 'pensive'), placeholder('mina', 'reassuring')],
  }],
  'duo-thomas-mane': [{
    atSeconds: HALL_REST_TIMING.dialogueAtSeconds,
    lines: [placeholder('thomas', 'pensive'), placeholder('mane', 'reassuring')],
  }],
  'duo-porteur-mane': [{
    atSeconds: HALL_REST_TIMING.dialogueAtSeconds,
    lines: [placeholder('porteur', 'neutral'), placeholder('mane', 'reassuring')],
  }],
  'duo-mina-mane': [{
    atSeconds: HALL_REST_TIMING.dialogueAtSeconds,
    lines: [placeholder('mina', 'pensive'), placeholder('mane', 'reassuring')],
  }],
  'solo-porteur': [thoughts('porteur')],
  'solo-mina': [thoughts('mina')],
  'solo-thomas': [thoughts('thomas')],
  'solo-mane': [thoughts('mane')],
};
