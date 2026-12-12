import type { RunTalentSlotDto } from '../types/runTypes';

export const atlasWidth = 900;
export const atlasHeight = 414;
export const atlasRanks = 10;
const laneCount = 5;
const numeral = ['I', 'II', 'III', 'IV', 'V'];
export const atlasOrigin = { x: 52, y: 354 };
export const atlasFinal = { x: 852, y: 205 };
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
