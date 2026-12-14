import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';

export const minaEchoSkillKey = 'skill.mina.miniature';
export const minaGoldSkillKey = 'skill.mina.gold-experience';

export type MinaSignatureVariant = 'echo-armed' | 'gold-heal' | 'gold-damage' | 'gold-guard';

export function minaSignatureImpact(event: TacticalCombatEventDto, impact: TacticalImpactDto): MinaSignatureVariant | undefined {
  if (event.kind !== 'Skill') return;
  const applied = (key: string) => impact.appliedEffects?.some(effect => effect.key === key);
  if (event.skillKey === minaEchoSkillKey && applied('mina.miniature')) return 'echo-armed';
  if (event.skillKey !== minaGoldSkillKey) return;
  // The critical-HP cast protects Mina instead of landing on the chosen target.
  // Use the server result: the selected target and HP changes alone are not proof.
  if (impact.combatantId === event.actorId && applied('mina.gold.guard')) return 'gold-guard';
  // Stacked gold ticks grow in magnitude, not in stack count. A recast may
  // therefore exist only in the recorder's before/after periodic snapshots.
  const strengthened = (key: string) => {
    const after = impact.periodicEffectsAfter?.find(effect => effect.key === key);
    const before = impact.periodicEffectsBefore?.find(effect => effect.key === key);
    return !!after && impact.periodicEffectsBefore != null && after.magnitude > (before?.magnitude ?? 0);
  };
  if (applied('mina.gold.heal') || strengthened('mina.gold.heal')) return 'gold-heal';
  if (applied('mina.gold.damage') || strengthened('mina.gold.damage')) return 'gold-damage';
}
