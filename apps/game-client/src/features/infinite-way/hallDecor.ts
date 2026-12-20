import { HALL_DOOR_THRESHOLD_Y } from './hallPerspective';

export const HALL_ROOM_KEY = 'room.halldentree';
export const HALL_DECOR_ASPECT = 2.1;
export const HALL_MAIN_DOOR_LANE = 5;
// Wall-local middle bays: left and right galleries, then the narrow rear bay beside the stairs.
export const HALL_SECONDARY_DOORS = [
  { lane: 1, wall: 1, along: 0, width: 1.94, height: 3.68, flatX: 16.5, flatY: 60, leaves: 1 },
  { lane: 7, wall: 0, along: 3.88, width: 1.66, height: 3.35, flatX: 59.4, flatY: 44.6, leaves: 1 },
  { lane: 9, wall: 3, along: 0, width: 2.67, height: 3.93, flatX: 83.5, flatY: 60, leaves: 2 },
] as const;
export type HallDoorAnchor = { id: string; x: number; y: number; lane?: number; leaves?: number; sideWall?: -1 | 1 };


export function hallArchitectureDoors(): HallDoorAnchor[] {
  return [
    { id: 'hall-architecture-5', lane: HALL_MAIN_DOOR_LANE, x: 50, y: HALL_DOOR_THRESHOLD_Y, leaves: 2 },
    ...HALL_SECONDARY_DOORS.map(door => ({
      id: `hall-architecture-${door.lane}`,
      lane: door.lane, x: door.flatX, y: door.flatY, leaves: door.leaves,
      sideWall: door.wall === 1 ? -1 as const : door.wall === 3 ? 1 as const : undefined,
    })),
  ];
}

/** Convert the fixed-width architecture’s door anchor to the current viewport. */
export function projectHallDoorX(canonicalX: number, aspect: number) {
  return 50 + (canonicalX - 50) * HALL_DECOR_ASPECT / aspect;
}
