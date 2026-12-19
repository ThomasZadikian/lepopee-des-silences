import type { NodeDto } from '../runs/types/runTypes';
import { HALL_VANISHING_POINT } from './hallPerspective';

export const HALL_MARBLE_TILE = .70;
export const HALL_CAMERA = { height: 5.05, depth: 14.2, fov: 42 } as const;
export const HALL_FLOOR_Y = .045; // just above the highest rug inlay
export const HALL_STAIR_FOOT = -9.14;

export type HallFloorPoint = {
  id: string;
  row: number;
  x: number;
  z: number;
  parents: readonly string[];
  exit: boolean;
  exitLane?: number;
  rest?: true;
};

const lanes = [[5.16, 2.7], [4.12, -.05], [2.58, -2.62], [3.56, -4.55], [3.22, -7.42]] as const;

/** The display reads the authoritative graph unchanged. Only the floor positions are authored. */
export function hallFloorLayout(nodes: readonly Pick<NodeDto, 'id' | 'row' | 'lane' | 'type' | 'parentNodeIds'>[]) {
  const rows = new Map<number, typeof nodes[number][]>();
  for (const n of nodes) {
    const row = rows.get(n.row) ?? [];
    row.push(n);
    rows.set(n.row, row);
  }
  const last = Math.max(0, ...nodes.filter(n => n.type !== 'Exit').map(n => n.row));
  const result: HallFloorPoint[] = [{ id: 'start', row: -1, x: 0, z: 5.10, parents: [], exit: false }];
  for (const [row, children] of [...rows.entries()].sort(([a], [b]) => a - b)) {
    const ordinary = children.filter(n => n.type !== 'Exit').sort((a, b) => a.lane - b.lane);
    const doors = children.filter(n => n.type === 'Exit').sort((a, b) => a.lane - b.lane);
    const lane = last <= 4 ? row : row * 4 / Math.max(1, last);
    const lower = Math.max(0, Math.min(4, Math.floor(lane)));
    const [nearX, nearZ] = lanes[lower]!;
    const [farX, farZ] = lanes[Math.min(4, lower + 1)]!;
    const part = Math.max(0, Math.min(1, lane - lower));
    // A wide fork needs breathing room even when it lands on a narrow display row.
    const halfWidth = Math.max(nearX + part * (farX - nearX), ordinary.length >= 8 ? 4.12 : 0);
    const depth = last >= 7 ? 3.08 - (10.91 * row / last) : nearZ + part * (farZ - nearZ);
    ordinary.forEach((n, slot) => result.push({
      id: n.id, row, x: ordinary.length === 1 ? 0 : (2 * slot / (ordinary.length - 1) - 1) * halfWidth,
      z: depth, parents: n.parentNodeIds.length ? n.parentNodeIds : ['start'], exit: false,
      ...(n.type === 'Rest' && { rest: true as const }),
    }));
    doors.forEach((n, slot) => result.push({
      id: n.id, row, x: (slot - (doors.length - 1) / 2) * 2.7, z: HALL_STAIR_FOOT,
      parents: n.parentNodeIds.length ? n.parentNodeIds : ['start'], exit: true, exitLane: n.lane,
    }));
  }
  return result;
}

/** Same off-axis lens as the room renderer, also usable when WebGL is unavailable. */
export function projectHallFloor(point: { x: number; z: number }, aspect: number, height = HALL_FLOOR_Y) {
  const halfHeight = (HALL_CAMERA.depth - point.z) * Math.tan(HALL_CAMERA.fov * Math.PI / 360);
  return {
    x: HALL_VANISHING_POINT.x + 50 * point.x / (aspect * halfHeight),
    y: HALL_VANISHING_POINT.y + 50 * (HALL_CAMERA.height - height) / halfHeight,
  };
}

export function hallFloorLinks(nodes: readonly HallFloorPoint[]) {
  const byId = new Map(nodes.map(n => [n.id, n]));
  return nodes.flatMap(to => to.parents.flatMap(id => {
    const from = byId.get(id);
    return from ? [{ from, to }] : [];
  }));
}

export type HallTrailState = {
  current: string;
  reachable: readonly string[];
  visited?: readonly string[];
  hovered?: string | null;
  preview?: readonly string[];
};

export function hallTrailTone(from: string, to: string, state: HallTrailState) {
  if (state.hovered && (from === state.current && to === state.hovered
    || from === state.hovered && state.preview?.includes(to))) return 'highlight';
  if (from === state.current && state.reachable.includes(to)) return 'reachable';
  if (state.visited?.includes(from) && state.visited.includes(to)) return 'visited';
  return 'hidden';
}
