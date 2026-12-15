import type { Fighter } from './battle';
import { battleFigureMetrics } from './battleArtRegistry';
import { profileDesigns } from './figureProfiles';

// Floor-to-head height, in stage units, before the existing +10% per enemy level.
// Normalize the rig exports rather than stacking a large rig and a large scale.
const heroHeights: Readonly<Record<string, number>> = {
  porteur: 1.20, thomas: 1.23, 'mane-canon': 1.17, mina: 1.01,
};
const enemyHeights: Readonly<Record<string, number>> = {
  himlit: 1.40, majordome: 1.27, 'porteur-plateau': 1.12,
  'veilleur-tapis': 1.43, 'veilleur-lanterne': 1.43, 'sentinelle-seuil': 1.46,
  'grand-mannequin': 1.69, 'imperatrice-vipere': 1.67,
  'oeil-du-visionnaire': 1.19, homoncule: 1.20, 'enfant-argile': .95,
  'echo-colere': 1.27, 'echo-politesse': 1.21,
  'training-dummy': 1.15, 'training-warden': 1.31,
};

export function enemyLevelScale(fighter: Fighter) {
  const level = fighter.level ?? 1;
  return fighter.side === 'enemy' && Number.isFinite(level) ? 1 + .1 * Math.max(0, level - 1) : 1;
}

export function fighterVisualHeight(fighter: Fighter) {
  const metrics = battleFigureMetrics(fighter.figure, fighter.side);
  const heights = fighter.side === 'ally' ? heroHeights : enemyHeights;
  const base = Object.hasOwn(heights, fighter.figure)
    ? heights[fighter.figure]!
    : Math.min(metrics.scale * metrics.head, fighter.side === 'ally' ? 1.24 : 1.29);
  return base * enemyLevelScale(fighter);
}

// Natural alpha-cropped WebP frame aspect ratios. The SVG fallback is measured
// from its viewBox. These dimensions apply only to the introduction.
const portraitAspects: Readonly<Record<string, number>> = {
  porteur: 235 / 512, thomas: 346 / 512, 'mane-canon': 344 / 512, mina: 423 / 512,
  himlit: 332 / 512, majordome: 316 / 512, 'porteur-plateau': 493 / 512, 'veilleur-tapis': 502 / 512,
  'veilleur-lanterne': 502 / 512, 'sentinelle-seuil': 512 / 490,
};

export function openingPortraitSize(fighter: Fighter) {
  const height = fighterVisualHeight(fighter);
  const fallback = fighter.side === 'ally' ? 'porteur' : 'unknown-enemy';
  const profile = Object.hasOwn(profileDesigns, fighter.figure) ? profileDesigns[fighter.figure]! : profileDesigns[fallback]!;
  const ratio = Object.hasOwn(portraitAspects, fighter.figure) ? portraitAspects[fighter.figure]! : profile.viewBox[2] / profile.viewBox[3];
  return { height, width: height * ratio };
}

export const OPENING_PORTRAIT_OVERLAP = .12;

function openingRosterWidth(widths: readonly number[]) {
  return widths.reduce((total, width) => total + width, 0)
    - OPENING_PORTRAIT_OVERLAP * Math.max(0, widths.length - 1);
}

// Use one stable reference scale (the four heroes in the standard frame).
// Only a camp that exceeds that frame is fitted down, never its opponents.
const openingReferenceWidth = openingRosterWidth(Object.entries(heroHeights)
  .map(([figure, height]) => height * portraitAspects[figure]!));
const openingReferenceHeight = 1.46;

export function openingPortraitFit(units: readonly Fighter[]) {
  const sizes = units.map(openingPortraitSize);
  return {
    height: Math.max(openingReferenceHeight, ...sizes.map(size => size.height)),
    width: Math.max(openingReferenceWidth, openingRosterWidth(sizes.map(size => size.width))),
  };
}
