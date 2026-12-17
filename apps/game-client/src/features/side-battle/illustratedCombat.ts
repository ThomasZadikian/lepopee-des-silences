import art0 from '../../assets/combat-illustre/art/porteur.webp';
import art1 from '../../assets/combat-illustre/art/mina.webp';
import art2 from '../../assets/combat-illustre/art/thomas.webp';
import art3 from '../../assets/combat-illustre/art/mane-canon.webp';
import art4 from '../../assets/combat-illustre/art/majordome.webp';
import art5 from '../../assets/combat-illustre/art/sentinelle-seuil.webp';
import art6 from '../../assets/combat-illustre/art/porteur-plateau.webp';
import art7 from '../../assets/combat-illustre/art/himlit.webp';
import art8 from '../../assets/combat-illustre/art/veilleur-tapis.webp';
import art9 from '../../assets/combat-illustre/art/veilleur-lanterne.webp';
import art10 from '../../assets/combat-illustre/art/majordome-reverence.webp';
import art11 from '../../assets/combat-illustre/art/himlit-accueil.webp';
import art12 from '../../assets/combat-illustre/art/copiste-aveugle.webp';
import art13 from '../../assets/combat-illustre/art/page-inachevee.webp';
import art14 from '../../assets/combat-illustre/art/echo-politesse.webp';

/** Battle-only art, using the supplied neutral/variant plates at their original ratio. */
export type BattleIllustrationPose = 'majordome-reverence' | 'himlit-accueil';
export type BattleIllustration = Readonly<{
  combatUrl: string;
  aspect: number;
  height: number;
  idle: 'drift' | 'flutter' | 'still';
  side: 'ally' | 'enemy';
  pivot?: readonly [number, number];
}>;
export const illustratedFootPivot = [.5, 1] as const;
const art = new Map<string, BattleIllustration>([
  ['porteur', { combatUrl: art0, aspect: 512 / 555, height: 1.6, idle: 'still', side: 'ally' }],
  ['mina', { combatUrl: art1, aspect: 433 / 516, height: 1.31, idle: 'still', side: 'ally' }],
  ['thomas', { combatUrl: art2, aspect: 482 / 586, height: 1.67, idle: 'still', side: 'ally' }],
  ['mane-canon', { combatUrl: art3, aspect: 435 / 574, height: 1.56, idle: 'still', side: 'ally' }],
  ['majordome', { combatUrl: art4, aspect: 265 / 575, height: 1.72, idle: 'still', side: 'enemy' }],
  ['sentinelle-seuil', { combatUrl: art5, aspect: 497 / 562, height: 2.01, idle: 'still', side: 'enemy' }],
  ['porteur-plateau', { combatUrl: art6, aspect: 543 / 579, height: 1.29, idle: 'drift', side: 'enemy' }],
  ['himlit', { combatUrl: art7, aspect: 330 / 603, height: 1.85, idle: 'still', side: 'enemy' }],
  ['veilleur-tapis', { combatUrl: art8, aspect: 515 / 532, height: 1.53, idle: 'drift', side: 'enemy' }],
  ['veilleur-lanterne', { combatUrl: art9, aspect: 507 / 526, height: 1.53, idle: 'drift', side: 'enemy' }],
  ['majordome-reverence', { combatUrl: art10, aspect: 383 / 604, height: 1.48, idle: 'still', side: 'enemy' }],
  ['himlit-accueil', { combatUrl: art11, aspect: 511 / 617, height: 1.85, idle: 'still', side: 'enemy' }],
  ['copiste-aveugle', { combatUrl: art12, aspect: 437 / 431, height: 1.34, idle: 'still', side: 'enemy' }],
  ['page-inachevee', { combatUrl: art13, aspect: 276 / 438, height: 0.94, idle: 'flutter', side: 'enemy' }],
  ['echo-politesse', { combatUrl: art14, aspect: 382 / 444, height: 1.86, idle: 'drift', side: 'enemy' }],
]);
const poseOwner: Record<BattleIllustrationPose, string> = {
  'majordome-reverence': 'majordome',
  'himlit-accueil': 'himlit',
};

export function illustratedCombat(figure: string, side?: BattleIllustration['side'], pose?: BattleIllustrationPose) {
  const visual = art.get(pose && poseOwner[pose] === figure ? pose : figure);
  return visual && (!side || visual.side === side) ? visual : undefined;
}

/** An unrelated catalogue ally can borrow the procedural Porteur figure as a
 * fallback. Only the canonical Porteur should receive his painted portrait. */
export function fighterIllustration(
  fighter: { figure: string; side: BattleIllustration['side']; sourceKey?: string | null },
  pose?: BattleIllustrationPose,
) {
  const identity = fighter.sourceKey?.trim().toLowerCase();
  if (fighter.figure === 'porteur' && identity
    && identity !== 'character.player.self' && identity !== 'archetype.porteur') return undefined;
  return illustratedCombat(fighter.figure, fighter.side, pose);
}
