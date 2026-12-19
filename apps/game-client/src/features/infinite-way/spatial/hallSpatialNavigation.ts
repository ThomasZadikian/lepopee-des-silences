import { HALL_DIORAMA_MERCHANT, HALL_DIORAMA_ENTRY, HALL_DIORAMA_EXIT, EXPLORATION_ROOM_FOOTPRINT } from '../hallDioramaLayout';
import { HALL_SECONDARY_DOORS } from '../hallDecor';

export type HallSpatialPoint = Readonly<{ x: number; z: number }>;

const CELL = .25;
const HALF_CELL = CELL / 2;
const PARTY_RADIUS = .30;
const HALF_WIDTH = EXPLORATION_ROOM_FOOTPRINT.width / 2;
const HALF_DEPTH = EXPLORATION_ROOM_FOOTPRINT.depth / 2;
const COLUMNS = 2 * HALF_WIDTH / CELL;
const ROWS = 2 * HALF_DEPTH / CELL;
const CELLS = COLUMNS * ROWS;

function cellFor({ x, z }: HallSpatialPoint): number {
  if (!Number.isFinite(x) || !Number.isFinite(z) || x < -HALF_WIDTH || x >= HALF_WIDTH || z < -HALF_DEPTH || z >= HALF_DEPTH) return -1;
  return Math.floor((z + HALF_DEPTH) / CELL) * COLUMNS + Math.floor((x + HALF_WIDTH) / CELL);
}

function centerOf(index: number): HallSpatialPoint {
  return { x: -HALF_WIDTH + (index % COLUMNS + .5) * CELL, z: -HALF_DEPTH + (Math.floor(index / COLUMNS) + .5) * CELL };
}

// Local X/Z of the expanded Hall art. The silhouettes and shadows still face
// the camera; their physical bases do not. This prototype does not open doors.
type Footprint = { x: number; z: number; halfWidth: number; halfDepth: number };
const obstacles: Footprint[] = [];
const depthScale = EXPLORATION_ROOM_FOOTPRINT.depth / 14;
for (const x of [-HALF_WIDTH + .68, HALF_WIDTH - .68]) {
  for (const z of [-HALF_DEPTH + .71, -2.52 * depthScale, 1.85 * depthScale, HALF_DEPTH - .72]) {
    const halfBase = 1.24 * .74 / 2;
    obstacles.push({ x, z, halfWidth: halfBase, halfDepth: halfBase });
  }
}
for (const x of [-HALF_WIDTH + 1.53, HALF_WIDTH - 1.53]) {
  // The furniture cards are 2.1 units wide. A fixed square conservatively
  // encloses each swivel pose without taking the decorative shadow as solid.
  obstacles.push({ x, z: -HALF_DEPTH + 2.04, halfWidth: 1.05, halfDepth: 1.05 });
}
obstacles.push({ x: 0, z: -HALF_DEPTH + .11 + 1.46 / 2, halfWidth: 4.64 / 2, halfDepth: 1.46 / 2 + .025 });
for (const door of HALL_SECONDARY_DOORS) {
  // Each sill has the same wall-local transform as createHallDioramaArt.
  // The flat navigation surface stops in front of it; no path leaves the room.
  if (door.wall === 0) {
    obstacles.push({ x: door.along, z: -HALF_DEPTH + .04 + .16, halfWidth: (door.width + .22) / 2, halfDepth: .42 / 2 });
  } else {
    const side = door.wall === 1 ? -1 : 1;
    obstacles.push({ x: side * (HALF_WIDTH - .04 - .48), z: side * door.along, halfWidth: .99 / 2, halfDepth: (door.width + .38) / 2 });
  }
}

const clearance = PARTY_RADIUS + HALF_CELL;
const walkable = Uint8Array.from({ length: CELLS }, (_, id) => {
  const { x, z } = centerOf(id);
  if (Math.abs(x) > HALF_WIDTH - clearance || Math.abs(z) > HALF_DEPTH - clearance) return 0;
  // Dilate by the leader radius; also require the entire cell to be safe,
  // so rendered straight lines between adjacent centers stay clear.
  return Number(!obstacles.some(rectangle => {
    const dx = Math.max(0, Math.abs(x - rectangle.x) - rectangle.halfWidth - HALF_CELL);
    const dz = Math.max(0, Math.abs(z - rectangle.z) - rectangle.halfDepth - HALF_CELL);
    return dx * dx + dz * dz <= PARTY_RADIUS * PARTY_RADIUS;
  }));
});

export const HALL_SPATIAL_ENTRY = centerOf(cellFor({ x: 0, z: HALL_DIORAMA_ENTRY }));

