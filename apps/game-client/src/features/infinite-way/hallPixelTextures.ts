import {
  ClampToEdgeWrapping, DataTexture, NearestFilter, NearestMipmapLinearFilter,
  RepeatWrapping, SRGBColorSpace,
} from 'three';

export type HallPixelSurface = 'stone' | 'carpet' | 'wall' | 'panel' | 'wood' | 'brass' | 'ivory';

type Rgb = readonly [number, number, number];
type Sample = (x: number, y: number) => Rgb;

const sizes: Record<HallPixelSurface, readonly [number, number]> = {
  stone: [64, 64], carpet: [128, 640], wall: [128, 96], panel: [192, 96],
  wood: [64, 64], brass: [32, 32], ivory: [48, 96],
};

function grain(x: number, y: number, seed: number) {
  let bits = Math.imul(x + 197, 0x9e3779b1) ^ Math.imul(y + 389, 0x85ebca77) ^ Math.imul(seed + 83, 0xc2b2ae3d);
  bits = Math.imul(bits ^ (bits >>> 15), 0x27d4eb2d);
  return ((bits ^ (bits >>> 15)) >>> 24) / 255;
}

function wrap(value: number, count: number) {
  return ((value % count) + count) % count;
}

function soften(n: number) { return n * n * (3 - 2 * n); }
function mix(a: number, b: number, t: number) { return a + (b - a) * t; }

// Periodic value noise. Authored shapes and shading are evaluated per texel;
// there is no framebuffer filter, randomized frame noise, or bitmap input.
function clouds(u: number, v: number, frequency: number, seed: number) {
  const x = u * frequency, y = v * frequency;
  const i = Math.floor(x), j = Math.floor(y);
  const a = wrap(i, frequency), b = wrap(j, frequency);
  const c = wrap(i + 1, frequency), d = wrap(j + 1, frequency);
  const s = soften(x - i), t = soften(y - j);
  return mix(mix(grain(a, b, seed), grain(c, b, seed), s),
    mix(grain(a, d, seed), grain(c, d, seed), s), t);
}

function tint([r, g, b]: Rgb, offset: number): Rgb {
  return [r + offset, g + offset, b + offset];
}

function stone(variant: number): Sample {
  return (x, y) => {
    const u = x / 64, v = y / 64, seed = 31 + variant;
    const field = clouds(u, v, 3, seed) * .63 + clouds(u, v, 8, seed + 9) * .37;
    const bend = .68 * clouds(u, v, 3, seed + 17) + .22 * clouds(u, v, 10, seed - 2);
    const line = Math.abs(Math.sin(Math.PI * (u * 2 + v + bend)));
    const finer = Math.abs(Math.sin(Math.PI * (u + v * 3 - bend * 1.6)));
    const tracing = clouds(u, v, 4, seed + 2);
    const vein = line < .10 && tracing > .34 ? 13 : line < .17 ? 6
      : finer < .09 && tracing > .57 ? 7 : 0;
    const speck = grain(x, y, seed);
    const shade = Math.round(field * 8) * 4 - 15 + Math.floor(speck * 5) - 2 + (speck > .985 ? 7 : 0);
    const edge = Math.min(x, y, 63 - x, 63 - y);
    const lip = edge === 0 ? -12 : edge === 1 ? 6 : 0;
    const shift = (variant % 4) * 3 - 4;
    return tint([42 + shift, 76 + shift, 80 + shift], shade + vein + lip);
  };
}

const wine: Rgb = [107, 41, 58];
const ink: Rgb = [65, 27, 46];
const red: Rgb = [145, 62, 76];
const gold: Rgb = [179, 127, 66];
const ocher: Rgb = [144, 92, 54];
const linen: Rgb = [210, 156, 91];
const jade: Rgb = [97, 113, 93];

