import { gridPath } from './gridPath';
import hallProfile from '../../../assets/hall-diorama/hall.spatial.1.json';

export type HallSpatialPoint = Readonly<{ x: number; z: number }>;

const CELL = hallProfile.cellSize;
const COLUMNS = hallProfile.width;
const ROWS = hallProfile.height;
const [originX, originZ] = hallProfile.origin as [number, number];
const CELLS = COLUMNS * ROWS;

function cellFor({ x, z }: HallSpatialPoint): number {
  if (!Number.isFinite(x) || !Number.isFinite(z) || x < originX || x >= originX + COLUMNS * CELL
    || z < originZ || z >= originZ + ROWS * CELL) return -1;
  return Math.floor((z - originZ) / CELL) * COLUMNS + Math.floor((x - originX) / CELL);
}

function centerOf(index: number): HallSpatialPoint {
  return { x: originX + (index % COLUMNS + .5) * CELL, z: originZ + (Math.floor(index / COLUMNS) + .5) * CELL };
}

// Fixed footprints, compiled from the active diorama and shared with Game Engine.
// Neither a billboard's current rotation nor a faded column changes access.
const walkable = Uint8Array.from({ length: CELLS }, (_, id) =>
  Number(hallProfile.rows[Math.floor(id / COLUMNS)]?.[id % COLUMNS] === '.'));

const centerOfAnchor = ([column, row]: readonly number[]) => centerOf(row! * COLUMNS + column!);
export const HALL_SPATIAL_ENTRY = centerOfAnchor(hallProfile.entry);
const labels = {
  merchant: 'Près du comptoir', 'west-gallery': 'Galerie ouest', 'east-gallery': 'Galerie est',
  threshold: 'Au pied du grand escalier',
} as const;
export const HALL_SPATIAL_DESTINATIONS: readonly Readonly<{ id: string; label: string; point: HallSpatialPoint }>[] =
  Object.entries(labels).map(([id, label]) => ({
    id, label, point: centerOfAnchor(hallProfile.anchors[id as keyof typeof labels]),
  }));

export function isHallSpatialWalkable(point: HallSpatialPoint): boolean {
  const id = cellFor(point);
  return id >= 0 && walkable[id] === 1;
}

/** Local prototype path; cells are anchored to the room, never the viewport.
 * Exact blocked/outside destinations are refused rather than moved across a
 * wall or portal. A valid same-cell click returns a one-point path. */
export function findHallSpatialPath(start: HallSpatialPoint, goal: HallSpatialPoint): readonly HallSpatialPoint[] | null {
  return gridPath(walkable, COLUMNS, cellFor(start), cellFor(goal))?.map(centerOf) ?? null;
}
