import type { CombatRank } from './ranks';

export function sealedRankArt(seal: { ranks: readonly CombatRank[]; safeRank?: CombatRank | null }) {
  // Dernière Porte announces safeRank explicitly; a double-marked formation is
  // a conservative fallback for old engine payloads that omitted that field.
  return seal.safeRank || seal.ranks.length > 1 ? 'gatehold' : 'crack';
}