function carpet(x: number, y: number): Rgb {
  const edge = Math.min(x, 127 - x, y, 639 - y);
  const dx = Math.min(x, 127 - x), dy = Math.min(y, 639 - y);
  const axis = dx < dy ? y : x;
  const thread = ((x + y) % 2) * 5 - 2 + Math.floor(grain(x, y, 53) * 7) - 3;
  const dye = Math.round(clouds(x / 128, y / 640, 9, 57) * 6) * 3 - 7;
  let pigment: Rgb = wine;

  if (edge < 3) pigment = (axis % 4 < 2) ? ocher : ink; // fringe
  else if (edge === 4 || edge === 14 || edge === 17) pigment = gold;
  else if (edge < 6 || (edge > 11 && edge < 17)) pigment = ink;
  else if (edge < 12) {
    // Fleur-de-lis border laid out in a continuous stitched strip.
    const tip = Math.abs((axis % 16) - 7.5);
    pigment = (tip + Math.abs(edge - 8.5) * 1.5 < 5) ? linen
      : ((axis + edge) % 8 === 0 ? ocher : red);
  } else {
    // Repeated lozenge with four petal lobes, ironwork outline and smaller
    // side blossoms. The repeat is explicit, like a woven loom pattern.
    const localY = Math.abs(wrap(y - 20, 100) - 49.5);
    const sx = Math.abs(x - 63.5), sy = localY;
    const diamond = sx + sy * .77;
    const petal = Math.min(Math.abs(sx - 9) + sy * .66, sx + Math.abs(sy - 10) * .75);
    if (diamond < 31) pigment = ink;
    if (Math.abs(diamond - 30) < 1.4) pigment = ocher;
    if (Math.abs(diamond - 25.5) < 1.1) pigment = red;
    if (diamond < 23 && petal < 7) pigment = red;
    if (diamond < 23 && Math.abs(petal - 7) < 1) pigment = gold;
    if (sx + sy < 5) pigment = linen;
    if (Math.abs(sx - 34) + Math.abs(sy - 24) < 5) pigment = jade;
    if (Math.abs(sx - 34) + Math.abs(sy - 24) < 2.5) pigment = gold;
    const leaf = Math.abs(sx - (14 + .5 * (sy - 30)));
    if (sy > 31 && sy < 46 && leaf < 2) pigment = ocher;
    if (sy > 32 && sy < 45 && Math.abs(leaf - 2) < 1) pigment = red;
  }
  return tint(pigment, thread + dye);
}

function wall(variant: number): Sample {
  return (x, y) => {
    const course = Math.floor(y / 16);
    const bx = wrap(x + (course % 2 ? 16 : 0), 128), by = y % 16;
    const block = Math.floor(bx / 32);
    const i = bx % 32, seed = 61 + variant;
    const offset = Math.round(grain(block, course, seed) * 7) * 4 - 14;
    const chipped = (i === 1 || by === 1) && grain(x, y, seed) < .24;
    if (by === 0 || i === 0 || chipped) return [31, 49, 56];
    const lip = i === 1 || by === 1 ? 11 : i === 31 || by === 15 ? -6 : 0;
    const surface = Math.round(clouds(x / 128, y / 96, 7, seed) * 8) * 2 - 7;
    return tint([56, 83, 87], offset + lip + surface);
  };
}

const petrol: Rgb = [45, 70, 72];
const bronzeShadow: Rgb = [56, 55, 48];
const bronze: Rgb = [122, 103, 70];
const burnished: Rgb = [157, 125, 79];

function panel(x: number, y: number): Rgb {
  const edge = Math.min(x, 191 - x, y, 95 - y);
  // Mirror the metal engraving across both axes. Discrete highlights sit
  // inside the contours instead of tinting the whole petrol wood panel.
  const a = Math.abs(x - 95.5), b = Math.abs(y - 47.5);
  const r = Math.hypot(a, b);
  const angle = Math.atan2(b, a);
  const petals = 14 + 8.5 * (Math.cos(angle * 4) ** 2);
  const lozenge = a + b * 1.48;
  const round = (radius: number, thickness: number) => Math.abs(r - radius) < thickness;
  const pigment = Math.round(clouds(x / 192, y / 96, 7, 103) * 7) * 3 - 10;
  const chalk = Math.floor(grain(x, y, 107) * 5) - 2;
  let metal: Rgb = petrol;
  const corner = a + b;
  if (edge < 3 || (edge < 9 && corner > 128)) metal = bronzeShadow;
  if (edge === 4 || (edge === 8 && corner < 130)) metal = bronze;
  if (edge === 9 && corner < 130) metal = bronzeShadow;
  if (edge < 14 && Math.abs(corner - 130) < 1.2) metal = bronze;
  if (round(26.5, 2.2) || Math.abs(lozenge - 32) < 2) metal = bronzeShadow;
  if (round(26, .8) || Math.abs(lozenge - 31) < .8) metal = bronze;

  if (r < petals && r > 3) metal = [88, 88, 65];
  if (Math.abs(r - petals) < 1.35 || r < 3.8) metal = burnished;
  if (Math.abs(r - petals + 3.5) < .7 || round(7, .9)) metal = bronzeShadow;

  // Trailing stems peaking at each corner and leaf pairs cut into the metal.
  if (a > 30 && a < 82) {
    const t = (a - 30) / 52;
    const vine = 8 + Math.sin(t * Math.PI) * 16;
    const s = Math.abs(b - vine);
    const leaf = Math.abs((a % 14) - 7) + Math.abs(b - vine - 4.5) * 1.35;
    const opposing = Math.abs(((a + 6) % 14) - 7) + Math.abs(b - vine + 4.5) * 1.35;
    if (s < 2.2) metal = bronzeShadow;
    if (s < 1.1 || leaf < 4.8 || opposing < 3.8) metal = bronze;
    if (leaf < 2.1 || opposing < 1.55) metal = burnished;
    const scroll = Math.hypot(a - 78, b - 11);
    if (Math.abs(scroll - 6) < 1 && a < 79) metal = bronze;
    if (scroll < 2) metal = burnished;
  }
  return tint(metal, pigment + chalk);
}

