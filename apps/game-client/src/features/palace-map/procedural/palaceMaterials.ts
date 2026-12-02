import { ROOMS, THEMES, TILE, hashSeed } from '../composables/tilecraft';
import type { SpriteKey } from '../composables/useTerrainSprites';
import { HOSPITAL_ROOM } from './hospitalTheme';

const materials = ['plank', 'parchment', 'moss', 'fracture', 'ripple', 'marble', 'pulse',
  'carpet', 'flagstone', 'clinic', 'crystal'] as const;
export type SurfaceMaterial = typeof materials[number];
export const MATERIAL_SIZE = 64;

function roomProfile(theme: string) {
  const room = Object.hasOwn(ROOMS, theme) ? ROOMS[theme] : undefined;
  const name = room?.base ?? theme;
  const base = Object.hasOwn(THEMES, name) ? THEMES[name]! : THEMES.Threshold!;
  return { room, base };
}

export function paletteFor(theme: string, override?: SurfaceMaterial) {
  const { room, base } = roomProfile(theme);
  const surface = override ?? room?.surface ?? base.surface;
  const material = materials.find(candidate => candidate === surface) ?? 'flagstone';
  const useRug = material === 'carpet' && (override === 'carpet' || theme !== 'room.halldentree');
  return { material, top: (useRug ? room?.rug : undefined) ?? room?.top ?? base.top, trim: room?.riser ?? base.riser,
    shadow: room?.riserDeep ?? base.riserDeep, accent: room?.accent ?? base.accent };
}

export function groundRecipe(key: SpriteKey) {
  if (key.kind !== 'floor' || key.theme === HOSPITAL_ROOM || key.resolved || key.glow
      || (key.hidden && key.hidden !== 'none') || (key.danger && key.danger !== 'none')) return null;
  const surface = materials.find(material => material === key.surface);
  // A custom surface token we don't know must retain its authored definition.
  if (key.surface && !surface) return null;
  const theme = key.theme ?? 'Threshold';
  const seed = key.surfaceSeed ?? 0;
  return { theme, surface, lift: Math.max(0, Math.min(TILE.MAX, key.elevation)), variant: ((seed % 5) + 5) % 5,
    cliffLeft: !!key.cliffLeft, cliffRight: !!key.cliffRight,
    farLeft: !!key.cliffFarLeft, farRight: !!key.cliffFarRight };
}
export type GroundRecipe = NonNullable<ReturnType<typeof groundRecipe>>;

export function obstacleRecipe(key: SpriteKey) {
  if (key.kind !== 'obstacle' || key.theme === HOSPITAL_ROOM) return null;
  const theme = key.theme ?? 'Threshold';
  const { room, base } = roomProfile(theme);
  const variants = room?.walls ?? base.walls;
  const index = key.variant ?? 0;
  const variant = ((index % variants.length) + variants.length) % variants.length;
  return { theme, lift: Math.max(0, Math.min(TILE.MAX, key.elevation ?? 0)), variant,
    obstacle: variants[variant] ?? base.wall };
}
export type ObstacleRecipe = NonNullable<ReturnType<typeof obstacleRecipe>>;

export function generatedSurface(kind: SurfaceMaterial, variant: number) {
  const output = new Uint8Array(MATERIAL_SIZE ** 2 * 4);
  let seed = hashSeed(`${kind}:${variant}`);
  const noise = () => {
    seed = (Math.imul(seed, 1664525) + 1013904223) >>> 0;
    return seed / 0x100000000 - .5;
  };
  const phases = [noise(), noise(), noise()];
  const tau = Math.PI * 2;
  for (let y = 0; y < MATERIAL_SIZE; y++) for (let x = 0; x < MATERIAL_SIZE; x++) {
    const u = x / MATERIAL_SIZE, v = y / MATERIAL_SIZE, grain = noise();
    const a = Math.sin(tau * (u * 2 + v + phases[0]!));
    const b = Math.cos(tau * (v * 3 - u + phases[1]!));
    const wave = Math.sin(tau * (u + v * 3 + a * .25 + b * .14 + phases[2]!));
    let relief = 0;
    switch (kind) {
      case 'plank': relief = 13 * a + 8 * Math.sin(tau * (u * 10 + b * .18)) + 6 * grain; break;
      case 'parchment': relief = 10 * b + 5 * a + 12 * grain; break;
      case 'moss': relief = 12 * b * a + 14 * Math.max(0, wave) + 34 * grain; break;
      case 'fracture': relief = 20 * a - 38 * Math.pow((wave + 1) / 2, 20) + 13 * grain; break;
      case 'ripple': relief = 12 * Math.sin(tau * (v * 7 + a * .46)) + 6 * b; break;
      case 'marble': relief = 9 * a + 8 * b - 27 * Math.pow((wave + 1) / 2, 10); break;
      case 'pulse': relief = 21 * Math.pow((wave + 1) / 2, 6) - 13 * a + 12 * grain; break;
      case 'carpet': relief = 11 * Math.sin(x * Math.PI / 2) * Math.sin(y * Math.PI / 2)
        + 7 * a + 8 * Math.cos(tau * (u * 3 + v * 3 + b * .27)) + 15 * grain; break;
      case 'flagstone': relief = 11 * a * b + 9 * wave + 17 * grain; break;
      case 'clinic': relief = 9 * a + 22 * grain; break;
      case 'crystal': relief = 18 * Math.sign(a * b) + 11 * wave + 6 * grain; break;
    }
    const value = Math.round(211 + relief);
    output.set([value, value, value, 255], (y * MATERIAL_SIZE + x) * 4);
  }
  return output;
}
