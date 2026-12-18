import { ticksToTurns } from '../combat/constants/combatTime';

export const collectiveGuardEffectKey = 'talent.porteur.garde-collective';
export const solidarityGuardEffectKey = 'talent.porteur.garde-solidaire';
export const hyperAttentiveEffectKey = 'talent.porteur.bond.hyper-attentif';

export const rankWideBondSkillKey = 'skill.porteur.bond';
export const rafaleSkillKey = 'skill.porteur.rafale';
export const lastBastionSkillKey = 'skill.porteur.dernier-rempart';
export const lastOathArmedEffectKey = 'porteur.last-oath.armed';
export const lastOathSkillKey = 'skill.porteur.last-oath';
export const counterGuardRiposteKey = 'skill.porteur.counter-guard.riposte';
export const secondRiposteKey = 'skill.porteur.counter-guard.second-riposte';
export const delayedRiposteKey = 'skill.porteur.counter-guard.delayed-riposte';
export const lastOathRiposteKey = 'skill.porteur.last-oath.riposte';
export const lastOathDescription = 'Utilisable sous Frénésie. Jusqu’à son prochain tour, le Porteur annule le premier coup physique direct monocible qui touche un autre allié. S’il peut agir, il riposte sur tout le rang de l’attaquant, même à distance. L’Élan de garde renforce toute l’entaille et est dépensé une seule fois si elle inflige des dégâts.';
export const frenzySkillKey = 'skill.porteur.frenesie';
export const unleashedEffectKey = 'talent.porteur.dechaine';
export const lastBastionEffectKey = 'talent.porteur.dernier-rempart';
export const frenzyEffectKey = 'talent.porteur.frenesie';

export const guardResolveEffectKey = 'porteur.counter-guard.resolve';
export const counterGuardDescription = 'Dépense une action. Jusqu’au prochain tour du Porteur, il intercepte le premier coup physique ou magique direct et monocible porté à un autre allié. Il riposte immédiatement si le coup est physique, au corps à corps et qu’il peut agir. Balayage du mannequin d’essai : seul l’allié intercepté est couvert. Sans riposte à la fin de la fenêtre, il gagne +5 % d’Élan de garde cumulable pour le premier impact de sa prochaine attaque directe réussie.';
export const firmGuardDescription = 'Garde ferme : −5 % de dégâts sur le coup intercepté et +5 % sur la riposte immédiate.';
export const secondOpeningDescription = 'Après une interception sans riposte immédiate, à partir de l’activation suivante, le premier coup physique direct de mêlée qui touche un autre allié avant le tour du Porteur déclenche une riposte à 50 % des dégâts normaux, sans intercepter ce coup.';
export const frenzyCounterGuardDescription = 'En frénésie : Contre-garde annule le coup physique intercepté et double les dégâts de sa riposte immédiate. Les coups magiques sont interceptés normalement.';

export const porteurAdvancedSkillDetails: Readonly<Record<string, string>> = {
  [rankWideBondSkillKey]: 'Cible un rang adverse depuis n’importe quel rang. Inflige à chaque ennemi vivant de ce rang 75 % des dégâts normaux. Le Porteur reprend son rang : jusqu’à la fin de son prochain tour, il subit +10 % de dégâts physiques.',
  [rafaleSkillKey]: 'Frappe jusqu’à trois fois la même cible au corps à corps. Chaque frappe part de 75 % des dégâts maximaux hors critique. À chaque impact réussi, Déchaîné donne +2 % de dégâts infligés et +2 % de vitesse de base, jusqu’à 5 cumuls. Renouvelle la durée de 2 tours. Recharge : 1 tour.',
  [lastBastionSkillKey]: 'Pendant 5 tours du Porteur : +25 % de PV max, +25 % aux défenses physique et magique de base, −20 % de dégâts subis. À la première application, les PV actuels augmentent du même montant que les PV max. Relancer prolonge l’effet sans ajouter de PV actuels.',
  [lastOathSkillKey]: lastOathDescription,
  [lastOathRiposteKey]: lastOathDescription,
  [frenzySkillKey]: 'Pendant 2 tours du Porteur : +25 % de dégâts infligés et +12,5 % de dégâts subis. Contre-garde annule le coup physique intercepté et double les dégâts de sa riposte immédiate. Les coups magiques sont interceptés normalement. Recharge : 5 tours.',
};

const endOfActivationStatusKeys = new Set([
  collectiveGuardEffectKey, solidarityGuardEffectKey, frenzyEffectKey,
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
  return count === 1 ? 'Jusqu’à la fin de son prochain tour.' : `${count} tours restants.`;
}
