/** All nine conversation IDs share one 60 fps film. Time is paused at the dialogue cue. */
export const HALL_REST_TIMING = {
  durationSeconds: 13, focusAtSeconds: 1.94, dialogueAtSeconds: 3.70,
  fireZoomAtSeconds: 8.15, fadeOutAtSeconds: 11.70,
} as const;

export type HallRestHero = 'porteur' | 'mina' | 'thomas' | 'mane';
const HERO_X: Record<HallRestHero, number> = { porteur: .25, mina: .40, thomas: .58, mane: .75 };

export const hallRestScenes = [
  { id: 'groupe', cast: ['porteur', 'mina', 'thomas', 'mane'], zoom: 1 },
  { id: 'duo-porteur-mina', cast: ['porteur', 'mina'], zoom: 1.55 },
  { id: 'duo-thomas-mane', cast: ['thomas', 'mane'], zoom: 1.55 },
  { id: 'duo-porteur-mane', cast: ['porteur', 'mane'], zoom: 1.14 },
  { id: 'duo-mina-mane', cast: ['mina', 'mane'], zoom: 1.33 },
  { id: 'solo-porteur', cast: ['porteur'], zoom: 1.85 },
  { id: 'solo-mina', cast: ['mina'], zoom: 1.85 },
  { id: 'solo-thomas', cast: ['thomas'], zoom: 1.85 },
  { id: 'solo-mane', cast: ['mane'], zoom: 1.85 },
] as const;

export type HallRestScene = (typeof hallRestScenes)[number];
export type HallRestSceneId = HallRestScene['id'];

export function chooseHallRestScene() {
  return hallRestScenes[Math.floor(Math.random() * hallRestScenes.length)]!;
}

const clamp = (x: number, min: number, max: number) => Math.min(max, Math.max(min, x));
const mix = (a: number, b: number, u: number) => a + (b - a) * u;

function smooth(a: number, b: number, t: number) {
  const x = clamp((t - a) / (b - a), 0, 1);
  return x * x * (3 - 2 * x);
}

export function sampleHallRestFrame(scene: HallRestScene, t: number, motion: boolean) {
  if (!motion) return { x: 0, y: 0, zoom: 1, black: 0 };
  const { focusAtSeconds, dialogueAtSeconds, fireZoomAtSeconds, fadeOutAtSeconds, durationSeconds } = HALL_REST_TIMING;
  const center = scene.cast.reduce<number>((sum, hero) => sum + HERO_X[hero], 0) / scene.cast.length;
  const focus = smooth(focusAtSeconds, dialogueAtSeconds, t);
  const recenter = smooth(dialogueAtSeconds + .16, dialogueAtSeconds + 2.35, t);
  const fire = smooth(fireZoomAtSeconds, durationSeconds - .39, t);
  const zoom = mix(mix(mix(1, scene.zoom, focus), 1, recenter), 2.5, fire);
  const focusX = mix(.5, center, focus * (1 - recenter));
  const focusY = mix(mix(.51, .52, focus * (1 - recenter)), .655, fire);
  return {
    x: 100 * clamp(.5 - focusX * zoom, 1 - zoom, 0),
    y: 100 * clamp(.5 - focusY * zoom, 1 - zoom, 0),
    zoom,
    black: smooth(fadeOutAtSeconds, durationSeconds - .09, t),
  };
}
