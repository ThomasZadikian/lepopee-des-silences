import characterCast from './characterCast.json';

export type SpriteView = 'SE' | 'SW' | 'N' | 'E' | 'W' | 'S';
export const spriteFrames: Record<SpriteView, readonly [number, number]> = {
  S: [0, 0], SE: [64, 0], E: [128, 0], N: [0, 64], SW: [64, 64], W: [128, 64],
};
export const spriteCell = 64;
export const spriteAtlasWidth = 192;
export const spriteAtlasHeight = 128;
export const spriteFoot = 60;
export const spriteBody = 56;
export const porteurHallHeight = 1.75;

// A PNG alone never adds a character to the Hall casting. The same
// inventory also drives the artist reference export.
const hallSpriteKeys = new Set(Object.entries(characterCast)
  .filter(([, entry]) => entry.scope === 'hall').map(([figure]) => figure));

const urls = import.meta.glob<string>('../../assets/character-sprites/*.png', { eager: true, import: 'default', query: '?url' });
export function characterAtlas(figure: string | null | undefined) {
  return figure && hallSpriteKeys.has(figure) ? urls[`../../assets/character-sprites/${figure}.png`] : undefined;
}
