import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';
import { hasRecordedEffect } from './battleImpactPresentation';

export type ThomasTechniqueEffect = {
  kind: 'thomas-signature';
  variant: 'alteration' | 'link';
  anchorId: string;
  sourceId: string;
};

const hasConfirmedResult = (impact: TacticalImpactDto) =>
  !impact.missed && !impact.dodged && !impact.defeated && impact.effectiveness !== 'Immune' && !impact.vitalityCapacityOnly;

export function thomasTechniqueEffects(event: TacticalCombatEventDto): ThomasTechniqueEffect[] | undefined {
  if (event.kind !== 'Skill') return;
  if (event.skillKey === 'skill.thomas.mutual-link') {
    // The marker is recorded on Thomas himself, but the knot joins him to the selected partner.
    if (!event.targetId || event.targetId === event.actorId || !event.impacts.some(impact =>
      impact.combatantId === event.actorId && hasConfirmedResult(impact) && hasRecordedEffect(impact, 'thomas.link'))) return [];
    return [{ kind: 'thomas-signature', variant: 'link', anchorId: event.targetId, sourceId: event.actorId }];
  }
  if (event.skillKey === 'skill.thomas.alteration') {
    const changed = new Set(event.impacts.filter(impact => impact.combatantId !== event.actorId && hasConfirmedResult(impact)
      && (hasRecordedEffect(impact, 'thomas.altered-neutral') || hasRecordedEffect(impact, 'thomas.altered')))
      .map(impact => impact.combatantId));
    return [...changed].map(anchorId => ({ kind: 'thomas-signature', variant: 'alteration', anchorId, sourceId: event.actorId }));
  }
}
