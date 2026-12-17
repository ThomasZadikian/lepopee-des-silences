import type { ReflectionCueDto, TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';

export type ReflectionEffect = { kind: 'reflection-signature'; variant: ReflectionCueDto['kind'];
  phase: ReflectionCueDto['phase']; anchorId: string; sourceId: string };

export function reflectionEffects(event: TacticalCombatEventDto): ReflectionEffect[] {
  return event.impacts.flatMap(impact => (impact.reflectionCues ?? []).map(cue => ({
    kind: 'reflection-signature', variant: cue.kind, phase: cue.phase,
    anchorId: impact.combatantId, sourceId: cue.otherId,
  })));
}

export function reflectionLabel(cue: ReflectionCueDto): string {
  if (cue.kind === 'gold') return cue.phase === 'shield' ? 'Sillage d’or : coup annulé' : 'Renvoi du Sillage d’or';
  return cue.phase === 'shield' ? 'Bouclier réflecteur' : 'Renvoi du bouclier réflecteur';
}

// Snapshots are collected in formation order. A reaction received by the original attacker
// is played after the action’s actual contacts, not before those recipients.
export function orderedReflectionImpacts(impacts: readonly TacticalImpactDto[]): readonly TacticalImpactDto[] {
  const returns = (impact: TacticalImpactDto) => impact.reflectionCues?.some(cue => cue.phase === 'return');
  return impacts.some(returns) ? [...impacts.filter(impact => !returns(impact)), ...impacts.filter(returns)] : impacts;
}
