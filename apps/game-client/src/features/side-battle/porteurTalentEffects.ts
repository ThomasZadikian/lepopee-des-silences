import { ticksToTurns } from '../combat/constants/combatTime';

export const collectiveGuardEffectKey = 'talent.porteur.garde-collective';
export const solidarityGuardEffectKey = 'talent.porteur.garde-solidaire';
export const hyperAttentiveEffectKey = 'talent.porteur.bond.hyper-attentif';

export function gardeDuration(ticksRemaining: number | null): string {
  if (ticksRemaining === null) return '';
  const count = ticksToTurns(Math.max(0, ticksRemaining - 1));
  return count <= 1 ? 'Jusqu’à la fin de sa prochaine activation.' : `${count} activations restantes.`;
}
