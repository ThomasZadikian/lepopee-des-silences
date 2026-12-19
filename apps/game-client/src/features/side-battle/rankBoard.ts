import type { Fighter } from './battle';
import { rankDistance, type CombatRank } from './ranks';

export const rankSlideMs = 420;
export const referenceAspect = 16 / 9;
export type ReferencePoint = { x: number; y: number };

export const rankDepth = (referenceY: number) => referenceY - 32;

export function rankAxis(rank: CombatRank, y: number, side: Fighter['side']) {
  const column = 2 - rankDistance(rank);
  const x = 270 + column * 168.5 - (y - rankDepth(404)) * (.42 - .16 * column);
  return side === 'ally' ? x : 1600 - x;
}

const rows: readonly (readonly number[])[] = [[], [520], [427,607], [410,511,612], [399,472,545,618]];
const soloAlly = [544, 591, 510, 485];
// Open the middle without changing logical ranks. Give two/three enemies on the
// same rank more depth than allies; the boss keeps the middle of a group of three.
const enemyRows: Partial<Record<number, readonly number[]>> = { 2: [411, 602], 3: [392, 505, 615] };
const enemyRankDepth = [554, 473, 526];
// A full formation is stepped along the depth axis even when its enemies
// occupy three distinct ranks. The middle seat also clears large rear sprites.
const enemyRankShift = [0, -32, 12];

export function openRankAxis(rank: CombatRank, y: number, side: Fighter['side']) {
  const opening = 55 + rankDistance(rank) * 16;
  return rankAxis(rank, y, side) + (side === 'ally' ? -opening : opening);
}

export function referenceFeet(fighters: readonly Fighter[], fighter: Fighter): ReferencePoint {
  const team = fighters.filter(other => other.side === fighter.side);
  const staggered = fighter.side === 'enemy' && team.length >= 3 && !fighter.isBoss;
  const distance = rankDistance(fighter.rank);
  const solo = fighter.side === 'ally' ? soloAlly[fighter.slot ?? 0] ?? 520 : staggered ? enemyRankDepth[distance]! : 520;
  const group = team.filter(other => other.id !== fighter.id && other.rank === fighter.rank && other.hp > 0);
  // A downed unit remains visible but no longer reserves a formation seat.
  if (!fighter.hp) {
    const y = rankDepth(602 - (fighter.slot ?? 0) * 22);
    return { x: openRankAxis(fighter.rank, y, fighter.side) + (fighter.side === 'ally' ? -35 : 35), y };
  }
  group.push(fighter);
  group.sort((a, b) => (b.slot ?? 0) - (a.slot ?? 0) || a.id.localeCompare(b.id));
  const boss = fighter.side === 'enemy' && group.length === 3 ? group.findIndex(unit => unit.isBoss) : -1;
  if (boss >= 0 && boss !== 1) [group[boss], group[1]] = [group[1]!, group[boss]!];
  const index = group.findIndex(unit => unit.id === fighter.id);
  const row = (fighter.side === 'enemy' ? enemyRows[group.length] : undefined) ?? rows[Math.min(group.length, 4)]!;
  const y = rankDepth(group.length === 1 ? solo : group.length > 4 ? 399 + 219 * index / (group.length - 1) : row[index]!);
  // Keep the seat offset bounded even for developer-only formations above 4v3.
  const seat = Math.max(-1.5, Math.min(1.5, index - (group.length - 1) / 2));
  const shift = seat * (fighter.side === 'enemy' ? 62 : -55) + (staggered && group.length === 1 ? enemyRankShift[distance]! : 0);
  return { x: openRankAxis(fighter.rank, y, fighter.side) + shift, y };
}
