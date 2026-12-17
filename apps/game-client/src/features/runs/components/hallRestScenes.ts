/** Shared 60 fps edit: dialogue at the settled portrait, then a two-second push into the fire. */
export const HALL_REST_TIMING = {
  durationSeconds: 7.75, dialogueAtSeconds: 2.85, fireZoomAtSeconds: 5.03, fadeOutAtSeconds: 7.03,
} as const;

// The MP4s live under public/ and have no build fingerprint.
export const HALL_REST_MEDIA_REVISION = 'embers-outro' as const;

/** Stable scene IDs link dialogue to the selected cut independently of its media file. */
export const hallRestScenes = [
  { id: 'groupe', path: 'cinematics/hall-rest.mp4' },
  { id: 'duo-porteur-mina', path: 'cinematics/hall-rest/duo-porteur-mina.mp4' },
  { id: 'duo-thomas-mane', path: 'cinematics/hall-rest/duo-thomas-mane.mp4' },
  { id: 'duo-porteur-mane', path: 'cinematics/hall-rest/duo-porteur-mane.mp4' },
  { id: 'duo-mina-mane', path: 'cinematics/hall-rest/duo-mina-mane.mp4' },
  { id: 'solo-porteur', path: 'cinematics/hall-rest/solo-porteur.mp4' },
  { id: 'solo-mina', path: 'cinematics/hall-rest/solo-mina.mp4' },
  { id: 'solo-thomas', path: 'cinematics/hall-rest/solo-thomas.mp4' },
  { id: 'solo-mane', path: 'cinematics/hall-rest/solo-mane.mp4' },
] as const;

export type HallRestSceneId = (typeof hallRestScenes)[number]["id"];

export function chooseHallRestScene() {
  return hallRestScenes[Math.floor(Math.random() * hallRestScenes.length)]!;
}
