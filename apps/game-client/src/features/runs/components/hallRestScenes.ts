/** Stable scene IDs let dialogue attach to a shot independently of its media file. */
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
