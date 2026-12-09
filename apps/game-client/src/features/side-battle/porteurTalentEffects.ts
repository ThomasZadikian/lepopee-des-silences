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

export const porteurAdvancedSkillDetails: Readonly<Record<string, string>> = {
  [rankWideBondSkillKey]: 'Technique distincte de l’attaque de base : depuis n’importe quel rang allié, choisis un ennemi vivant sur n’importe quel rang. Bond touche tous les ennemis vivants de ce rang à 75 % des dégâts normaux par cible. Le Porteur reprend sa place et devient Exposé et Hyper attentif.',
  [rafaleSkillKey]: 'Frappe jusqu’à trois fois rapidement le même ennemi au corps à corps. Chaque coup utilise 75 % des dégâts maximaux hors critique, puis applique la touche, le critique, les affinités et la garde. Le Porteur gagne une application de Déchaîné par utilisation : +2 % de dégâts infligés et +2 % de vitesse de base par application, jusqu’à cinq applications. Toute application renouvelle la durée de deux tours. Recharge : 1 tour.',
  [lastBastionSkillKey]: 'Le Porteur gagne +25 % de PV maximum et augmente ses PV actuels du même montant à la première application. Il gagne aussi +25 % à ses défenses physique et magique de base et subit 20 % de dégâts en moins. Dure cinq tours du Porteur. Relancer le sort renouvelle la durée sans octroyer de PV supplémentaires.',
  [frenzySkillKey]: 'Pendant deux tours du Porteur, il inflige 25 % de dégâts en plus et subit 12,5 % de dégâts en plus. Pendant Frénésie, Contre-garde annule entièrement le coup intercepté et sa riposte immédiate inflige le double de ses dégâts habituels. Les conditions d’interception et de riposte sont inchangées. Recharge : 5 tours.',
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
