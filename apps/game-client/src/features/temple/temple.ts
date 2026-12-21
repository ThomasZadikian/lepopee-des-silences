import { gridPath } from '../infinite-way/spatial/gridPath';
import type { Point } from '../camp/camp';

// All anchors are normalized to the painted canvas, not the viewport.
export const width = 1600;
export const height = 900;
export const entrance = { x: 800, y: 792 };
export const inscription = { x: 448, y: 546 };
export const threshold = { x: 800, y: 552 };
export const exit = { x: 800, y: 472 };
const tile = 8;
const columns = width / tile;
const rows = Math.ceil(height / tile);
const center = (i: number) => ({ x: i % columns * tile, y: Math.floor(i / columns) * tile });
const cell = ({ x, y }: Point) => Math.round(y / tile) * columns + Math.round(x / tile);

function floor({ x, y }: Point, open: boolean) {
  if (open && y >= 464 && y < 515 && Math.abs(x - 800) <= 91) return true;
  if (y < 512 || y > 860) return false;
  const halfWidth = 474 + (y - 512) * .41;
  if (Math.abs(x - 800) > halfWidth) return false;
  return true;
}

const mask = (open: boolean) => Uint8Array.from({ length: columns * rows }, (_, i) => +floor(center(i), open));
const masks = [mask(false), mask(true)];
export function templeWalkable(p: Point, open: boolean) {
  return p.x >= 0 && p.x < width - tile / 2 && p.y >= 0 && p.y < height
    && masks[+open]![cell(p)] === 1;
}
export function templePath(from: Point, to: Point, open: boolean) {
  if (!templeWalkable(from, open) || !templeWalkable(to, open)) return [];
  return gridPath(masks[+open]!, columns, cell(from), cell(to))?.map(center) ?? [];
}
export const symbols = [
  { id: 'sun', glyph: '☉', name: 'Soleil' },
  { id: 'moon', glyph: '☾', name: 'Croissant' },
  { id: 'star', glyph: '✧', name: 'Étoile' },
] as const;
export type SymbolId = typeof symbols[number]['id'];
export const carvedSymbol: SymbolId = 'moon';
export const unlocks = (observed: boolean, selected: SymbolId) => observed && selected === carvedSymbol;
