import type { NodeDto } from '../runs/types/runTypes';
import { HALL_DOOR_THRESHOLD_Y, projectHallStop } from './hallPerspective';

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

export function hallSecondaryDoor(lane: number) {
  return HALL_SECONDARY_DOORS.find(door => door.lane === lane);
}

/** Historic single-exit Hall snapshots predate the reserved door lanes. */
export function mainHallExit<T extends Pick<NodeDto, 'type' | 'lane'>>(nodes: readonly T[]) {
  return nodes.find(node => node.type === 'Exit' && node.lane === HALL_MAIN_DOOR_LANE)
    ?? nodes.find(node => node.type === 'Exit' && !hallSecondaryDoor(node.lane));
}

export function hallArchitectureDoors(nodes: readonly NodeDto[]): HallDoorAnchor[] {
  const main = mainHallExit(nodes);
  return [
    { id: main?.id ?? 'hall-architecture-5', lane: HALL_MAIN_DOOR_LANE, x: 50, y: HALL_DOOR_THRESHOLD_Y, leaves: 2 },
    ...HALL_SECONDARY_DOORS.map(door => ({
      id: nodes.find(node => node.type === 'Exit' && node.lane === door.lane)?.id ?? `hall-architecture-${door.lane}`,
      lane: door.lane, x: door.flatX, y: door.flatY, leaves: door.leaves,
      sideWall: door.wall === 1 ? -1 as const : door.wall === 3 ? 1 as const : undefined,
    })),
  ];
}

export function hallDoorAnchors(nodes: readonly NodeDto[]): HallDoorAnchor[] {
  const exits = nodes.filter(node => node.type === 'Exit').sort((a, b) => a.lane - b.lane);
  return exits.map((node, slot) => ({
    id: node.id, x: projectHallStop(slot, exits.length, 1, 1).x, y: HALL_DOOR_THRESHOLD_Y,
  }));
}

/** Convert the fixed-width architecture’s door anchor to the current viewport. */
export function projectHallDoorX(canonicalX: number, aspect: number) {
  return 50 + (canonicalX - 50) * HALL_DECOR_ASPECT / aspect;
}

export function projectHallArchitectureDoor(anchor: HallDoorAnchor, aspect: number, fitToFlatMap = true) {
  const x = projectHallDoorX(anchor.x, aspect);
  // The flat view scales up at the last node; reserve both outer margins.
  return anchor.sideWall && fitToFlatMap ? Math.max(24, Math.min(76, x)) : x;
}
