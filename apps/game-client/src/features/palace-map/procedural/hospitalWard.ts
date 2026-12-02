import { hashSeed } from '../composables/tilecraft';
import type { PropKind } from '../composables/useTerrainSprites';

type Cell = { x: number; y: number };

export type HospitalWardPlacement = Cell & { prop: PropKind };

export type HospitalWardInput = {
  roomId: string;
  width: number;
  height: number;
  isFloor: (x: number, y: number) => boolean;
  obstacleCells?: ReadonlySet<string>;
  doorCells?: ReadonlySet<string>;
  authoredCells?: ReadonlySet<string>;
  nodeCells?: ReadonlySet<string>;
  /** Extra fixed approach to keep clear, if the caller has one. Never pass the live party path. */
  spawnPath?: ReadonlySet<string>;
};

const FACINGS = [-1, 1] as const;
const BAY_WIDTH = 3;
const BAY_DEPTH = 2;

function cellKey({ x, y }: Cell): string {
  return `${x},${y}`;
}

function traceFloor(start: Cell, isWalkable: (cell: Cell) => boolean) {
  const cells: Cell[] = [];
  const previous = new Map<string, Cell | null>();
  if (!isWalkable(start)) return { cells, previous };

  cells.push(start);
  previous.set(cellKey(start), null);
  for (let i = 0; i < cells.length; i++) {
    const { x, y } = cells[i];
    for (const next of [{ x: x + 1, y }, { x, y: y + 1 }, { x, y: y - 1 }, { x: x - 1, y }]) {
      const key = cellKey(next);
      if (previous.has(key) || !isWalkable(next)) continue;
      previous.set(key, cells[i]);
      cells.push(next);
    }
  }
  return { cells, previous };
}

function reserveRoute(reserved: Set<string>, destination: Cell | undefined, previous: ReadonlyMap<string, Cell | null>) {
  for (let step = destination; step; step = previous.get(cellKey(step)) ?? undefined) {
    reserved.add(cellKey(step));
  }
}

function bedBay(x: number, y: number, facing: -1 | 1, reverse: boolean): HospitalWardPlacement[] {
  return [
    { x, y, prop: reverse ? 'nightstandCandle' : 'IVStand' },
    { x: x + 1, y, prop: 'windowDrape' },
    { x: x + 2, y, prop: reverse ? 'IVStand' : 'nightstandCandle' },
    { x, y: y + facing, prop: 'cot' },
    { x: x + 1, y: y + facing, prop: 'medicineCabinet' },
    { x: x + 2, y: y + facing, prop: 'cot' },
  ];
}

/**
 * The Hospital template enters from the west, halfway down the room. Keep that central axis
 * and its traversable detours visually clear, then dress either side with complete care bays.
 * This only returns props to paint; floor, collision, routing and interactions stay authoritative.
 */
export function buildHospitalWard(input: HospitalWardInput): HospitalWardPlacement[] {
  const { roomId, width, height, isFloor } = input;
  if (width < BAY_WIDTH || height < BAY_DEPTH * 2 + 1) return [];
  const aisleNorth = Math.floor((height - 1) / 2);
  const aisleSouth = Math.floor(height / 2);
  const isAisle = ({ y }: Cell) => y >= aisleNorth && y <= aisleSouth;
  const isWalkable = (cell: Cell) => {
    const { x, y } = cell;
    return x >= 0 && x < width && y >= 0 && y < height
      && isFloor(x, y) && !input.obstacleCells?.has(cellKey(cell));
  };

  const reserved = new Set([
    ...(input.spawnPath ?? []), ...(input.doorCells ?? []),
    ...(input.authoredCells ?? []), ...(input.nodeCells ?? []),
  ]);
  const entrance = traceFloor({ x: 0, y: aisleSouth }, isWalkable);
  // Prefer the central route at the furthest reachable X, even if a void forces a detour.
  const exit = entrance.cells.reduce<Cell | undefined>((best, cell) =>
    !best || cell.x > best.x || (cell.x === best.x && Math.abs(cell.y - aisleSouth) < Math.abs(best.y - aisleSouth))
      ? cell : best, undefined);
  reserveRoute(reserved, exit, entrance.previous);
  for (const door of input.doorCells ?? []) {
    const [x, y] = door.split(',').map(Number);
    const approach = traceFloor({ x, y }, isWalkable);
    reserveRoute(reserved, approach.cells.find(isAisle), approach.previous);
  }

  const planned: HospitalWardPlacement[] = [];
  const slots = width < BAY_WIDTH * 3 ? [0.5] : [0.28, 0.72];
  for (const [slotIndex, slot] of slots.entries()) {
    for (const facing of FACINGS) {
      const boundary = facing < 0 ? aisleNorth : aisleSouth;
      const slotSeed = hashSeed(`${roomId}:ward:${slotIndex}:${facing}`);
      const target = Math.round((width - 1) * slot) + (slotSeed % 3) - 1;
      const candidates: { bay: HospitalWardPlacement[]; score: number; tieBreaker: number }[] = [];
      for (let y = boundary + facing; y >= 0 && y < height; y += facing) {
        for (let x = 0; x <= width - BAY_WIDTH; x++) {
          const tieBreaker = hashSeed(`${slotSeed}:${x},${y}`);
          const bay = bedBay(x, y, facing, tieBreaker % 2 === 0);
          if (!bay.every((cell) => isWalkable(cell) && !isAisle(cell) && !reserved.has(cellKey(cell)))) continue;
          candidates.push({
            bay,
            score: Math.abs(x + 1 - target) + 2 * Math.abs(y - boundary),
            tieBreaker,
          });
        }
      }
      candidates.sort((a, b) => a.score - b.score || a.tieBreaker - b.tieBreaker);
      const selected = candidates[0];
      if (!selected) continue;
      planned.push(...selected.bay);
      for (const cell of selected.bay) reserved.add(cellKey(cell));
    }
  }
  return planned;
}
