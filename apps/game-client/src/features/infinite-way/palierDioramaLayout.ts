import { MathUtils } from 'three';
import implantation from '../../assets/palier/implantation.json';
import type { NodeDto } from '../runs/types/runTypes';
import type { HallFloorPoint } from './hallFloorLayout';

const [tomeX, tomeY, tomeZ] = implantation.diorama.tome.xyz as [number, number, number];
export const PALIER_TOME = { x: tomeX, y: tomeY, z: tomeZ, width: implantation.diorama.tome.largeur };
export const PALIER_MERCHANT = { x: -7.45, z: 7.6 };
export const PALIER_DOORS = implantation.diorama.portes.map(door => ({
  x: door.xyz[0]!, z: door.xyz[2]! + .81,
}));
export const PALIER_ENTRY = { x: 0, z: 8.18 };
export const PALIER_FRAMING = implantation.diorama.camera;
export const PALIER_ORBIT = {
  yaw: PALIER_FRAMING.azimutRad, pitch: PALIER_FRAMING.elevationRad, zoom: 1, mode: 'wide', framing: 'palier',
} as const;

// The island keeps its authored dimensions; use more of the unobstructed floor.
const PALIER_ROUTE = { near: 5.85, far: -5.95, narrowHalfWidth: 6.2, wideHalfWidth: 8.25, campLeft: -5.35 } as const;

type LayoutNode = Pick<NodeDto, 'id' | 'type' | 'row' | 'lane' | 'parentNodeIds' | 'exitDestinationRoomKey'>;
export type PalierFloorPoint = HallFloorPoint & { tome?: true; doorIndex?: 0 | 1 };

/** A visual placement only. Exits respond to catalogue identity, not to the random graph's lane. */
export function layoutPalierDiorama(nodes: readonly LayoutNode[]): PalierFloorPoint[] {
  const ordinary = nodes.filter(node => node.type !== 'Exit');
  const first = Math.min(0, ...ordinary.map(node => node.row));
  const last = Math.max(first + 1, ...ordinary.map(node => node.row));
  const rows = new Map<number, LayoutNode[]>();
  for (const node of ordinary) {
    const row = rows.get(node.row) ?? [];
    row.push(node);
    rows.set(node.row, row);
  }
  const parents = (node: LayoutNode) => node.parentNodeIds.length ? node.parentNodeIds : ['start'];
  const points: PalierFloorPoint[] = [{ id: 'start', row: -1, ...PALIER_ENTRY, parents: [], exit: false }];
  for (const [row, group] of [...rows].sort(([a], [b]) => a - b)) {
    const sorted = group.sort((a, b) => a.lane - b.lane);
    const halfWidth = sorted.length > 3 ? PALIER_ROUTE.wideHalfWidth : PALIER_ROUTE.narrowHalfWidth;
    // Leave a clear sightline between the optional camp and the cart at the entrance.
    const left = row === first && sorted[0]?.type === 'Rest' ? PALIER_ROUTE.campLeft : -halfWidth;
    sorted.forEach((node, slot) => {
      const isTome = node.type === 'RoomBoss' || node.type === 'FinalBoss';
      const progress = (row - first) / (last - first);
      const x = sorted.length === 1 ? 0
        : MathUtils.lerp(left, halfWidth, slot / (sorted.length - 1));
      points.push({ id: node.id, row, parents: parents(node), exit: false,
        x: isTome ? 0 : x,
        z: isTome ? -6.08 : MathUtils.lerp(PALIER_ROUTE.near, PALIER_ROUTE.far, progress),
        ...(node.type === 'Rest' && { rest: true }), ...(isTome && { tome: true }),
      });
    });
  }
  // A fallback to the Hall returns by the stair, not by either unbuilt room.
  const exitNodes = nodes.filter(node => node.type === 'Exit').sort((a, b) => a.lane - b.lane);
  exitNodes.forEach((node, slot) => {
    const key = node.exitDestinationRoomKey;
    const index = key === 'room.couloirs' ? 0 : key === 'room.meditation' ? 1 : undefined;
    points.push({ id: node.id, row: node.row, parents: parents(node), exit: true,
      ...(index !== undefined ? { ...PALIER_DOORS[index]!, doorIndex: index } : { x: 2.45 + slot * 1.65, z: 8.88 }),
    });
  });
  return points;
}

export function palierOpenDoors(floor: readonly PalierFloorPoint[], reachable: readonly string[]): [number, number] {
  const available = new Set(reachable);
  const result: [number, number] = [0, 0];
  for (const point of floor)
    if (point.doorIndex !== undefined && available.has(point.id)) result[point.doorIndex] = 1;
  return result;
}
