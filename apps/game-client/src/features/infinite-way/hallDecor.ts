import type { NodeDto } from '../runs/types/runTypes';
import { HALL_DOOR_THRESHOLD_Y, projectHallStop } from './hallPerspective';

export const HALL_ROOM_KEY = 'room.halldentree';
export const HALL_DECOR_ASPECT = 2.1;
export const HALL_MAIN_DOOR_LANE = 5;
export const HALL_SECONDARY_DOORS = [
  { lane: 1, x: -8.55, width: 1.94, height: 3.38, flatX: 32, leaves: 1, wood: 0x4c343c, arch: 0x836464 },
  { lane: 7, x: 3.88, width: 1.66, height: 3.19, flatX: 59.4, leaves: 1, wood: 0x403338, arch: 0x896a55 },
  { lane: 9, x: 8.31, width: 2.67, height: 3.62, flatX: 69.8, leaves: 2, wood: 0x60303d, arch: 0x947159 },
] as const;
export type HallDoorAnchor = { id: string; x: number; y: number; lane?: number; leaves?: number };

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
      lane: door.lane, x: door.flatX, y: 44.6, leaves: door.leaves,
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
