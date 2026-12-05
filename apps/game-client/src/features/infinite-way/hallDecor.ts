import type { NodeDto } from '../runs/types/runTypes';
import { HALL_DOOR_THRESHOLD_Y, projectHallStop } from './hallPerspective';

export const HALL_ROOM_KEY = 'room.halldentree';
export const HALL_DECOR_ASPECT = 2.1;
export const HALL_COMBAT_SCALE = 2;
export const HALL_COMBAT_CENTER = 2.5;
export type HallDoorAnchor = { id: string; x: number; y: number };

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
