import hall from '../../../assets/hall-diorama/hall.spatial.1.json';
import palier from '../../../assets/palier/palier.spatial.1.json';
import { HALL_ROOM_KEY } from '../hallDecor';
import { PALIER_ROOM_KEY } from '../palierRoomKey';

export type SpatialRoomKey = typeof HALL_ROOM_KEY | typeof PALIER_ROOM_KEY;

export type SpatialGeometry = Readonly<{
  key: string;
  geometryRevision: number;
  origin: readonly number[];
  cellSize: number;
  width: number;
  height: number;
  rows: readonly string[];
  entry: readonly number[];
  anchors: Readonly<Record<string, readonly number[]>>;
}>;

// Both scenery kits are authored on a 24 × 20 base. Only scenery inherits
// the transform. Actors, movement, picking and interactions use world units.
export function explorationScale(isPalier: boolean) {
  const room = isPalier ? palier : hall;
  return room.width * room.cellSize / 24;
}

export const hallSpatialGeometry: SpatialGeometry = hall;

export function spatialGeometryFor(room: SpatialRoomKey): SpatialGeometry | undefined {
  if (room === HALL_ROOM_KEY) return hallSpatialGeometry;
  return palier?.key === 'palier.spatial.1' ? palier : undefined;
}

export function spatialRoomKey(key?: string | null): SpatialRoomKey | undefined {
  return key === HALL_ROOM_KEY || key === PALIER_ROOM_KEY ? key : undefined;
}
