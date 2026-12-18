import { TOME_FIGURE } from './palierCombatArt';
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
import art15 from '../../assets/combat-illustre/art/elise-canon.webp';
import art16 from '../../assets/combat-illustre/art/john.webp';
import art17 from '../../assets/combat-illustre/art/oeil-du-visionnaire.webp';
import art18 from '../../assets/combat-illustre/art/homoncule.webp';
import art19 from '../../assets/combat-illustre/art/enfant-argile.webp';
import art20 from '../../assets/combat-illustre/art/echo-colere.webp';
import art21 from '../../assets/combat-illustre/art/imperatrice-vipere.webp';
import art22 from '../../assets/combat-illustre/art/grand-mannequin.webp';
import art23 from '../../assets/combat-illustre/art/training-dummy.webp';
import art24 from '../../assets/combat-illustre/art/training-warden.webp';
import art25 from '../../assets/combat-illustre/art/training-instructor.webp';
import art26 from '../../assets/combat-illustre/art/training-archer.webp';
import art27 from '../../assets/combat-illustre/art/training-mage.webp';
import art28 from '../../assets/combat-illustre/art/training-rank-1.webp';
import art29 from '../../assets/combat-illustre/art/training-rank-2.webp';
import art30 from '../../assets/combat-illustre/art/training-rank-3.webp';
import art31 from '../../assets/combat-illustre/art/training-sweep.webp';
import art32 from '../../assets/combat-illustre/art/training-sword.webp';
import art33 from '../../assets/combat-illustre/art/training-claw.webp';
import art34 from '../../assets/combat-illustre/art/training-fist.webp';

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
  ['porteur', { combatUrl: art0, aspect: 473 / 481, height: 1.6, idle: 'still', side: 'ally' }],
  ['mina', { combatUrl: art1, aspect: 409 / 476, height: 1.31, idle: 'still', side: 'ally' }],
  ['thomas', { combatUrl: art2, aspect: 445 / 476, height: 1.67, idle: 'still', side: 'ally' }],
  ['mane-canon', { combatUrl: art3, aspect: 412 / 509, height: 1.56, idle: 'still', side: 'ally' }],
  ['majordome', { combatUrl: art4, aspect: 300 / 467, height: 1.72, idle: 'still', side: 'enemy' }],
  ['sentinelle-seuil', { combatUrl: art5, aspect: 429 / 455, height: 2.01, idle: 'still', side: 'enemy' }],
  ['porteur-plateau', { combatUrl: art6, aspect: 390 / 460, height: 1.29, idle: 'drift', side: 'enemy' }],
  ['himlit', { combatUrl: art7, aspect: 492 / 520, height: 1.85, idle: 'still', side: 'enemy' }],
  ['veilleur-tapis', { combatUrl: art8, aspect: 472 / 488, height: 1.53, idle: 'drift', side: 'enemy' }],
  ['veilleur-lanterne', { combatUrl: art9, aspect: 474 / 486, height: 1.53, idle: 'drift', side: 'enemy' }],
  ['majordome-reverence', { combatUrl: art10, aspect: 440 / 500, height: 1.48, idle: 'still', side: 'enemy' }],
  ['himlit-accueil', { combatUrl: art11, aspect: 578 / 572, height: 1.85, idle: 'still', side: 'enemy' }],
  ['copiste-aveugle', { combatUrl: art12, aspect: 523 / 492, height: 1.34, idle: 'still', side: 'enemy' }],
  ['page-inachevee', { combatUrl: art13, aspect: 327 / 548, height: 0.94, idle: 'flutter', side: 'enemy' }],
  ['echo-politesse', { combatUrl: art14, aspect: 411 / 597, height: 1.86, idle: 'drift', side: 'enemy' }],
  ['elise-canon', { combatUrl: art15, aspect: 498 / 522, height: 1.65, idle: 'still', side: 'ally' }],
  ['john', { combatUrl: art16, aspect: 337 / 337, height: 1.58, idle: 'still', side: 'ally' }],
  ['oeil-du-visionnaire', { combatUrl: art17, aspect: 288 / 347, height: 1.18, idle: 'drift', side: 'enemy' }],
  ['homoncule', { combatUrl: art18, aspect: 321 / 344, height: 1.43, idle: 'still', side: 'enemy' }],
  ['enfant-argile', { combatUrl: art19, aspect: 253 / 313, height: 1.06, idle: 'still', side: 'enemy' }],
  ['echo-colere', { combatUrl: art20, aspect: 331 / 368, height: 1.65, idle: 'drift', side: 'enemy' }],
  ['imperatrice-vipere', { combatUrl: art21, aspect: 299 / 374, height: 1.96, idle: 'still', side: 'enemy' }],
  ['grand-mannequin', { combatUrl: art22, aspect: 392 / 392, height: 2.1, idle: 'still', side: 'enemy' }],
  ['training-dummy', { combatUrl: art23, aspect: 276 / 393, height: 1.45, idle: 'still', side: 'enemy' }],
  ['training-warden', { combatUrl: art24, aspect: 283 / 400, height: 1.72, idle: 'still', side: 'enemy' }],
  ['training-instructor', { combatUrl: art25, aspect: 686 / 531, height: 1.49, idle: 'still', side: 'enemy' }],
  ['training-archer', { combatUrl: art26, aspect: 438 / 531, height: 1.28, idle: 'still', side: 'enemy' }],
  ['training-mage', { combatUrl: art27, aspect: 380 / 531, height: 1.36, idle: 'still', side: 'enemy' }],
  ['training-rank-1', { combatUrl: art28, aspect: 466 / 531, height: 1.22, idle: 'still', side: 'enemy' }],
  ['training-rank-2', { combatUrl: art29, aspect: 642 / 531, height: 1.22, idle: 'still', side: 'enemy' }],
  ['training-rank-3', { combatUrl: art30, aspect: 512 / 531, height: 1.22, idle: 'still', side: 'enemy' }],
  ['training-sweep', { combatUrl: art31, aspect: 870 / 531, height: 1.39, idle: 'still', side: 'enemy' }],
  ['training-sword', { combatUrl: art32, aspect: 652 / 531, height: 1.31, idle: 'still', side: 'enemy' }],
  ['training-claw', { combatUrl: art33, aspect: 574 / 531, height: 1.27, idle: 'still', side: 'enemy' }],
  ['training-fist', { combatUrl: art34, aspect: 396 / 531, height: 1.34, idle: 'still', side: 'enemy' }],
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
    && identity !== 'character.player.self' && identity !== 'archetype.porteur' && identity !== 'player.self') return undefined;
  return illustratedCombat(fighter.figure, fighter.side, pose);
}

/** Keep saved games playable while flagging new, unpublished visual identities. */
export function battleArtMissing(fighter: Parameters<typeof fighterIllustration>[0]) {
  if (!fighter.sourceKey || (fighter.side === 'enemy' && fighter.figure === TOME_FIGURE)) return false;
  return !fighterIllustration(fighter);
}
