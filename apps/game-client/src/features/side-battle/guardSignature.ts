import type { TacticalCombatEventDto } from '../combat/types/combatContracts';
import { hasRecordedEffect } from './battleImpactPresentation';
import { lastOathArmedEffectKey, lastOathSkillKey } from './porteurTalentEffects';

export type GuardSignature = 'raise' | 'brace' | 'catch' | 'interpose' | 'cancel' | 'oath-raise' | 'oath-cancel';
export type GuardSignatureCue = {
  kind: 'guard-signature';
  variant: GuardSignature;
  anchorId: string;
  sourceId?: string;
};

export const followsInterposingGuard = (variant: GuardSignature) =>
  variant === 'interpose' || variant === 'cancel' || variant === 'oath-cancel';

const nativeGuard = new Set(['action.basic.guard', 'skill.basic.guard']);

export function guardSignatureEffects(event: TacticalCombatEventDto): GuardSignatureCue[] {
  const cues = new Map<string, GuardSignatureCue>();
  function mark(anchorId: string, variant: GuardSignature, source: boolean) {
    cues.set(anchorId, { kind: 'guard-signature', variant, anchorId,
      ...(source && anchorId !== event.actorId && { sourceId: event.actorId }) });
  }
  if (event.kind === 'Skill' && event.skillKey === 'skill.porteur.counter-guard') {
    mark(event.actorId, 'brace', false);
  }
  for (const impact of event.impacts) {
    if (impact.missed || impact.dodged || impact.effectiveness === 'Immune' || impact.vitalityCapacityOnly) continue;
    if (event.kind === 'Skill' && event.skillKey === lastOathSkillKey && impact.combatantId === event.actorId
        && hasRecordedEffect(impact, lastOathArmedEffectKey)) {
      mark(impact.combatantId, 'oath-raise', false);
    } else if (event.kind === 'Skill' && nativeGuard.has(event.skillKey ?? '') && (impact.guardGranted ?? 0) > 0) {
      mark(impact.combatantId, 'raise', false);
    } else if ((impact.guardAbsorbed ?? 0) > 0 && !cues.has(impact.combatantId)) {
      mark(impact.combatantId, 'catch', true);
    }
  }
  for (const redirect of event.allyRedirects ?? []) {
    if (redirect.kind === 'CounterGuard') {
      // The interception supersedes a regular guard flash at the same defender.
      mark(redirect.protectorId, redirect.isDamageCancelled
        ? redirect.isHeroicCounterGuard ? 'oath-cancel' : 'cancel' : 'interpose', true);
    }
  }
  return [...cues.values()];
}
