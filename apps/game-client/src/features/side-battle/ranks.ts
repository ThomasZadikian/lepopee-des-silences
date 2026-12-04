export const combatRanks = ['front', 'middle', 'back'] as const;
export type CombatRank = typeof combatRanks[number];

export const rankLabels: Record<CombatRank, string> = { front: 'Avant', middle: 'Milieu', back: 'Arrière' };

export function rankDistance(rank: CombatRank) {
  return combatRanks.indexOf(rank);
}

export function asCombatRank(value?: string) {
  return combatRanks.find(rank => rank === value);
}

export function inPhysicalReach(from: CombatRank, to: CombatRank) {
  return rankDistance(from) + rankDistance(to) <= 2;
}

export function closerRank(rank: CombatRank) {
  return combatRanks[rankDistance(rank) - 1];
}