function wood(x: number, y: number): Rgb {
  const u = x / 64, v = y / 64;
  const dx = (u - .61) * 4.8, dy = (v - .58) * 2.4;
  const knot = Math.sqrt(dx * dx + dy * dy);
  const localGrain = knot < 1 ? (1 - knot) ** 2 * 1.9 : 0;
  const wobble = clouds(u, v, 3, 73) * 1.4 + localGrain;
  const line = Math.abs(Math.sin(Math.PI * (u * 14 + wobble)));
  const knotShade = knot < .16 ? -19 : knot < .22 ? 13 : 0;
  return tint([91, 52, 48], Math.round(clouds(u, v, 6, 79) * 8) * 3 - 13
    + (line > .65 ? 8 : -7) + knotShade);
}

function brass(x: number, y: number): Rgb {
  const wear = clouds(x / 32, y / 32, 5, 89);
  const patina = Math.round(wear * 8) * 5 - 23;
  return tint(wear < .25 ? [123, 108, 72] : [182, 136, 74], patina + (x % 5 === 0 ? 6 : 0));
}

function ivory(x: number, y: number): Rgb {
  const u = x / 48, v = y / 96;
  const strata = Math.abs(Math.sin(Math.PI * (u * 2 + v * 3 + clouds(u, v, 3, 93) * .6)));
  const mineral = Math.round(clouds(u, v, 7, 97) * 8) * 4 - 15;
  return tint([187, 176, 150], mineral + (strata < .10 ? -23 : strata < .24 ? -11 : 0));
}

function sampleFor(surface: HallPixelSurface, variant: number): Sample {
  switch (surface) {
    case 'stone': return stone(variant);
    case 'carpet': return carpet;
    case 'wall': return wall(variant);
    case 'panel': return panel;
    case 'wood': return wood;
    case 'brass': return brass;
    case 'ivory': return ivory;
  }
}

/** Each texture belongs to its room instance, which may set the UV repeat and
 * dispose it alongside its materials. Rug and panel have authored edges, not repeating tiles. */
export function createHallPixelTexture(surface: HallPixelSurface, variant = 0): DataTexture {
  const [width, height] = sizes[surface];
  const rgba = new Uint8Array(width * height * 4);
  const paint = sampleFor(surface, variant);
  for (let y = 0; y < height; y++) {
    for (let x = 0; x < width; x++) {
      const [r, g, b] = paint(x, y);
      const offset = (y * width + x) * 4;
      rgba[offset] = Math.max(0, Math.min(255, r));
      rgba[offset + 1] = Math.max(0, Math.min(255, g));
      rgba[offset + 2] = Math.max(0, Math.min(255, b));
      rgba[offset + 3] = 255;
    }
  }
  const texture = new DataTexture(rgba, width, height);
  texture.name = `Hall · pixels · ${surface}`;
  texture.colorSpace = SRGBColorSpace;
  texture.wrapS = texture.wrapT = surface === 'carpet' || surface === 'panel' ? ClampToEdgeWrapping : RepeatWrapping;
  texture.magFilter = NearestFilter;
  texture.minFilter = NearestMipmapLinearFilter;
  texture.generateMipmaps = true;
  texture.needsUpdate = true;
  return texture;
}