export const HALL_SPATIAL_DESTINATIONS: readonly Readonly<{ id: string; label: string; point: HallSpatialPoint }>[] = [
  { id: 'merchant', label: 'Près du comptoir', point: centerOf(cellFor({ x: HALL_DIORAMA_MERCHANT.x + 1.5, z: HALL_DIORAMA_MERCHANT.z })) },
  { id: 'west-gallery', label: 'Galerie ouest', point: { x: -5.125, z: -9.375 } },
  { id: 'east-gallery', label: 'Galerie est', point: { x: 6.125, z: -9.375 } },
  { id: 'threshold', label: 'Au pied du grand escalier', point: centerOf(cellFor({ x: 0, z: HALL_DIORAMA_EXIT })) },
];

export function isHallSpatialWalkable(point: HallSpatialPoint): boolean {
  const id = cellFor(point);
  return id >= 0 && walkable[id] === 1;
}

type Candidate = { index: number; cost: number; remaining: number };
function before(a: Candidate, b: Candidate) {
  return a.cost + a.remaining < b.cost + b.remaining
    || (a.cost + a.remaining === b.cost + b.remaining
      && (a.remaining < b.remaining || (a.remaining === b.remaining && a.index < b.index)));
}

const STEPS = [
  [-1, -1, 14], [0, -1, 10], [1, -1, 14],
  [-1, 0, 10], [1, 0, 10],
  [-1, 1, 14], [0, 1, 10], [1, 1, 14],
] as const;

/** Local prototype path; cells are anchored to the room, never the viewport.
 * Exact blocked/outside destinations are refused rather than moved across a
 * wall or portal. A valid same-cell click returns a one-point path. */
export function findHallSpatialPath(start: HallSpatialPoint, goal: HallSpatialPoint): readonly HallSpatialPoint[] | null {
  const first = cellFor(start);
  const last = cellFor(goal);
  if (first < 0 || last < 0 || walkable[first] !== 1 || walkable[last] !== 1) return null;
  if (first === last) return [centerOf(first)];

  const goalX = last % COLUMNS;
  const goalZ = Math.floor(last / COLUMNS);
  const heuristic = (x: number, z: number) => {
    const dx = Math.abs(x - goalX);
    const dz = Math.abs(z - goalZ);
    return 10 * Math.max(dx, dz) + 4 * Math.min(dx, dz);
  };
  const costs = new Int32Array(CELLS).fill(-1);
  const predecessor = new Int32Array(CELLS).fill(-1);
  const closed = new Uint8Array(CELLS);
  const queue: Candidate[] = [{ index: first, cost: 0, remaining: heuristic(first % COLUMNS, Math.floor(first / COLUMNS)) }];
  costs[first] = 0;
  const insert = (node: Candidate) => {
    let i = queue.length;
    queue.push(node);
    while (i > 0) {
      const parent = Math.floor((i - 1) / 2);
      if (!before(node, queue[parent]!)) break;
      queue[i] = queue[parent]!;
      i = parent;
    }
    queue[i] = node;
  };
  const take = () => {
    const node = queue[0]!;
    const lastInHeap = queue.pop()!;
    if (queue.length) {
      let i = 0;
      while (i * 2 + 1 < queue.length) {
        let child = i * 2 + 1;
        if (child + 1 < queue.length && before(queue[child + 1]!, queue[child]!)) child++;
        if (!before(queue[child]!, lastInHeap)) break;
        queue[i] = queue[child]!;
        i = child;
      }
      queue[i] = lastInHeap;
    }
    return node;
  };

  // Each valid cell can be expanded at most once; outdated heap entries cannot
  // expand it again. Octile distance is consistent for the two step costs.
  while (queue.length) {
    const { index, cost } = take();
    if (closed[index] || cost !== costs[index]) continue;
    if (index === last) {
      const path: HallSpatialPoint[] = [];
      for (let at = last; at >= 0; at = predecessor[at]!) path.push(centerOf(at));
      return path.reverse();
    }
    closed[index] = 1;
    const x = index % COLUMNS;
    const z = Math.floor(index / COLUMNS);
    for (const [dx, dz, move] of STEPS) {
      const xx = x + dx;
      const zz = z + dz;
      if (xx < 0 || zz < 0 || xx >= COLUMNS || zz >= ROWS) continue;
      const next = zz * COLUMNS + xx;
      if (!walkable[next] || closed[next]) continue;
      if (dx && dz && (!walkable[index + dx] || !walkable[index + dz * COLUMNS])) continue;
      const nextCost = cost + move;
      if (costs[next] !== -1 && costs[next]! <= nextCost) continue;
      costs[next] = nextCost;
      predecessor[next] = index;
      insert({ index: next, cost: nextCost, remaining: heuristic(xx, zz) });
    }
  }
  return null;
}
