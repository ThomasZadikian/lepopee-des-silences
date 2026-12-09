import { ticksToTurns } from '../combat/constants/combatTime';

export const collectiveGuardEffectKey = 'talent.porteur.garde-collective';
export const solidarityGuardEffectKey = 'talent.porteur.garde-solidaire';
export const hyperAttentiveEffectKey = 'talent.porteur.bond.hyper-attentif';

export const rankWideBondSkillKey = 'skill.porteur.bond';
export const rafaleSkillKey = 'skill.porteur.rafale';
export const lastBastionSkillKey = 'skill.porteur.dernier-rempart';
export const frenzySkillKey = 'skill.porteur.frenesie';
export const unleashedEffectKey = 'talent.porteur.dechaine';
export const lastBastionEffectKey = 'talent.porteur.dernier-rempart';
export const frenzyEffectKey = 'talent.porteur.frenesie';

export const counterGuardDescription = 'Dépense une action. Jusqu’au prochain tour du Porteur, il encaisse à la place d’un autre allié le premier coup physique direct monocible. Il riposte si le coup est au corps à corps et qu’il survit. Balayage du mannequin : seul l’allié intercepté est protégé.';
export const delayedRiposteDescription = 'Ne bloque pas les dégâts. Après l’interception, de l’action suivante à la fin du round suivant, la première perte de PV ou absorption par la garde de l’allié protégé déclenche une riposte à 50 % des dégâts normaux contre l’ennemi vivant responsable (dégâts directs, périodiques ou renvoyés). Étourdissement, silence ou immobilisation empêchent la riposte.';

export const porteurAdvancedSkillDetails: Readonly<Record<string, string>> = {
  [rankWideBondSkillKey]: 'Cible un rang adverse depuis n’importe quel rang. Inflige à chaque ennemi vivant de ce rang 75 % des dégâts normaux. Le Porteur reprend son rang : jusqu’à la fin de sa prochaine activation, il subit +10 % de dégâts physiques et gagne +10 points d’évasion.',
  [rafaleSkillKey]: 'Frappe jusqu’à trois fois la même cible au corps à corps. Chaque frappe part de 75 % des dégâts maximaux hors critique. À chaque utilisation, Déchaîné donne +2 % de dégâts infligés et +2 % de vitesse de base, jusqu’à 5 cumuls. Renouvelle la durée de 2 tours. Recharge : 1 tour.',
  [lastBastionSkillKey]: 'Pendant 5 tours du Porteur : +25 % de PV max, +25 % aux défenses physique et magique de base, −20 % de dégâts subis. À la première application, les PV actuels augmentent du même montant que les PV max. Relancer prolonge l’effet sans ajouter de PV actuels.',
  [frenzySkillKey]: 'Pendant 2 tours du Porteur : +25 % de dégâts infligés et +12,5 % de dégâts subis. Contre-garde annule entièrement le coup intercepté et double les dégâts de sa riposte immédiate. Recharge : 5 tours.',
};

const endOfActivationStatusKeys = new Set([
  collectiveGuardEffectKey, solidarityGuardEffectKey, hyperAttentiveEffectKey, frenzyEffectKey,
  lastBastionEffectKey, unleashedEffectKey, 'talent.porteur.formation-elan', 'talent.porteur.bond.expose',
]);

export function isEndOfActivationStatus(key: string): boolean {
  return endOfActivationStatusKeys.has(key);
}

export function remainingEffectTurns(ticksRemaining: number | null, endsAfterActivation = false): number | undefined {
  if (ticksRemaining == null || ticksRemaining <= 0) return undefined;
  // The domain adds a tick to keep these effects alive through the final activation's action.
  return Math.max(1, ticksToTurns(ticksRemaining - (endsAfterActivation ? 1 : 0)));
}

export function gardeDuration(ticksRemaining: number | null): string {
  const count = remainingEffectTurns(ticksRemaining, true);
  if (count === undefined) return '';
  return count === 1 ? 'Jusqu’à la fin de sa prochaine activation.' : `${count} activations restantes.`;
}
