import type { PalaceDialogueLine } from '../../dialogue/palaceDialogue';
import type { HallRestSceneId } from './hallRestScenes';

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

function thoughts(atSeconds: number, speaker: Hero): CinematicDialogueCue {
  return {
    atSeconds,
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
    atSeconds: 2.4,
    lines: [placeholder('porteur', 'neutral'), placeholder('mina', 'reassuring'), placeholder('thomas', 'pensive'), placeholder('mane', 'reassuring')],
  }],
  'duo-porteur-mina': [{
    atSeconds: 1.45,
    lines: [placeholder('porteur', 'pensive'), placeholder('mina', 'reassuring')],
  }],
  'duo-thomas-mane': [{
    atSeconds: 1.6,
    lines: [placeholder('thomas', 'pensive'), placeholder('mane', 'reassuring')],
  }],
  'duo-porteur-mane': [{
    atSeconds: 1.8,
    lines: [placeholder('porteur', 'neutral'), placeholder('mane', 'reassuring')],
  }],
  'duo-mina-mane': [{
    atSeconds: 1.55,
    lines: [placeholder('mina', 'pensive'), placeholder('mane', 'reassuring')],
  }],
  'solo-porteur': [thoughts(1.75, 'porteur')],
  'solo-mina': [thoughts(1.6, 'mina')],
  'solo-thomas': [thoughts(1.8, 'thomas')],
  'solo-mane': [thoughts(1.7, 'mane')],
};
