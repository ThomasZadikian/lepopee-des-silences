import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { hasRecordedEffect } from './battleImpactPresentation';
import type { SpellFootprintTone } from './spellFootprint';

export type SupportSignature = 'arrival' | 'alert-guard' | 'alert-weakened' | 'mutual-strike';

export const supportSignatureFootprint = {
  arrival: 'bloom',
  'alert-guard': 'ward',
  'alert-weakened': 'binding',
  'mutual-strike': 'sweep',
} satisfies Record<SupportSignature, SpellFootprintTone>;

export const butlerArrival = (event: TacticalCombatEventDto) =>
  event.kind === 'Skill' && event.skillKey === 'skill.hall.butler.call'
  && event.spawnedId && event.spawnedId !== event.actorId ? event.spawnedId : undefined;

// null means this is an authored technique, but not a recipient of its authored effect.
export function tacticalSupportImpact(key: string | null | undefined, impact: TacticalImpactDto): SupportSignature | null | undefined {
  if (key === 'skill.thomas.tactical-alert') {
    if ((impact.guardGranted ?? 0) > 0) return 'alert-guard';
    return hasRecordedEffect(impact, 'thomas.alert.weakened') ? 'alert-weakened' : null;
  }
  if (key === 'skill.thomas.mutual-strike') return impact.vitalityDelta > 0 || (impact.guardAbsorbed ?? 0) > 0
    ? 'mutual-strike' : null;
}
