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
const PALIER_LANES = [2, 5, 8] as const;
const PALIER_STEPS = 5;

// Small authored groups keep the middle of the room and the door landings free.
export const PALIER_FURNITURE = [
  { art: 'library', x: -11.42, z: -6.9, yaw: 1.53, height: 4.35 },
  { art: 'library', x: -11.28, z: -3.4, yaw: 1.39, height: 3.8 },
  { art: 'library', x: -11.5, z: 3.9, yaw: 1.57, height: 4.2 },
  { art: 'desk', x: -10.25, z: -4.85, yaw: .96, height: 1.87 },
  { art: 'desk', x: -10.03, z: 1.18, yaw: 1.08, height: 1.78 },
  { art: 'bench', x: 10.64, z: -5.3, yaw: -.78, height: 2.26 },
  { art: 'bench', x: 10.46, z: -.87, yaw: -1.24, height: 2.18 },
  { art: 'desk', x: 10.42, z: 4.8, yaw: -.91, height: 1.76 },
] as const;

export const PALIER_SIDE_LIGHTS = {
  '-1': [-6.4, -2.6, 4.55],
  '1': [-5.62, .2, 5.35],
} as const;

type LayoutNode = Pick<NodeDto, 'id' | 'type' | 'row' | 'lane' | 'parentNodeIds' | 'exitDestinationRoomKey'>;
export type PalierFloorPoint = HallFloorPoint & { tome?: true; doorIndex?: 0 | 1 };

// Recognise only the authored lane graph. Older saves use their original visual mapping.
function hasAuthoredPalierLanes(rows: ReadonlyMap<number, readonly LayoutNode[]>) {
  return rows.size === PALIER_STEPS && Array.from({ length: PALIER_STEPS }, (_, row) => {
    const group = rows.get(row);
    return group?.length === PALIER_LANES.length && PALIER_LANES.every(lane => group.some(node => node.lane === lane));
  }).every(Boolean);
}

function collectPalierRows(nodes: readonly LayoutNode[]) {
  const rows = new Map<number, LayoutNode[]>();
  for (const node of nodes) {
    if (node.type === 'Exit') continue;
    const row = rows.get(node.row) ?? [];
    row.push(node);
    rows.set(node.row, row);
  }
  return rows;
}

// Announce only destinations represented by the server graph, never a future Catalogue room.
export function palierRouteHints(nodes: readonly LayoutNode[]) {
  const rows = collectPalierRows(nodes);
  const hints = new Map<number, string>();
  if (!hasAuthoredPalierLanes(rows)) return hints;
  const finalRow = rows.get(PALIER_STEPS - 1)!;
  const exits = nodes.filter(node => node.type === 'Exit');
  for (const [slot, lane] of PALIER_LANES.entries()) {
    const end = finalRow.find(node => node.lane === lane)!;
    const possible = exits.filter(node => node.parentNodeIds.includes(end.id));
    if (slot === 1) {
      const byTome = end.type === 'RoomBoss' || end.type === 'FinalBoss' ? 'Tome' : 'Au pied du Tome';
      hints.set(lane, `Centre · ${byTome}${possible.length > 1 ? ' · Choix de la sortie' : ''}`);
      continue;
    }
    const side = slot === 0 ? 'Gauche' : 'Droite';
    const name = possible.some(node => node.exitDestinationRoomKey === 'room.couloirs') ? 'Couloirs'
      : possible.some(node => node.exitDestinationRoomKey === 'room.meditation') ? 'Méditation'
        : possible.some(node => node.exitDestinationRoomKey === 'room.halldentree') ? 'Retour au Hall' : undefined;
    hints.set(lane, name ? `${side} · ${name}` : side);
  }
  return hints;
}

/** A visual placement only. Exits respond to catalogue identity, not to the random graph's lane. */
export function layoutPalierDiorama(nodes: readonly LayoutNode[]): PalierFloorPoint[] {
  const ordinary = nodes.filter(node => node.type !== 'Exit');
  const first = Math.min(0, ...ordinary.map(node => node.row));
  const last = Math.max(first + 1, ...ordinary.map(node => node.row));
  const rows = collectPalierRows(nodes);
  const authoredLanes = hasAuthoredPalierLanes(rows);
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
      const lane = PALIER_LANES.findIndex(value => value === node.lane);
      const x = authoredLanes
        ? lane === 1 ? 0 : MathUtils.lerp(lane === 0 ? PALIER_ROUTE.campLeft : PALIER_ROUTE.narrowHalfWidth,
          PALIER_DOORS[lane === 0 ? 0 : 1]!.x, progress)
        : sorted.length === 1 ? 0 : MathUtils.lerp(left, halfWidth, slot / (sorted.length - 1));
      points.push({ id: node.id, row, parents: parents(node), exit: false,
        x: isTome ? 0 : x,
        z: isTome || (authoredLanes && row === last && lane === 1) ? -6.08 : MathUtils.lerp(PALIER_ROUTE.near, PALIER_ROUTE.far, progress),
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
