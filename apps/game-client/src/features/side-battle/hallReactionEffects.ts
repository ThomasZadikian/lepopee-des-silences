import type { TacticalCombatEventDto, TacticalImpactDto } from '../combat/types/combatContracts';

export const butlerEntourageKey = 'hall.butler.loss';
export type HallReactionEffect = { kind: 'watcher-pull'; anchorId: string; sourceId: string }
  | { kind: 'butler-entourage'; anchorId: string; strengthened: boolean };

export function watcherPull(event: TacticalCombatEventDto) {
  return event.kind === 'Move' && event.automatic && event.watcherPullSourceId && event.watcherPullSourceId !== event.actorId
    && event.previousRank && event.rank === 'front' && event.previousRank !== event.rank
    ? event.watcherPullSourceId : undefined;
}

const increased = (impact: TacticalImpactDto, key: string) => {
  const magnitude = (values: TacticalImpactDto['nonVitalityEffectsAfter']) => values?.find(effect => effect.key === key)?.magnitude ?? 0;
  // Both snapshots are needed. Replaying a currently active stack isn't a new loss.
  return impact.nonVitalityEffectsBefore != null && impact.nonVitalityEffectsAfter != null
    && magnitude(impact.nonVitalityEffectsAfter) > magnitude(impact.nonVitalityEffectsBefore);
};

export function hallReactionEffects(event: TacticalCombatEventDto): HallReactionEffect[] {
  const pull = watcherPull(event);
  if (pull) return [{ kind: 'watcher-pull', anchorId: event.actorId, sourceId: pull }];
  return event.impacts.filter(impact => !impact.defeated && increased(impact, butlerEntourageKey))
    .map(impact => ({ kind: 'butler-entourage', anchorId: impact.combatantId,
      strengthened: increased(impact, 'hall.butler.loss-physical') || increased(impact, 'hall.butler.loss-magic') }));
}
