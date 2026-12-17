import type { Fighter } from './battle';
import { rankDistance, type CombatRank } from './ranks';

export const rankSlideMs = 420;
export const rankFadeOutMs = 180;
export const rankFadeInMs = 260;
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

export function referenceFeet(fighters: readonly Fighter[], fighter: Fighter): ReferencePoint {
  const team = fighters.filter(other => other.side === fighter.side);
  const solo = fighter.side === 'ally' ? soloAlly[fighter.slot ?? 0] ?? 520 : 520;
  const group = team.filter(other => other.id !== fighter.id && other.rank === fighter.rank && other.hp > 0);
  // A downed unit remains visible but no longer reserves a formation seat.
  if (!fighter.hp) {
    const y = rankDepth(602 - (fighter.slot ?? 0) * 22);
    return { x: rankAxis(fighter.rank, y, fighter.side) + (fighter.side === 'ally' ? -68 : 68), y };
  }
  group.push(fighter);
  group.sort((a, b) => (b.slot ?? 0) - (a.slot ?? 0) || a.id.localeCompare(b.id));
  const boss = fighter.side === 'enemy' && group.length === 3 ? group.findIndex(unit => unit.isBoss) : -1;
  if (boss >= 0 && boss !== 1) [group[boss], group[1]] = [group[1]!, group[boss]!];
  const index = group.findIndex(unit => unit.id === fighter.id);
  const row = rows[Math.min(group.length, 4)]!;
  const y = rankDepth(group.length === 1 ? solo : group.length > 4 ? 399 + 219 * index / (group.length - 1) : row[index]!);
  const shift = group.length < 3 ? 0 : (index % 2 ? 40 : -40) * (fighter.side === 'ally' ? 1 : -1);
  return { x: rankAxis(fighter.rank, y, fighter.side) + shift, y };
}
