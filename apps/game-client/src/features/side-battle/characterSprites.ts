import type { Fighter } from './battle';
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

export function characterSpritesEnabled(search = typeof window === 'undefined' ? '' : window.location.search) {
  const params = new URLSearchParams(search);
  return params.get('figures') !== 'original' && params.get('porteur') !== 'original';
}

export function characterSpriteFor(fighter: Pick<Fighter, 'side' | 'figure' | 'sourceKey'>, enabled: boolean) {
  if (!enabled || !characterAtlas(fighter.figure)) return undefined;
  const key = fighter.sourceKey?.trim().toLowerCase();
  // Undefined catalogue allies can share the original Porteur shape as a fallback.
  if (fighter.figure === 'porteur' && (fighter.side !== 'ally'
    || key !== 'character.player.self' && key !== 'archetype.porteur')) return undefined;
  return fighter.figure;
}

export function combatSpriteView(side: Fighter['side'], turning: boolean): SpriteView {
  return (side === 'ally') !== turning ? 'E' : 'W';
}
