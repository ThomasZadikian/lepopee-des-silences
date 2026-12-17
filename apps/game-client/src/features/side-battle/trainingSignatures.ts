import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';

export type TrainingSignature = 'creak' | 'brace' | 'strike' | 'sweep' | 'spring-guard' | 'spring-fear' | 'spring-break';

const prefix = 'skill.training.dummy.';

/** Undefined delegates unrecognized techniques to shared artwork; null suppresses unconfirmed results. */
export function trainingSpellImpact(event: TacticalCombatEventDto, impact: TacticalImpactDto): TrainingSignature | null | undefined {
  const skill = event.skillKey;
  if (!skill?.startsWith(prefix)) return;
  const guard = (impact.guardGranted ?? 0) > 0;
  const contact = impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0
    || impact.appliedEffects?.some(effect => effect.key.startsWith(prefix));
  switch (skill.slice(prefix.length)) {
    case 'brace': return guard ? 'brace' : null;
    case 'creak': return contact ? 'creak' : null;
    case 'strike': return contact ? 'strike' : null;
    case 'sweep': return contact ? 'sweep' : null;
    case 'spring': return guard ? 'spring-guard'
      : contact ? event.visual === 'staff' ? 'spring-fear' : 'spring-break' : null;
  }
}
