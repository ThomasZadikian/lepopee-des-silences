import { HALL_FLOOR_Y, HALL_STAIR_FOOT, projectHallFloor, type HallFloorPoint } from './hallFloorLayout';
import { porteurHallHeight } from '../side-battle/characterSprites';

/** A cosmetic marker beside the last confirmed stop; never a new graph node. */
export function hallPorteurPosition(floor: readonly HallFloorPoint[], current: string) {
  const point = floor.find(entry => entry.id === current && !entry.exit) ?? floor.find(entry => entry.id === 'start');
  if (!point) return undefined;
  // Keep the leader legible beside the guardian at the central threshold.
  const atStair = point.z < HALL_STAIR_FOOT + 2.3 && Math.abs(point.x) < 1;
  const offset = atStair ? (point.x < 0 ? -1.38 : 1.38) : point.x > .25 ? -.66 : .66;
  return { x: point.x + offset, y: HALL_FLOOR_Y, z: point.z + .22 };
}

export function projectHallPorteur(floor: readonly HallFloorPoint[], current: string, aspect: number) {
  const pos = hallPorteurPosition(floor, current);
  if (!pos) return undefined;
  const feet = projectHallFloor(pos, aspect, pos.y);
  const height = feet.y - projectHallFloor(pos, aspect, pos.y + porteurHallHeight).y;
  return { ...feet, height };
}
