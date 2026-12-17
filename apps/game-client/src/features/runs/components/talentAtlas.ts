import type { RunTalentSlotDto } from '../types/runTypes';

export const atlasWidth = 900;
export const atlasHeight = 414;
export const atlasRanks = 10;
const laneCount = 5;
const numeral = ['I', 'II', 'III', 'IV', 'V'];
export const atlasOrigin = { x: 52, y: 354 };
export const atlasHeroicOrigin = { x: 50, y: 206 };

export function atlasColumn(rank: number) {
  return 128 + rank * 72;
}

function atlasPoint(rank: number, lane: number, heroic: boolean) {
  const x = atlasColumn(rank);
  const y = heroic
    ? [232, 150, 252, 127, 215, 165, 258, 135, 223, 167][rank]!
    : 79 + lane * 63 + Math.sin((rank + lane * 1.35) * .91) * 3;
  return { x, y };
}

export function atlasLanes(rings: readonly (readonly RunTalentSlotDto[])[]) {
  const known = [...new Set(rings.flat().map(slot => slot.family))].slice(0, laneCount);
  return Array.from({ length: laneCount }, (_, index) => known[index] ?? `Voie ${numeral[index]}`);
}

export function atlasPositions(rings: readonly (readonly RunTalentSlotDto[])[], heroic: boolean) {
  const lanes = atlasLanes(rings);
  return Array.from({ length: atlasRanks }, (_, rank) => {
    const row = rings[rank] ?? [];
    const size = heroic ? 1 : lanes.length;
    const displayed = Array<RunTalentSlotDto | undefined>(size).fill(undefined);
    for (const slot of row) {
      const match = lanes.indexOf(slot.family);
      const position = match >= 0 && !displayed[match] && match < size ? match : displayed.indexOf(undefined);
      if (position >= 0) displayed[position] = slot;
    }
    return displayed.map((slot, lane) => ({
      ...atlasPoint(rank, lane, heroic), slot, rank, lane, color: heroic ? 5 : lane,
      laneName: heroic ? 'Héroïque' : lanes[lane]!,
    }));
  });
}

/** Navigate available node buttons, not reserved slots. The heroic map snakes spatially. */
export function atlasArrowTarget<T extends { x: number; y: number; rank: number; lane: number }>(
  points: readonly T[], origin: T, arrow: string, heroic: boolean,
): T | undefined {
  const horizontal = arrow === 'ArrowLeft' || arrow === 'ArrowRight';
  if (!horizontal && arrow !== 'ArrowUp' && arrow !== 'ArrowDown') return undefined;
  const direction = arrow === 'ArrowRight' || arrow === 'ArrowDown' ? 1 : -1;
  const sameRow = (point: T) => heroic
    ? Math.floor(point.rank / 5) === Math.floor(origin.rank / 5)
    : point.lane === origin.lane;
  const primary = (point: T) => horizontal
    ? Math.abs(point.x - origin.x) : heroic ? Math.abs(point.x - origin.x) : Math.abs(point.lane - origin.lane);
  const matches = points.filter(point => horizontal
    ? sameRow(point) && (point.x - origin.x) * direction > 0
    : heroic ? (Math.floor(point.rank / 5) - Math.floor(origin.rank / 5)) * direction > 0
      : point.rank === origin.rank && (point.lane - origin.lane) * direction > 0);
  return matches.sort((a, b) => primary(a) - primary(b))[0];
}
