import type { Fighter } from './battle';
import { battleFigureMetrics } from './battleArtRegistry';
import { fighterIllustration } from './illustratedCombat';
import { palierEnemyVisual } from './palierCombatArt';

// Fixed floor-to-head heights in stage units, independent of level and rarity.
const heroHeights: Readonly<Record<string, number>> = {
  porteur: 1.20, thomas: 1.23, 'mane-canon': 1.17, mina: 1.01,
};
const enemyHeights: Readonly<Record<string, number>> = {
  himlit: 1.40, majordome: 1.27, 'porteur-plateau': 1.12,
  'veilleur-tapis': 1.43, 'veilleur-lanterne': 1.43, 'sentinelle-seuil': 1.46,
  'grand-mannequin': 1.69, 'imperatrice-vipere': 1.67,
  'oeil-du-visionnaire': 1.19, homoncule: 1.20, 'enfant-argile': .95,
  'echo-colere': 1.27, 'tome-ouvert': 2.55 * 1.28,
  'training-dummy': 1.15, 'training-warden': 1.31,
};

export function fighterVisualHeight(fighter: Fighter, illustrated = false) {
  // A fixed stage-only scale. Opening/turn portraits retain their own framing.
  const art = illustrated ? fighterIllustration(fighter) : undefined;
  if (art) return art.height;
  const palier = fighter.side === 'enemy' ? palierEnemyVisual(fighter.figure) : undefined;
  if (palier) return palier.height;
  const metrics = battleFigureMetrics(fighter.figure, fighter.side);
  const heights = fighter.side === 'ally' ? heroHeights : enemyHeights;
  return Object.hasOwn(heights, fighter.figure)
    ? heights[fighter.figure]!
    : Math.min(metrics.scale * metrics.head, fighter.side === 'ally' ? 1.24 : 1.29);
}
