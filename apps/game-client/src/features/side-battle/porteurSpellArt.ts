import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import { rafaleSkillKey, rankWideBondSkillKey } from './porteurTalentEffects';

export type PorteurMotionArt = {
  variant: 'bond' | 'rank-bond' | 'rafale';
  contactIds: string[];
  beat?: 0 | 1 | 2;
};

// The visual tag alone would also catch the Grand Mannequin's leap. Require a
// Porteur skill (or the server's leaping version of the native basic strike).
export function porteurMotionArt(event: TacticalCombatEventDto, beat: 0 | 1 | 2 = 0): PorteurMotionArt | undefined {
  if (event.kind !== 'Skill') return;
  const variant = event.skillKey === rafaleSkillKey ? 'rafale'
    : event.skillKey === rankWideBondSkillKey ? 'rank-bond'
    : event.visual === 'leap' && (event.skillKey === 'action.basic.attack' || event.skillKey === 'skill.basic.strike') ? 'bond'
    : undefined;
  if (!variant) return;
  const contacts = event.impacts.filter(impact => impact.combatantId !== event.actorId
    && !impact.missed && !impact.dodged && impact.effectiveness !== 'Immune' && !impact.vitalityCapacityOnly
    && (impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0)).map(impact => impact.combatantId);
  const direct = (event.targetId && contacts.includes(event.targetId) ? event.targetId : undefined) ?? contacts[0];
  return { variant, ...(variant === 'rafale' && { beat }), contactIds: variant === 'rank-bond' ? [...new Set(contacts)] : direct ? [direct] : [] };
}
